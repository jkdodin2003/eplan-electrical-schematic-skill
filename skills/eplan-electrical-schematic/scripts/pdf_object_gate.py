#!/usr/bin/env python3
"""Check final PDF internal-link anchors against independently approved regions."""
import argparse
import hashlib
import json
import math
import re
from pathlib import Path
import sys


def numeric(values, n):
    if len(values) != n or any(isinstance(v, (bool, str)) for v in values):
        raise ValueError("expected numeric PDF coordinates")
    result = tuple(float(v) for v in values)
    if not all(math.isfinite(v) for v in result):
        raise ValueError("nonfinite coordinate")
    return result


def contains(rect, point):
    l, b, r, t = rect
    return l < r and b < t and l <= point[0] <= r and b <= point[1] <= t


def page_at(reader, number):
    if type(number) is not int or not 1 <= number <= len(reader.pages):
        raise ValueError("page ordinal out of range")
    page = reader.pages[number - 1]
    if page.rotation != 0 or float(page.get("/UserUnit", 1)) != 1 or "/VP" in page:
        raise ValueError("unsupported rotated/scaled page")
    return page


# Exact UTF-8 text fingerprint of the marker function observed in the
# public EPLAN 2022.0.3 fixture. Never evaluate any PDF JavaScript.
EPLAN_2022_MARKER_SHA256 = "3f4b9119b6b6bfa706b259945ee0441cecd4aa317c215650ae1bdc98d914c050"
NUMBER = r"(-?[0-9]{1,8}(?:\.[0-9]{1,8})?)"
MARKER = re.compile(
    r"[ \t\r\n]*highlight\([ \t]*([0-9]{1,7})[ \t]*,[ \t]*\[[ \t]*"
    + r"[ \t]*,[ \t]*".join([NUMBER] * 4)
    + r"[ \t]*\][ \t]*\)[ \t]*;[ \t\r\n]*", re.ASCII)


def has_eplan_2022_marker_definition(reader):
    try:
        tree = reader.root_object["/Names"]["/JavaScript"]
        names = tree["/Names"]
        if "/Kids" in tree or len(names) != 2 or names[0] != "generalScript":
            return False
        action = names[1].get_object()
        script = action.get("/JS")
        return (action.get("/S") == "/JavaScript"
                and set(action) <= {"/S", "/JS", "/Type"}
                and isinstance(script, str) and len(script) < 4096
                and hashlib.sha256(script.encode("utf-8")).hexdigest() == EPLAN_2022_MARKER_SHA256)
    except (KeyError, IndexError, TypeError, ValueError, AttributeError):
        return False


def native_marker(reader, action, index):
    chained = action["/Next"]
    if (chained.get("/S") != "/JavaScript"
            or not set(chained) <= {"/S", "/JS", "/Type"}
            or not has_eplan_2022_marker_definition(reader)):
        raise ValueError("unsupported EPLAN marker action or document definition")
    raw = chained.get("/JS")
    match = MARKER.fullmatch(raw) if isinstance(raw, str) and len(raw) < 256 else None
    if not match or int(match[1]) != index:
        raise ValueError("malformed EPLAN marker or target page disagreement")
    rect = numeric(tuple(float(v) for v in match.groups()[1:]), 4)
    if not contains(rect, rect[:2]):
        raise ValueError("invalid EPLAN marker rectangle")
    return rect


def destination(reader, annotation, *, allow_eplan_marker=False):
    action = None
    if "/A" in annotation:
        if "/Dest" in annotation:
            raise ValueError("ambiguous action and destination")
        action = annotation["/A"]
        if action.get("/S") != "/GoTo" or ("/Next" in action and not allow_eplan_marker):
            raise ValueError("unsupported link action")
        dest = action["/D"]
    else:
        dest = annotation.get("/Dest")
    if isinstance(dest, str):
        named = reader.named_destinations.get(dest)
        dest = named.dest_array if named is not None else None
    if not isinstance(dest, (list, tuple)) or len(dest) < 2:
        raise ValueError("cannot resolve internal destination")
    ref = dest[0]
    if not hasattr(ref, "idnum"):
        raise ValueError("destination lacks an indirect page reference")
    idx = reader.get_page_number(ref.get_object())
    if type(idx) is not int or idx < 0:
        raise ValueError("destination page cannot be resolved")
    if action is not None and "/Next" in action:
        if len(dest) != 2 or str(dest[1]) != "/Fit":
            raise ValueError("unsupported chained destination")
        return idx + 1, native_marker(reader, action, idx)
    if str(dest[1]) != "/XYZ":
        return idx + 1, None
    if len(dest) != 5:
        raise ValueError("malformed XYZ destination")
    return idx + 1, numeric(dest[2:4], 2)


def check_target(anchor, region):
    if anchor is None:
        return "UNVERIFIED", "page-only destination does not prove target region"
    if len(anchor) == 4:
        if not (contains(region, anchor[:2]) and contains(region, anchor[2:])):
            return "FAIL", f"wrong or oversized EPLAN marker rectangle: {anchor}"
        return "PASS", f"declared EPLAN marker rectangle {anchor} is within approved target region"
    if not contains(region, anchor):
        return "FAIL", f"wrong target region: anchor {anchor}"
    return "PASS", f"anchor {anchor} is in approved target region"


def audit_link(reader, row, *, allow_eplan_marker=False):
    src = page_at(reader, row["source_page"])
    dst = page_at(reader, row["target_page"])
    for key in ("source_device", "target_device"):
        if not isinstance(row[key], str) or not row[key].strip():
            raise ValueError("explicit source and target device IDs required")
    point = numeric(row["source_point"], 2)
    region = numeric(row["target_region"], 4)
    srcbox, dstbox = numeric(src.cropbox, 4), numeric(dst.cropbox, 4)
    if not (contains(srcbox, point) and contains(dstbox, region[:2])
            and contains(dstbox, region[2:]) and contains(region, region[:2])):
        raise ValueError("approved region/point is not within the visible page")
    hits = []
    for ref in annotations(src):
        ann = ref.get_object()
        if ann.get("/Subtype") == "/Link" and contains(numeric(ann["/Rect"], 4), point):
            if "/QuadPoints" in ann or int(ann.get("/F", 0)) & 35:
                raise ValueError("link activation area is unsupported or hidden")
            hits.append(ann)
    if not hits:
        return "FAIL", "no link annotation at approved source"
    if len(hits) != 1:
        return "UNVERIFIED", "overlapping links at approved source"
    page, anchor = destination(reader, hits[0], allow_eplan_marker=allow_eplan_marker)
    if page != row["target_page"]:
        return "FAIL", f"wrong target page: {page}"
    return check_target(anchor, region)


def annotations(page):
    return page["/Annots"] if "/Annots" in page else []


def page_shape(pg):
    stream = pg.get_contents()
    return (tuple(tuple(getattr(pg,key))
                  for key in ("mediabox", "cropbox", "trimbox", "bleedbox", "artbox")),
            pg.rotation, float(pg.get("/UserUnit", 1)),
            stream.get_data() if stream is not None else b"")


def annotation_snapshot(reader, annotation, *, skip_action=False):
    """Compare navigation fields by real page ordinal, not PDF object numbers."""
    def value(obj, depth=0):
        if depth > 12:
            raise ValueError("action is too deeply nested to compare")
        obj = obj.get_object() if hasattr(obj, "get_object") else obj
        if isinstance(obj, dict):
            if obj.get("/Type") == "/Page":
                i = reader.get_page_number(obj)
                if type(i) is not int or i < 0:
                    raise ValueError("cannot identify page in action")
                return ("page", i)
            if hasattr(obj, "get_data"):
                return ("stream", hashlib.sha256(obj.get_data()).hexdigest(),
                        tuple(sorted((k, value(v, depth+1))
                                     for k, v in obj.items() if k not in {"/Length","/Filter"})))
            return tuple(sorted((k, value(v, depth+1)) for k, v in obj.items()))
        if isinstance(obj, (list, tuple)):
            return tuple(value(v, depth+1) for v in obj)
        return str(obj)

    ignored = {"/P"} | ({"/A", "/Dest"} if skip_action else set())
    return value({k: v for k, v in annotation.items() if k not in ignored})


def audit_viewer_copy(source, copy, rows, *, allow_eplan_marker=False):
    if len(source.pages) != len(copy.pages):
        raise ValueError("drawing page count differs from original")
    for original_page, copy_page in zip(source.pages, copy.pages):
        if page_shape(original_page) != page_shape(copy_page):
            raise ValueError("drawing bounds or content stream differs from original")
        if len(annotations(original_page)) != len(annotations(copy_page)):
            raise ValueError("annotation count differs from original")

    results = []
    approved = set()
    for row in rows:
        state, detail = audit_link(source, row, allow_eplan_marker=allow_eplan_marker)
        if state != "PASS" and not (state == "UNVERIFIED" and
                                    detail == "page-only destination does not prove target region"):
            results.append({"status":state, "detail":"original: " + detail})
            continue
        sp = page_at(source, row["source_page"])
        cp = page_at(copy, row["source_page"])
        tp = page_at(copy, row["target_page"])
        point = numeric(row["source_point"], 2)
        l, b, r, t = numeric(row["target_region"], 4)
        bounds = numeric(tp.cropbox, 4)
        if r - l > 140 or t - b > 95:
            raise ValueError("approved target too broad for one component")
        hits = [i for i, ref in enumerate(annotations(sp))
                if ref.get_object().get("/Subtype") == "/Link"
                and contains(numeric(ref.get_object()["/Rect"],4),point)]
        if len(hits) != 1:
            raise ValueError("approved source does not identify one original link")
        i = hits[0]
        key = (row["source_page"], i)
        if key in approved:
            raise ValueError("duplicate approval for link")
        approved.add(key)
        old = annotations(sp)[i].get_object()
        new = annotations(cp)[i].get_object()
        status = "FAIL"
        if (annotation_snapshot(source, old, skip_action=True)
                != annotation_snapshot(copy, new, skip_action=True) or "/AA" in new or "/Dest" in new):
            detail = "approved source link area or properties changed"
        elif "/A" not in new or set(new["/A"]) != {"/S", "/D"} or new["/A"].get("/S") != "/GoTo":
            detail = "expected a plain internal GoTo action"
        else:
            dest = new["/A"]["/D"]
            if not isinstance(dest, list) or len(dest) != 5 or dest[1] != "/XYZ":
                detail = "expected an explicit XYZ viewport"
            else:
                page, _ = destination(copy, new)
                actual = numeric(dest[2:], 3)
                expected = (max(bounds[0],l-60),min(bounds[3],t+38),2.0)
                if page != row["target_page"]:
                    detail = f"wrong target page: {page}"
                elif any(abs(x-y)>0.0001 for x,y in zip(actual,expected)):
                    detail = f"wrong viewport: {actual} != approved {expected}"
                else:
                    status = "PASS"
                    detail = f"expected XYZ viewport on page {page}: {actual}"
        results.append({"status":status,"source":row["source_device"],
                        "target":row["target_device"],"detail":detail})

    for j, (a,b) in enumerate(zip(source.pages, copy.pages), 1):
        for i,(old,new) in enumerate(zip(annotations(a),annotations(b))):
            if ((j,i) not in approved and annotation_snapshot(source,old.get_object())
                    != annotation_snapshot(copy,new.get_object())):
                results.insert(0, {"status":"FAIL","detail":f"unapproved annotation changed on page {j}"})
                return results
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("expected", type=Path)
    parser.add_argument("final_pdf", type=Path)
    parser.add_argument("--eplan-2022-marker", action="store_true",
                        help="statically check the known EPLAN 2022.0.3 marker profile; does not execute JavaScript")
    parser.add_argument("--source-pdf", type=Path,
                        help="verify a separate viewing copy against the approved original PDF")
    args = parser.parse_args()
    scope = "PDF anchor geometry only; not a viewer click or electrical acceptance"
    if args.source_pdf:
        scope = "viewing-copy static viewport and original drawing comparison only; not a viewer click or electrical acceptance"
    results = []
    try:
        from pypdf import PdfReader
        spec = json.loads(args.expected.read_text(encoding="utf-8-sig"))
        blob = args.final_pdf.read_bytes()
        source_blob = args.source_pdf.read_bytes() if args.source_pdf else blob
        digest = hashlib.sha256(source_blob).hexdigest()
        if digest != spec["pdf_sha256"]:
            detail = "approved original PDF SHA-256 does not match" if args.source_pdf else "final PDF SHA-256 does not match"
            results.append({"status":"FAIL","detail":detail})
        elif (not isinstance(spec.get("revision"), str) or not spec["revision"].strip()
              or not isinstance(spec.get("links"), list) or not spec["links"]):
            raise ValueError("revision and a nonempty approved link list are required")
        else:
            import io
            reader = PdfReader(io.BytesIO(blob), strict=True)
            if args.source_pdf:
                if blob == source_blob:
                    raise ValueError("expected a separate viewing copy, not the approved original")
                source = PdfReader(io.BytesIO(source_blob), strict=True)
                try:
                    results.extend(audit_viewer_copy(source, reader, spec["links"],
                                                    allow_eplan_marker=args.eplan_2022_marker))
                except ValueError as exc:
                    results.append({"status":"FAIL","detail":str(exc)})
            for row in ([] if args.source_pdf else spec["links"]):
                try:
                    state, detail = audit_link(reader, row, allow_eplan_marker=args.eplan_2022_marker)
                except Exception as exc:
                    state, detail = "UNVERIFIED", str(exc)
                label = row if isinstance(row, dict) else {}
                results.append({"status":state,"source":label.get("source_device"),
                                "target":label.get("target_device"),"detail":detail})
    except Exception as exc:
        results.append({"status":"UNVERIFIED","detail":str(exc)})
    states = {row["status"] for row in results}
    final = "FAIL" if "FAIL" in states else "PASS" if states == {"PASS"} else "UNVERIFIED"
    print(json.dumps({"status":final,"scope":scope,"results":results}, ensure_ascii=False))
    return 0 if final == "PASS" else 2


if __name__ == "__main__":
    sys.exit(main())

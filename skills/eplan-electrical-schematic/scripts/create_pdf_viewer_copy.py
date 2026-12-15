#!/usr/bin/env python3
"""Make an explicitly separate review PDF with plain coordinate jumps for approved links."""
import argparse
import hashlib
import io
import json
from pathlib import Path
import re
import sys

from pypdf import PdfReader, PdfWriter
from pypdf.generic import ArrayObject, DictionaryObject, FloatObject, NameObject

from pdf_object_gate import audit_link, contains, numeric


def check_document(reader):
    root = reader.root_object
    if reader.is_encrypted or root.get("/AcroForm") or root.get("/Perms") or root.get("/DSS"):
        raise ValueError("encrypted, signed, or interactive form PDF is not eligible")
    metadata = root.get("/Metadata")
    if metadata and re.search(rb"pdfa(?:id|schema)|(?:[/:])pdfaid|iso.org/standard/.*19005",
                              metadata.get_object().get_data(), re.I):
        raise ValueError("declared PDF/A is not eligible")
    for pg in reader.pages:
        for ref in annots(pg):
            if ref.get_object().get("/Subtype") == "/Widget":
                raise ValueError("widget or signature field is not eligible")


def annots(pg):
    return pg["/Annots"] if "/Annots" in pg else []


def contents(pg):
    return pg.get_contents().get_data() if pg.get_contents() is not None else b""


def create(expected, source, output, marker):
    if source.resolve() == output.resolve() or not output.name.endswith("-viewer-copy.pdf"):
        raise ValueError("use a distinct output ending in -viewer-copy.pdf")
    if output.exists():
        raise ValueError("output already exists; never overwrite")
    document = source.read_bytes()
    spec = json.loads(expected.read_text(encoding="utf-8-sig"))
    if hashlib.sha256(document).hexdigest() != spec.get("pdf_sha256"):
        raise ValueError("source SHA-256 mismatch")
    revision, rows = spec.get("revision"), spec.get("links")
    if not isinstance(revision, str) or not revision.strip() or not isinstance(rows, list) or not rows:
        raise ValueError("a revision and independently approved links are required")
    old = PdfReader(io.BytesIO(document), strict=True)
    check_document(old)
    writer = PdfWriter(clone_from=old)
    seen = set()
    for row in rows:
        status, detail = audit_link(old, row, allow_eplan_marker=marker)
        if status == "FAIL":
            raise ValueError(detail)
        if status != "PASS" and detail != "page-only destination does not prove target region":
            raise ValueError(detail)
        sp = writer.pages[row["source_page"] - 1]
        tp = writer.pages[row["target_page"] - 1]
        point = numeric(row["source_point"], 2)
        bounds = numeric(tp.cropbox, 4)
        l, b, r, t = numeric(row["target_region"], 4)
        if r - l > 140 or t - b > 95:
            raise ValueError("approved target too broad for one component")
        refs = [a for a in annots(sp) if a.get_object().get("/Subtype") == "/Link"
                and contains(numeric(a.get_object()["/Rect"], 4), point)]
        if len(refs) != 1:
            raise ValueError("approved source must have exactly one link")
        ref = refs[0]
        if ref.idnum in seen:
            raise ValueError("duplicate approval for a link")
        seen.add(ref.idnum)
        annotation = ref.get_object()
        if "/AA" in annotation:
            raise ValueError("additional annotation actions are not eligible")
        annotation.pop("/Dest", None)
        annotation[NameObject("/A")] = DictionaryObject({
            NameObject("/S"): NameObject("/GoTo"),
            NameObject("/D"): ArrayObject([
                tp.indirect_reference, NameObject("/XYZ"), FloatObject(max(bounds[0], l-60)),
                FloatObject(min(bounds[3], t+38)), FloatObject(2),
            ]),
        })
    stream = io.BytesIO()
    writer.write(stream)
    result = stream.getvalue()
    check = PdfReader(io.BytesIO(result), strict=True)
    if len(check.pages) != len(old.pages) or any(
        contents(a) != contents(b) or tuple(a.mediabox) != tuple(b.mediabox)
        or tuple(a.cropbox) != tuple(b.cropbox) or len(annots(a)) != len(annots(b))
        for a,b in zip(old.pages,check.pages)
    ):
        raise ValueError("review copy altered drawing streams, dimensions, or link counts")
    with output.open("xb") as f:
        f.write(result)
    return {"status":"CREATED", "scope":"separate viewing copy; not source or release PDF",
            "replaced":len(seen), "sha256":hashlib.sha256(result).hexdigest()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("approved", type=Path)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--acknowledge-viewing-copy", action="store_true", required=True,
                        help="explicitly produce a separate unsigned review copy, not an issued document")
    parser.add_argument("--eplan-2022-marker", action="store_true")
    args = parser.parse_args()
    try:
        print(json.dumps(create(args.approved, args.source, args.output, args.eplan_2022_marker)))
    except Exception as exc:
        print(f"REFUSED: {exc}", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main())

#!/usr/bin/env python3
"""Compare independently approved and observed EPLAN/PDF manifest data.

This verifies the two supplied manifests, not EPLAN, a PDF, or field acceptance.
Observed IDs must come from the delivered artifact, not from the expected list.
"""
import argparse
import collections
import json
import pathlib
import sys


def compare_sheet_ids(label, ids, issues):
    if not isinstance(ids, list) or not ids or any(
        not isinstance(i, str) or not i or i.strip() != i for i in ids
    ):
        issues.append(f"{label}: pages must be a nonempty list of exact strings")
        return None
    for sheet, n in collections.Counter(ids).items():
        if n > 1:
            issues.append(f"{label}: duplicate sheet {sheet!r} ({n})")
    return ids


def links_by_key(label, links, pages, issues):
    result = {}
    if not isinstance(links, list):
        issues.append(f"{label}: explicitly supply links, use [] when none are in scope")
        return result
    for link in links:
        if not isinstance(link, dict) or any(
            not isinstance(link.get(k), str) or not link[k].strip()
            for k in ("source", "label", "target")
        ):
            issues.append(f"{label}: invalid link record")
            continue
        key = (link["source"], link["label"])
        if key in result:
            issues.append(f"{label}: duplicate link {key!r}")
        if pages is not None and (link["source"] not in pages or link["target"] not in pages):
            issues.append(f"{label}: link points from/to a missing printed sheet {key!r}")
        result[key] = link["target"]
    return result


def check(expected, observed):
    issues = []
    if not isinstance(expected, dict) or not isinstance(observed, dict):
        return ["expected and observed must be JSON objects"]
    revision = expected.get("revision")
    if not isinstance(revision, str) or not revision.strip() or revision != observed.get("revision"):
        issues.append("missing or mismatched revision")
    want = compare_sheet_ids("expected", expected.get("pages"), issues)
    got = compare_sheet_ids("observed", observed.get("pages"), issues)
    if want is not None and got is not None:
        missing = [p for p in want if p not in got]
        unexpected = [p for p in got if p not in want]
        if missing:
            issues.append(f"missing printed sheets: {missing!r}")
        if unexpected:
            issues.append(f"unexpected printed sheets: {unexpected!r}")
        if not missing and not unexpected and want != got:
            issues.append("printed sheet order/count differs")
    left = links_by_key("expected", expected.get("links"), want, issues)
    right = links_by_key("observed", observed.get("links"), got, issues)
    for key, target in left.items():
        if key not in right:
            issues.append(f"missing link {key!r}")
        elif right[key] != target:
            issues.append(f"wrong link destination {key!r}: expected {target!r}, got {right[key]!r}")
    for key in right:
        if key not in left:
            issues.append(f"unexpected link {key!r}")
    return issues


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("expected", type=pathlib.Path)
    p.add_argument("observed", type=pathlib.Path)
    args = p.parse_args()
    try:
        if args.expected.resolve() == args.observed.resolve():
            raise ValueError("approved and observed manifests must be separate files")
        a = json.loads(args.expected.read_text(encoding="utf-8-sig"))
        b = json.loads(args.observed.read_text(encoding="utf-8-sig"))
        issues = check(a, b)
    except (OSError, ValueError) as err:
        issues = [str(err)]
    print(json.dumps({"status": "blocked" if issues else "manifest_match",
                      "scope": "manifest comparison only",
                      "issues": issues}, ensure_ascii=False, indent=2))
    return 2 if issues else 0


if __name__ == "__main__":
    sys.exit(main())

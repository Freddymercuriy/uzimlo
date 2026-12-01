#!/usr/bin/env python3
"""Merge Cobertura reports (one per test project) and print line coverage per assembly.

Usage: coverage-summary.py <results-dir> [--min-core 80]
A line counts as covered if any report covers it. Exit 1 if UzImlo.Core is below --min-core.
"""
import pathlib, sys, xml.etree.ElementTree as ET

root = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else "TestResults")
min_core = float(sys.argv[sys.argv.index("--min-core") + 1]) if "--min-core" in sys.argv else None
lines = {}  # (package, filename, line) -> covered
for report in root.rglob("coverage.cobertura.xml"):
    tree = ET.parse(report)
    for pkg in tree.iter("package"):
        name = pkg.get("name")
        for cls in pkg.iter("class"):
            fn = cls.get("filename")
            for ln in cls.iter("line"):
                key = (name, fn, int(ln.get("number")))
                lines[key] = lines.get(key, False) or int(ln.get("hits", "0")) > 0
totals = {}
for (pkg, _, _), covered in lines.items():
    t = totals.setdefault(pkg, [0, 0])
    t[0] += covered
    t[1] += 1
for pkg, (cov, tot) in sorted(totals.items()):
    print(f"{pkg:20s} {cov:6d}/{tot:<6d} {100.0 * cov / tot:6.2f} %")
core = totals.get("UzImlo.Core")
if min_core is not None and core:
    pct = 100.0 * core[0] / core[1]
    if pct < min_core:
        print(f"coverage: UzImlo.Core {pct:.2f} % is below the {min_core} % target")
        sys.exit(1)

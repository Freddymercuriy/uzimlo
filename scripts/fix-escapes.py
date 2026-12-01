#!/usr/bin/env python3
"""Rewrite invisible/special characters in C# sources as \\uXXXX escapes (outside comments too:
these characters never belong in code). Usage: fix-escapes.py [DIR ...] (default: src tests)."""
import pathlib, sys, unicodedata
dirs = sys.argv[1:] or ["src", "tests"]
for d in dirs:
    for p in pathlib.Path(d).rglob("*.cs"):
        if "/bin/" in str(p) or "/obj/" in str(p):
            continue
        s = p.read_text(encoding="utf-8")
        t = "".join(f"\\u{ord(c):04X}" if ord(c) > 127 and unicodedata.category(c) in ("Zs", "Cf", "Cc", "Zl", "Zp") else c for c in s)
        if t != s:
            p.write_text(t, encoding="utf-8")
            print("fixed", p)

#!/usr/bin/env bash
# Fails if source files contain invisible, bidirectional-control or line-separator characters
# ("trojan source"; also catches \u escapes that were accidentally written as raw characters).
set -euo pipefail
cd "$(git rev-parse --show-toplevel 2>/dev/null || dirname "$0")/.."
python3 - <<'PY'
import pathlib, sys, unicodedata
roots = ["src", "tests", "tools", "scripts", ".github"]
exts = {".cs", ".axaml", ".csproj", ".props", ".targets", ".py", ".sh", ".yml", ".yaml", ".json", ".iss", ".ps1"}
bad = []
for root in roots:
    for p in pathlib.Path(root).rglob("*"):
        if p.suffix not in exts or not p.is_file() or "/bin/" in str(p) or "/obj/" in str(p):
            continue
        text = p.read_text(encoding="utf-8", errors="replace")
        for n, line in enumerate(text.splitlines(), 1):
            for c in line:
                cat = unicodedata.category(c)
                if cat in ("Cf", "Zl", "Zp") or (cat == "Cc" and c != "\t") or (cat == "Zs" and c != " "):
                    bad.append(f"{p}:{n}: U+{ord(c):04X} {unicodedata.name(c, '?')}")
if bad:
    print("check-sources: invisible/control characters found (write them as \\uXXXX escapes):")
    print("\n".join(bad[:50]))
    sys.exit(1)
print("check-sources: clean")
PY

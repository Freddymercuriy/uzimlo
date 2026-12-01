#!/usr/bin/env python3
"""Mine candidate real misspellings for manual review (brief §9: ≥ 300 per script).

Candidates: lower-case forms that the lexicon rejects and that occur ≥ MIN times in informal
(Telegram) or news text. Each gets a *hint*, computed independently of UzImlo's suggester: the most
frequent valid form at one edit (deletion, insertion, substitution, transposition, plus the
two-character confusions oʻ/u, gʻ/g, sh/s, ch/c). The reviewer decides the correction; candidates
are never filtered by how the suggester performs on them.

Output: tools/eval/review/candidates-<script>.tsv (word, count, hint, hint_count)
Usage: mine_misspellings.py
"""
import collections
import pathlib
import subprocess
import sys
import tempfile

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1] / "lexicon"))
from build_lexicon import canon, well_formed  # noqa: E402

ROOT = pathlib.Path(__file__).resolve().parents[2]
FREQ = ROOT / "tools" / "cache" / "freq"
OUT = ROOT / "tools" / "eval" / "review"
CLI = ["dotnet", str(ROOT / "src" / "UzImlo.Cli" / "bin" / "Release" / "net10.0" / "uzimlo-cli.dll")]
MIN = int(sys.argv[sys.argv.index("--min") + 1]) if "--min" in sys.argv else 5
POOL = int(sys.argv[sys.argv.index("--pool") + 1]) if "--pool" in sys.argv else 3000
ONLY = sys.argv[sys.argv.index("--script") + 1] if "--script" in sys.argv else None
LAT = "abdefghijklmnopqrstuvxyzʻʼ"
CYR = "абвгдеёжзийклмнопрстуфхцчшъьэюяўқғҳ"


def load(names):
    c = collections.Counter()
    for name in names:
        with (FREQ / f"{name}.tsv").open(encoding="utf-8") as f:
            for line in f:
                w, n = line.rstrip("\n").split("\t")
                if w == w.lower():
                    c[canon(w)] += int(n)
    return c


def unknown(words, script):
    with tempfile.NamedTemporaryFile("w", encoding="utf-8", delete=False, suffix=".txt") as tmp:
        tmp.write("\n".join(words) + "\n")
        name = tmp.name
    with open(name, encoding="utf-8") as stdin:
        out = subprocess.run(CLI + ["unknown", "--script", script], stdin=stdin, capture_output=True, text=True, check=True).stdout
    pathlib.Path(name).unlink()
    return set(out.split())


def edits(w, alphabet, script):
    out = set()
    for i in range(len(w)):
        out.add(w[:i] + w[i + 1:])
        for ch in alphabet:
            out.add(w[:i] + ch + w[i + 1:])
        if i + 1 < len(w):
            out.add(w[:i] + w[i + 1] + w[i] + w[i + 2:])
    for i in range(len(w) + 1):
        for ch in alphabet:
            out.add(w[:i] + ch + w[i:])
    if script == "lat95":
        for a, b in (("u", "oʻ"), ("o", "oʻ"), ("g", "gʻ"), ("s", "sh"), ("c", "ch"), ("h", "x"), ("x", "h")):
            start = 0
            while (i := w.find(a, start)) >= 0:
                out.add(w[:i] + b + w[i + len(a):])
                start = i + 1
    out.discard(w)
    return out


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for script, names, alphabet in (("lat95", ["telegram.lat", "news.lat"], LAT), ("cyr", ["telegram.cyr", "news.cyr"], CYR)):
        if ONLY and script != ONLY:
            continue
        reviewed = set()
        for f in (OUT / f"candidates-{script}.tsv", ROOT / "eval" / "real" / f"misspellings.{script}.tsv"):
            if f.exists():
                reviewed |= {l.split("\t")[0] for l in f.read_text(encoding="utf-8").splitlines() if l and not l.startswith("#")}
        counts = load(names)
        cands = [w for w, n in counts.items() if n >= MIN and len(w) >= 4 and "-" not in w
                 and (script == "cyr" or all(well_formed(p) for p in w.split("-")))
                 and (script == "lat95" or all(ch in CYR for ch in w))]
        rejected = unknown(cands, script)
        cands = sorted((w for w in cands if w in rejected and w not in reviewed), key=lambda w: -counts[w])[:POOL]
        variants = {w: [v for v in edits(w, alphabet, script) if counts.get(v, 0) >= 20 * counts[w]] for w in cands}
        probe = sorted({v for vs in variants.values() for v in vs})
        bad = unknown(probe, script)
        rows = []
        for w in cands:
            good = [v for v in variants[w] if v not in bad]
            if not good:
                continue
            hint = max(good, key=lambda v: counts[v])
            rows.append((w, counts[w], hint, counts[hint]))
        suffix = "-more" if reviewed else ""
        with (OUT / f"candidates-{script}{suffix}.tsv").open("w", encoding="utf-8") as f:
            f.write("# word\tcount\thint\thint_count — real-misspelling candidates for manual review\n")
            for r in rows:
                f.write("\t".join(map(str, r)) + "\n")
        print(script, len(rows), "candidates", file=sys.stderr)


if __name__ == "__main__":
    main()

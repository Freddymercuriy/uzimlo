#!/usr/bin/env python3
"""Word-form frequencies for ranking suggestions (data/frequency/freq-<script>.tsv).

Counts come from the corpora (tools/cache/freq, news hold-out excluded). Only forms the compiled
lexicon accepts are kept (suggestions are always valid words), at most TOP per script, with
count ≥ MIN. `lat26` is derived from `lat95` at load time. Usage: build_frequencies.py
"""
import collections, pathlib, subprocess, sys, tempfile
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from build_lexicon import canon  # noqa: E402

ROOT = pathlib.Path(__file__).resolve().parents[2]
FREQ = ROOT / "tools" / "cache" / "freq"
OUT = ROOT / "data" / "frequency"
CLI = ["dotnet", str(ROOT / "src" / "UzImlo.Cli" / "bin" / "Release" / "net10.0" / "uzimlo-cli.dll")]
TOP, MIN = 200_000, 3


def load(names):
    c = collections.Counter()
    for name in names:
        with (FREQ / f"{name}.tsv").open(encoding="utf-8") as f:
            for line in f:
                w, n = line.rstrip("\n").split("\t")
                c[canon(w)] += int(n)
    return c


def accepted(words, script):
    with tempfile.NamedTemporaryFile("w", encoding="utf-8", delete=False, suffix=".txt") as tmp:
        tmp.write("\n".join(words) + "\n")
        name = tmp.name
    with open(name, encoding="utf-8") as stdin:
        unknown = set(subprocess.run(CLI + ["unknown", "--script", script], stdin=stdin, capture_output=True, text=True, check=True).stdout.split())
    pathlib.Path(name).unlink()
    return [w for w in words if w not in unknown]


OUT.mkdir(parents=True, exist_ok=True)
for script, names in (("lat95", ["news.lat", "books.lat", "telegram.lat"]), ("cyr", ["books.cyr", "telegram.cyr", "news.cyr"])):
    counts = load(names)
    candidates = [w for w, n in counts.most_common() if n >= MIN and " " not in w][: TOP * 3]
    keep = accepted(candidates, script)[:TOP]
    with (OUT / f"freq-{script}.tsv").open("w", encoding="utf-8") as f:
        f.write(f"# word\tcount — corpus frequencies of valid forms (tools/lexicon/build_frequencies.py); top {TOP}, count ≥ {MIN}\n")
        for w in keep:
            f.write(f"{w}\t{counts[w]}\n")
    print(script, len(keep), "forms")

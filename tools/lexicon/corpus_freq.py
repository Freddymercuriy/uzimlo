#!/usr/bin/env python3
"""Word-form frequencies from the downloaded corpora (tools/corpus/download.sh).

For every parquet shard, counts exact word forms (case kept) per script, with apostrophes
canonicalised like UzImlo's WordNormalizer (ʻ U+02BB after o/g, ʼ U+02BC elsewhere). Hyphenated
words are counted by part. Writes tools/cache/freq/<corpus>.<script>.tsv (form, count), sorted by
count, plus a summary. Shards run in parallel worker processes.

Corpora: news = tahrirchi/uz-crawl news split (Latin), telegram = uz-crawl telegram_blogs (mostly
Cyrillic, informal), books = murodbek/uz-books "original" (4 of 39 shards; Cyrillic and Latin).

Held-out evaluation documents: every news document whose stable key (shard name, row number) hashes
to 0 modulo HOLDOUT is excluded from the counts and written to tools/cache/holdout/news.jsonl; the
evaluation set (eval/) samples clean news text from there, so it is never used to build the lexicon.

Usage: .venv/bin/python -I tools/lexicon/corpus_freq.py [--workers 6]
"""
import hashlib
import json
import collections
import concurrent.futures
import pathlib
import re
import sys
import unicodedata

ROOT = pathlib.Path(__file__).resolve().parents[2]
HF = ROOT / "tools" / "cache" / "hf"
OUT = ROOT / "tools" / "cache" / "freq"
HOLDOUT_DIR = ROOT / "tools" / "cache" / "holdout"
HOLDOUT = 200  # 0.5 % of news documents


def held_out(shard: str, row: int) -> bool:
    return int(hashlib.sha1(f"{shard}:{row}".encode()).hexdigest()[:8], 16) % HOLDOUT == 0

APOS = "'`‘’´ʻʼʹʽˈ"
WORD = re.compile(r"[^\W\d_](?:[^\W\d_]|[" + APOS + r"](?=[^\W\d_])|(?<=[oOgG])[" + APOS + r"])*")
OKINA, TUTUQ = "ʻ", "ʼ"


def canon(word: str) -> str:
    out = []
    for c in word:
        if c in APOS:
            out.append(OKINA if out and out[-1] in "oOgG" else TUTUQ)
        else:
            out.append(c)
    return unicodedata.normalize("NFC", "".join(out))


def script_of(word: str) -> str:
    cyr = sum(1 for c in word if "Ѐ" <= c <= "ӿ")
    lat = sum(1 for c in word if c.isascii() and c.isalpha() or "À" <= c <= "ɏ")
    if cyr and lat:
        return "mixed"
    if cyr:
        return "cyr"
    if lat:
        return "lat"
    return "other"


def count_shard(job):
    corpus, path = job
    import pyarrow.parquet as pq

    counters = collections.defaultdict(collections.Counter)
    docs = tokens = 0
    held = []
    pf = pq.ParquetFile(path)
    row = -1
    shard = pathlib.Path(path).name
    for i in range(pf.num_row_groups):
        for text in pf.read_row_group(i, columns=["text"]).column(0).to_pylist():
            row += 1
            if not text:
                continue
            if corpus == "news" and held_out(shard, row):
                held.append({"shard": shard, "row": row, "text": text})
                continue
            docs += 1
            text = unicodedata.normalize("NFC", text.replace("\u00ad", "").replace("\u200b", ""))
            for m in WORD.finditer(text):
                w = canon(m.group(0))
                tokens += 1
                counters[script_of(w)][w] += 1
    return corpus, str(path), docs, tokens, counters, held


def main(argv):
    workers = int(argv[argv.index("--workers") + 1]) if "--workers" in argv else 6
    jobs = [("news", p) for p in sorted((HF / "uz-crawl").glob("news-*.parquet"))]
    jobs += [("telegram", HF / "uz-crawl" / "telegram.parquet")]
    jobs += [("books", p) for p in sorted((HF / "uz-books").glob("original-*.parquet"))]
    OUT.mkdir(parents=True, exist_ok=True)
    totals = collections.defaultdict(collections.Counter)
    summary = collections.Counter()
    HOLDOUT_DIR.mkdir(parents=True, exist_ok=True)
    holdout_file = (HOLDOUT_DIR / "news.jsonl").open("w", encoding="utf-8")
    with concurrent.futures.ProcessPoolExecutor(max_workers=workers) as ex:
        for corpus, path, docs, tokens, counters, held in ex.map(count_shard, jobs):
            for h in held:
                holdout_file.write(json.dumps(h, ensure_ascii=False) + "\n")
            summary[(corpus, "held_out")] += len(held)
            summary[(corpus, "docs")] += docs
            summary[(corpus, "tokens")] += tokens
            for script, c in counters.items():
                totals[(corpus, script)].update(c)
            print(f"{path}: {docs} docs, {tokens} tokens", file=sys.stderr, flush=True)
    holdout_file.close()
    lines = []
    for (corpus, script), c in sorted(totals.items()):
        if script in ("other",):
            continue
        out = OUT / f"{corpus}.{script}.tsv"
        with out.open("w", encoding="utf-8") as f:
            for w, n in c.most_common():
                f.write(f"{w}\t{n}\n")
        lines.append(f"{corpus}.{script}\ttypes={len(c)}\ttokens={sum(c.values())}")
    for corpus in ("news", "telegram", "books"):
        lines.append(f"{corpus}\tdocs={summary[(corpus, 'docs')]}\ttokens={summary[(corpus, 'tokens')]}\theld_out_docs={summary[(corpus, 'held_out')]}")
    (OUT / "SUMMARY.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("\n".join(lines))


if __name__ == "__main__":
    main(sys.argv)

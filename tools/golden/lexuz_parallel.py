#!/usr/bin/env python3
"""Build Cyrillic <-> Latin word pairs from lex.uz documents published in both scripts.

lex.uz serves document N in Cyrillic at /docs/N and in Latin at /docs/-N; every paragraph is a
<div id="K"> in the Cyrillic page and <div id="-K"> in the Latin one, so paragraphs align exactly.
Words are aligned only inside paragraphs with the same number of words (transliteration never
changes the word count), which keeps misalignments out.

Usage:
  lexuz_parallel.py fetch  ID [ID ...]         download (cached in tools/cache/lexuz/)
  lexuz_parallel.py titles ID [ID ...]         print document titles and paragraph counts
  lexuz_parallel.py pairs  OUT.tsv ID [ID ...] write aligned word pairs (cyr, lat, count, doc ids)
  lexuz_parallel.py text   OUT_DIR ID [ID ...] write plain text per document and script
  lexuz_parallel.py paragraphs OUT.tsv N ID [ID ...]
                                              N aligned paragraph pairs (same words count and same
                                              punctuation/digit skeleton), spread evenly over the docs

Official legislative texts are not objects of copyright in Uzbekistan (copyright law, art. 8).
Standard library only. Requests are rate-limited (1 per second) and cached.
"""
import collections
import html
import html.parser
import pathlib
import re
import sys
import time
import unicodedata
import urllib.error
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parents[2]
CACHE = ROOT / "tools" / "cache" / "lexuz"
UA = "Mozilla/5.0 (X11; Linux x86_64) UzImlo-build-tools/1.0 (offline dictionary research)"
WORD = re.compile(r"[^\W\d_](?:[^\W\d_]|['‘’ʻʼ`´](?=[^\W\d_])|(?<=[oOgG])['‘’ʻʼ`´]|-(?=[^\W\d_]))*")


def fetch(doc_id: int) -> str:
    CACHE.mkdir(parents=True, exist_ok=True)
    path = CACHE / f"{doc_id}.html"
    if path.exists() and path.stat().st_size > 1000:
        return path.read_text(encoding="utf-8")
    missing = CACHE / f"{doc_id}.missing"
    if missing.exists():
        return ""
    req = urllib.request.Request(f"https://lex.uz/docs/{doc_id}", headers={"User-Agent": UA})
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            data = r.read().decode("utf-8", errors="replace")
    except urllib.error.HTTPError as e:
        if e.code == 404:  # no version in this script
            missing.write_text("404\n")
            time.sleep(1.0)
            return ""
        raise
    path.write_text(data, encoding="utf-8")
    time.sleep(1.0)
    return data


class ParagraphParser(html.parser.HTMLParser):
    """Collects the text of every <div id="N" name="N"> (document elements)."""

    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.paragraphs = {}
        self.stack = []  # (tag, element id or None)
        self.current = None
        self.skip = 0

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        el = None
        if tag == "div" and a.get("id") and re.fullmatch(r"-?\d+", a["id"] or "") and a.get("name") == a.get("id"):
            el = a["id"]
        self.stack.append((tag, el))
        if el is not None and self.current is None:
            self.current = el
            self.paragraphs[el] = []
        if tag in ("script", "style"):
            self.skip += 1
        if tag in ("br", "p", "li", "tr", "td") and self.current is not None:
            self.paragraphs[self.current].append(" ")

    def handle_endtag(self, tag):
        while self.stack:
            t, el = self.stack.pop()
            if el is not None and el == self.current:
                self.current = None
            if t in ("script", "style") and self.skip:
                self.skip -= 1
            if t == tag:
                break

    def handle_data(self, data):
        if self.current is not None and not self.skip:
            self.paragraphs[self.current].append(data)


def paragraphs(doc_id: int) -> dict:
    p = ParagraphParser()
    p.feed(fetch(doc_id))
    out = {}
    for k, parts in p.paragraphs.items():
        text = unicodedata.normalize("NFC", re.sub(r"\s+", " ", "".join(parts)).strip())
        if text:
            out[abs(int(k))] = text
    return out


def title(doc_id: int) -> str:
    m = re.search(r"<title>(.*?)</title>", fetch(doc_id), re.S)
    return html.unescape(m.group(1)).strip() if m else "?"


def words(text: str) -> list:
    return WORD.findall(text)


def skeleton(text: str) -> str:
    """Everything except letters and apostrophes: punctuation, digits, spaces."""
    return re.sub(r"[^\W\d_]|['\u2018\u2019\u02bb\u02bc`\u00b4]", "", text)


def is_cyrillic(w: str) -> bool:
    return any("Ѐ" <= c <= "ӿ" for c in w)


def is_latin(w: str) -> bool:
    return any(c.isascii() and c.isalpha() for c in w) and not is_cyrillic(w)


def aligned_pairs(doc_id: int, stats: collections.Counter):
    cyr = paragraphs(doc_id)
    lat = paragraphs(-doc_id)
    for k, ctext in cyr.items():
        ltext = lat.get(k)
        if ltext is None:
            stats["missing_latin_paragraph"] += 1
            continue
        cw, lw = words(ctext), words(ltext)
        if len(cw) != len(lw):
            stats["paragraph_word_count_mismatch"] += 1
            continue
        stats["aligned_paragraphs"] += 1
        for c, l in zip(cw, lw):
            if not is_cyrillic(c) or not is_latin(l):
                stats["skipped_non_script_tokens"] += 1  # numbers, Latin quotes inside Cyrillic …
                continue
            stats["aligned_words"] += 1
            yield c, l


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 2
    cmd = argv[1]
    if cmd == "fetch":
        for d in map(int, argv[2:]):
            fetch(d), fetch(-d)
            print(d, "ok")
    elif cmd == "titles":
        for d in map(int, argv[2:]):
            print(f"{d}\t{len(paragraphs(d))}\t{len(paragraphs(-d))}\t{title(d)[:90]}")
    elif cmd == "pairs":
        out = pathlib.Path(argv[2])
        counts = collections.Counter()
        docs = collections.defaultdict(set)
        stats = collections.Counter()
        for d in map(int, argv[3:]):
            for c, l in aligned_pairs(d, stats):
                counts[(c, l)] += 1
                docs[(c, l)].add(d)
        with out.open("w", encoding="utf-8") as f:
            f.write("# cyr\tlat\tcount\tdocs — aligned word pairs from lex.uz parallel documents\n")
            for (c, l), n in sorted(counts.items(), key=lambda x: (-x[1], x[0])):
                f.write(f"{c}\t{l}\t{n}\t{','.join(map(str, sorted(docs[(c, l)])))}\n")
        print(dict(stats), "unique pairs:", len(counts), file=sys.stderr)
    elif cmd == "paragraphs":
        out = pathlib.Path(argv[2])
        n = int(argv[3])
        candidates = []
        for d in map(int, argv[4:]):
            cyr, lat = paragraphs(d), paragraphs(-d)
            for k in sorted(cyr):
                c, l = cyr[k], lat.get(k)
                if l is None or len(words(c)) != len(words(l)) or len(words(c)) < 6 or len(c) > 600:
                    continue
                if any(is_cyrillic(w) and any(ch.isascii() and ch.isalpha() for ch in w) for w in words(c)):
                    continue  # homoglyphs in the source
                if skeleton(c) != skeleton(l):
                    continue
                candidates.append((d, k, c, l))
        step = max(1, len(candidates) // n)
        chosen = candidates[::step][:n]
        with out.open("w", encoding="utf-8") as f:
            f.write("# doc\tparagraph\tcyr\tlat — aligned paragraphs from lex.uz (see translit-pairs.tsv)\n")
            for d, k, c, l in chosen:
                f.write(f"{d}\t{k}\t{c}\t{l}\n")
        print(f"{len(chosen)} of {len(candidates)} candidate paragraphs", file=sys.stderr)
    elif cmd == "text":
        outdir = pathlib.Path(argv[2])
        outdir.mkdir(parents=True, exist_ok=True)
        for d in map(int, argv[3:]):
            for sign, script in ((1, "cyr"), (-1, "lat")):
                ps = paragraphs(sign * d)
                (outdir / f"lexuz-{d}.{script}.txt").write_text("\n".join(ps[k] for k in sorted(ps)) + "\n", encoding="utf-8")
            print(d, "ok")
    else:
        print(__doc__)
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))

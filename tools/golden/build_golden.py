#!/usr/bin/env python3
"""Label aligned lex.uz word pairs and write the golden transliteration set.

Input: the --dump output of `uzimlo-cli eval-translit` (cyr, lat, count, cyr→lat95, lat95→cyr).
Output: tests/golden/translit-pairs.tsv with a status per pair:
  ok            both directions convert exactly
  lexicon       cyr→lat95 is exact; lat95→cyr needs the lexicon (ь, ц, э, йо, ъ/ь before vowels,
                compound boundaries) — expected to improve with milestone M4
  variant       a minority spelling of the same word in the source (e.g. июльдаги beside июлдаги ×78)
  source-error  defect in the lex.uz text: mixed Latin/Cyrillic letters (шаpт with Latin p),
                single letters, listed typos
A pair whose cyr→lat95 conversion fails and that is not a source error or variant is reported as
`rule-error` and makes the script exit 1: it must be fixed in the rule tables, not hidden.
"""
import collections, pathlib, sys

MANUAL_SOURCE_ERRORS = {  # reviewed by hand (2026-12-01)
    ("таьминоти", "taminoti"),        # both sides wrong: таъминоти / taʼminoti
    ("ТЎFРИСИДАГИ", "TOʻFRISIDAGI"),  # Latin F inside Cyrillic, typo for TOʻGʻRISIDAGI
}


def is_cyr(c): return "Ѐ" <= c <= "ӿ"
def is_lat(c): return c.isascii() and c.isalpha()


def mixed(w):
    has_cyr = any(is_cyr(c) for c in w)
    latin_marks = any(is_lat(c) or c in "\u02bb\u02bc'`\u2018\u2019" for c in w)
    return has_cyr and latin_marks


def main(dump, out):
    rows = []
    for line in pathlib.Path(dump).read_text(encoding="utf-8").splitlines():
        if not line or line.startswith("#"):
            continue
        cyr, lat, count, c2l, l2c = line.split("\t")
        rows.append((cyr, lat, int(count), c2l, l2c))
    by_lat = collections.defaultdict(list)
    by_cyr = collections.defaultdict(list)
    for r in rows:
        by_lat[r[1].lower()].append(r)
        by_cyr[r[0].lower()].append(r)
    status = {}
    for r in rows:
        cyr, lat, count, c2l, l2c = r
        key = (cyr, lat)
        letters = sum(ch.isalpha() for ch in cyr)
        if mixed(cyr) or mixed(lat) or letters <= 1 or key in MANUAL_SOURCE_ERRORS:
            status[key] = "source-error"
            continue
        # minority variant: another pair with the same Latin (or Cyrillic) form is more frequent
        rivals = [x for x in by_lat[lat.lower()] + by_cyr[cyr.lower()] if (x[0], x[1]) != key and not mixed(x[0])]
        if rivals and max(x[2] for x in rivals) > count and (c2l != lat or l2c != cyr):
            status[key] = "variant"
            continue
        if c2l != lat:
            status[key] = "rule-error"
        elif l2c != cyr:
            status[key] = "lexicon"
        else:
            status[key] = "ok"
    errors = [r for r in rows if status[(r[0], r[1])] == "rule-error"]
    with open(out, "w", encoding="utf-8") as f:
        f.write("# Golden Cyrillic ↔ Latin (1995) word pairs, aligned from lex.uz documents published in both\n")
        f.write("# scripts (Constitution 6445145, Labour Code 6257288, Civil Code I 111189, Family Code 104720,\n")
        f.write("# Land Code 152653, spelling rules 1625271, resolution 61 5281850), retrieved 2026-12-01.\n")
        f.write("# Built by tools/golden/lexuz_parallel.py + build_golden.py; statuses explained there.\n")
        f.write("# cyr\tlat95\tcount\tstatus\n")
        for cyr, lat, count, _, _ in rows:
            f.write(f"{cyr}\t{lat}\t{count}\t{status[(cyr, lat)]}\n")
    c = collections.Counter(status.values())
    tokens = collections.Counter()
    for cyr, lat, count, _, _ in rows:
        tokens[status[(cyr, lat)]] += count
    print("types:", dict(c), "tokens:", dict(tokens))
    for r in errors[:50]:
        print("RULE-ERROR", r)
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1], sys.argv[2]))

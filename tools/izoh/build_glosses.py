#!/usr/bin/env python3
"""Build data/izoh/glosses-en.tsv: short English glosses of Uzbek lemmas for Izoh (F-09).

Source: the Uzbek entries of the English Wiktionary as extracted by Wiktextract (kaikki.org),
CC BY-SA 4.0 — a separately licensed data file shipped next to the program, never compiled into it.
Only entries whose lemma and word class exist in UzImlo's lexicon are kept; form-of entries
("plural of …", "Afghan Uzbek spelling of …") and non-Latin headwords are dropped.

The Uzbek Wiktionary is NOT used: its definitions cite and reproduce a copyrighted dictionary
(OʻTIL), which the clean-room rule excludes.

Usage: build_glosses.py [kaikki.jsonl]   (default tools/cache/wikt/kaikki-uz.jsonl)
"""
import json
import pathlib
import re
import sys
import unicodedata

ROOT = pathlib.Path(__file__).resolve().parents[2]
SRC = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "tools" / "cache" / "wikt" / "kaikki-uz.jsonl"
OUT = ROOT / "data" / "izoh" / "glosses-en.tsv"
POS = {"noun": "N", "adj": "A", "verb": "V", "adv": "ADV", "name": "NP", "num": "NUM",
       "pron": "W", "postp": "W", "conj": "W", "particle": "W", "intj": "W", "det": "W"}
APOS = "'‘’ʻʼ`´"
SKIP_TAGS = {"form-of", "alt-of", "misspelling", "obsolete", "archaic", "Afghanistan"}


def canon(w):
    out = []
    for c in w:
        if c in APOS:
            out.append("ʻ" if out and out[-1] in "oOgG" else "ʼ")
        else:
            out.append(c)
    return unicodedata.normalize("NFC", "".join(out))


def family(cls):
    return {"NL": "N", "NPL": "NP"}.get(cls, cls.split(".")[0])


def lexicon():
    known = set()
    for f in sorted((ROOT / "data" / "lexicon").glob("*.tsv")):
        for line in f.read_text(encoding="utf-8").splitlines():
            if line and not line.startswith("#"):
                c = line.split("\t")
                for cls in c[1].split(","):
                    known.add((c[0], family(cls)))
    return known


def clean(gloss):
    gloss = re.sub(r"\s+", " ", gloss).strip().rstrip(".")
    return gloss


def main():
    known = lexicon()
    rows = {}
    for line in SRC.open(encoding="utf-8"):
        e = json.loads(line)
        cls = POS.get(e.get("pos"))
        word = canon(e.get("word", ""))
        if not cls or not re.fullmatch(r"[A-Za-zʻʼ\-]+", word):
            continue
        lemma = word[:-3] if cls == "V" and word.endswith("moq") else word
        if (lemma, cls) not in known:
            continue
        glosses = []
        for s in e.get("senses", []):
            if "form_of" in s or "alt_of" in s or SKIP_TAGS & set(s.get("tags", [])):
                continue
            for g in s.get("glosses", [])[:1]:
                g = clean(g)
                if g and "spelling of" not in g and g not in glosses:
                    glosses.append(g)
        if not glosses:
            continue
        text = "; ".join(glosses[:3])
        if len(text) > 160:
            text = text[:157].rsplit(" ", 1)[0] + " …"
        key = (lemma, cls)
        rows[key] = rows[key] + "; " + text if key in rows and text not in rows[key] else rows.get(key, text)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    with OUT.open("w", encoding="utf-8") as f:
        f.write("# UzImlo Izoh — English glosses of Uzbek lemmas. Separate data file, NOT part of the UzImlo program licence.\n")
        f.write("# Source: English Wiktionary (https://en.wiktionary.org), Uzbek entries, via Wiktextract/kaikki.org\n")
        f.write("# (https://kaikki.org/dictionary/Uzbek/, extract of 2026-10-30). Licence: CC BY-SA 4.0\n")
        f.write("# (https://creativecommons.org/licenses/by-sa/4.0/); authors: Wiktionary contributors (see page histories).\n")
        f.write("# Changes: filtered to lemmas of the UzImlo lexicon, apostrophes normalised, glosses shortened.\n")
        f.write("# lemma\tclass\tgloss\n")
        for (lemma, cls), text in sorted(rows.items()):
            f.write(f"{lemma}\t{cls}\t{text}\n")
    print(f"{len(rows)} glosses → {OUT.relative_to(ROOT)}", file=sys.stderr)


if __name__ == "__main__":
    main()

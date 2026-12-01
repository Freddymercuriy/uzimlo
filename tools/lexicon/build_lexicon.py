#!/usr/bin/env python3
"""Build data/lexicon/stems.tsv from permissive sources (ADR 0002).

Stage 1 (always): normalise the uzmorph stem list (MIT; tools/cache/uzmorph, pinned commit):
  lower case, canonical apostrophes (ʻ after o/g, ʼ elsewhere), drop entries with letters Uzbek does
  not use, hyphenated entries and suffix entries; map its (unreliable) POS to grammar classes:
  VERB → V; "-moq" infinitives (often tagged PRN/NOUN) → V stem; NOUN, PRN → N; ADJ, ADV → A;
  NUM → NUM; others → W.
Stage 2 (when tools/cache/freq exists): corpus evidence (Apache-2.0 corpora) for the k→g/q→gʻ and
  vowel-drop flags and for irregular Cyrillic spellings; frequency columns for ranking.

Provenance codes in the output: uzmorph@<commit>, corpus-flag, corpus-cyr.
Usage: .venv/bin/python -I tools/lexicon/build_lexicon.py
"""
import collections
import csv
import pathlib
import re
import sys
import unicodedata

ROOT = pathlib.Path(__file__).resolve().parents[2]
UZMORPH = ROOT / "tools" / "cache" / "uzmorph"
FREQ = ROOT / "tools" / "cache" / "freq"
OUT = ROOT / "data" / "lexicon" / "stems.tsv"
REPORT = ROOT / "data" / "lexicon" / "stems-report.md"

APOS = "'`‘’´ʻʼʹʽˈ"
OKINA, TUTUQ = "ʻ", "ʼ"
VALID = re.compile(r"^[abcdefghijklmnopqrstuvxyzʻʼ]+$")
VOWELS = set("aeiou")


def canon(word: str) -> str:
    out = []
    for c in word:
        if c in APOS:
            out.append(OKINA if out and out[-1] in "oOgG" else TUTUQ)
        else:
            out.append(c)
    return unicodedata.normalize("NFC", "".join(out))


def well_formed(w: str) -> bool:
    if not VALID.match(w):
        return False
    if re.search(r"c(?!h)", w):  # c only in ch
        return False
    if re.search(r"(?<![og])ʻ", w) or re.search(r"ʼʼ|^ʼ", w):
        return False
    if not any(v in w for v in VOWELS):
        return False
    return True


def fix_ts(w: str) -> str:
    """Official lat95 writes Cyrillic ц as s at the start and after consonants (sement, aksiya,
    stansiya) and as ts only after vowels (militsiya); uzmorph has some old ts spellings."""
    out = []
    i = 0
    while i < len(w):
        if w.startswith("ts", i) and (i == 0 or (w[i - 1] not in "aeiou" and w[i - 1] != OKINA and w[i - 1] != "s")):
            out.append("s")
            i += 2
            continue
        out.append(w[i])
        i += 1
    return "".join(out)


def load_uzmorph():
    commit = (UZMORPH / "COMMIT").read_text().strip()[:7]
    stats = collections.Counter()
    entries = {}
    with open(UZMORPH / "root.csv", encoding="utf-8") as f:
        for row in csv.DictReader(f):
            raw, pos = (row.get("stem") or "").strip(), (row.get("pos") or "").strip()
            w = canon(raw.lower())
            if not w or w.startswith("-") or w.endswith("-") or " " in w or "--" in w:
                stats["skipped: space/suffix entry"] += 1
                continue
            cls = {"VERB": "V", "NOUN": "N", "PRN": "N", "ADJ": "A", "ADV": "A", "NUM": "NUM"}.get(pos, "W")
            if w.endswith("moq") and len(w) > 4 and pos in ("VERB", "PRN", "NOUN"):
                w, cls = w[:-3], "V"
                stats["infinitive → verb stem"] += 1
            if not all(well_formed(part) for part in w.split("-")):
                stats["skipped: letters not used in Uzbek / malformed"] += 1
                continue
            if "-" in w:
                stats["hyphenated compound"] += 1
            fixed = "-".join(fix_ts(part) for part in w.split("-"))
            if fixed != w:
                stats["normalised ts → s (word start / after consonant)"] += 1
                w = fixed
            key = (w, cls)
            if key in entries:
                stats["duplicates"] += 1
                continue
            entries[key] = f"uzmorph@{commit}"
            stats[f"class {cls}"] += 1
    return entries, stats, commit


# ─────────────────────────── Stage 2: corpus evidence ───────────────────────────

POSS = ["i", "im", "ing", "imiz", "ingiz", "ini", "ining", "iga", "ida", "idan", "imni", "imga", "imda", "imdan"]
CASES = ["", "lar", "ni", "ning", "ga", "da", "dan", "i", "si", "lari", "larni", "larga", "larda"]
CYR_SUFFIXES = ["", "лар", "ни", "нинг", "га", "да", "дан", "и", "си", "лари", "ларни", "ларга", "ларда"]


def load_freq(names):
    exact = collections.Counter()
    for name in names:
        path = FREQ / f"{name}.tsv"
        if not path.exists():
            continue
        with path.open(encoding="utf-8") as f:
            for line in f:
                w, n = line.rstrip("\n").split("\t")
                exact[w] += int(n)
    lower = collections.Counter()
    title = collections.Counter()
    for w, n in exact.items():
        lw = w.lower()
        lower[lw] += n
        if w[:1].isupper() and w[1:] == w[1:].lower():
            title[lw] += n
    return exact, lower, title


def drop_last_vowel(w):
    if len(w) < 3 or w[-1] in VOWELS:
        return None
    for i in range(len(w) - 2, 0, -1):
        if w[i] in VOWELS:
            n = 2 if w[i] == "o" and i + 1 < len(w) and w[i + 1] == OKINA else 1
            return w[:i] + w[i + n:]
    return None


def alt_kq(w):
    return w[:-1] + "g" if w.endswith("k") else w[:-1] + "g" + OKINA if w.endswith("q") else None


def syllables(w):
    return sum(c in VOWELS for c in w)


def evidence(freq, stem, suffixes):
    return sum(freq.get(stem + s, 0) for s in suffixes)


# Latin → Cyrillic by rule (enough for candidate generation; the C# engine is authoritative)
L2C = [("sʼh", "сҳ"), ("oʻ", "ў"), ("gʻ", "ғ"), ("sh", "ш"), ("ch", "ч"), ("yo", "ё"), ("yu", "ю"), ("ya", "я"),
       ("ye", "е"), ("ʼ", "ъ"), ("a", "а"), ("b", "б"), ("d", "д"), ("e", "е"), ("f", "ф"), ("g", "г"), ("h", "ҳ"),
       ("i", "и"), ("j", "ж"), ("k", "к"), ("l", "л"), ("m", "м"), ("n", "н"), ("o", "о"), ("p", "п"), ("q", "қ"),
       ("r", "р"), ("s", "с"), ("t", "т"), ("u", "у"), ("v", "в"), ("x", "х"), ("y", "й"), ("z", "з")]


C2L = {"а": "a", "б": "b", "в": "v", "г": "g", "д": "d", "ж": "j", "з": "z", "и": "i", "й": "y", "к": "k",
       "л": "l", "м": "m", "н": "n", "о": "o", "п": "p", "р": "r", "с": "s", "т": "t", "у": "u", "ф": "f",
       "х": "x", "ч": "ch", "ш": "sh", "ъ": "ʼ", "ь": "", "э": "e", "ю": "yu", "я": "ya", "ё": "yo",
       "ў": "oʻ", "қ": "q", "ғ": "gʻ", "ҳ": "h"}


def cyr_to_lat_rule(c):
    out = []
    for i, ch in enumerate(c):
        if ch == "е":
            out.append("ye" if i == 0 or c[i - 1] in "аеёиоуэюяўъь" else "e")
        elif ch == "ц":
            out.append("ts" if i > 0 and c[i - 1] in "аеёиоуэюяў" else "s")
        else:
            out.append(C2L.get(ch, ch))
    return "".join(out)


def to_cyr(w):
    out, i = [], 0
    while i < len(w):
        for a, b in L2C:
            if w.startswith(a, i):
                if a == "e" and (i == 0 or w[i - 1] in "aeiou"):
                    b = "э"
                if a == "yo" and w.startswith("yoʻ", i):
                    continue
                out.append(b)
                i += len(a)
                break
        else:
            out.append(w[i])
            i += 1
    return "".join(out)


def cyr_candidates(lat, base):
    """Spellings the letter rules cannot produce: ь, ц, э, йо, ье (Russian loans mostly)."""
    cands = set()
    cons = "бвгдзклмнпрстфхчшжц"
    for i in range(1, len(base) + 1):
        if base[i - 1] in "лнртдсзвпмк" and (i == len(base) or base[i] in cons + "юяеё"):
            cands.add(base[:i] + "ь" + base[i:])
    for i, ch in enumerate(base):
        if ch == "с" and (i == 0 or base[i - 1] in cons):
            cands.add(base[:i] + "ц" + base[i + 1:])
        if ch == "е" and i > 0:
            cands.add(base[:i] + "э" + base[i + 1:])
        if ch == "ё" and i > 0 and base[i - 1] in "аоуэи":
            cands.add(base[:i] + "йо" + base[i + 1:])
    if "тс" in base:
        cands.add(base.replace("тс", "ц"))
    cands.discard(base)
    return cands


def main():
    entries, stats, commit = load_uzmorph()
    closed = set()
    for line in (ROOT / "data" / "lexicon" / "closed.tsv").read_text(encoding="utf-8").splitlines():
        if line and not line.startswith("#"):
            c = line.split("\t")
            if len(c) > 1 and c[1] == "W":
                closed.add(c[0])
    # pronoun/function-word forms are defined by hand; content-word homographs (bor "go") stay
    for key in [k for k in entries if k[0] in closed]:
        del entries[key]
        stats["removed: function word defined in closed.tsv"] += 1
    # official spellings from the transliteration exceptions replace rule-made forms (byudjet → budjet)
    for line in (ROOT / "data" / "orthography" / "exceptions.tsv").read_text(encoding="utf-8").splitlines():
        if not line or line.startswith("#"):
            continue
        c = [x.split("#")[0].strip() for x in line.split("\t")]
        if len(c) < 2 or not c[0] or not c[1]:
            continue
        cyr_form, lat_form = c[0], canon(c[1])
        rule_lat = canon(cyr_to_lat_rule(cyr_form))
        for (w, cls) in list(entries):
            if w == rule_lat and w != lat_form:
                src = entries.pop((w, cls))
                entries[(lat_form, cls)] = src + "+exception"
                stats["official spelling from exceptions.tsv"] += 1
        if not any(w == lat_form for (w, _) in entries):
            entries[(lat_form, "N")] = "exceptions.tsv"
            stats["added from exceptions.tsv"] += 1
    flags = collections.defaultdict(set)
    cyr = {}
    variants = []
    have_corpus = (FREQ / "news.lat.tsv").exists()
    if have_corpus:
        _, lat, title = load_freq(["news.lat", "books.lat", "telegram.lat"])
        _, cyrf, _ = load_freq(["books.cyr", "telegram.cyr", "news.cyr"])
        words = {w for (w, _) in entries}
        # (a) k → g / q → gʻ, (b) vowel drop: decided by possessive forms in the corpus
        for (w, cls) in list(entries):
            if cls not in ("N", "A"):
                continue
            for kind, alt in (("kq", alt_kq(w)),):
                if alt is None:
                    continue
                a, b = evidence(lat, alt, POSS), evidence(lat, w, POSS)
                if a >= 3 and a > 2 * b:
                    flags[(w, cls)].add(kind)
                    stats[f"flag {kind} (corpus)"] += 1
                elif kind == "kq" and a == 0 and b == 0 and syllables(w) >= 2:
                    flags[(w, cls)].add(kind)
                    stats["flag kq (rule 34 default, no evidence)"] += 1
        # curated flags (tools/lexicon/curated_flags.tsv): vowel drop, monosyllabic kq, loanwords without kq
        for line in (ROOT / "tools" / "lexicon" / "curated_flags.tsv").read_text(encoding="utf-8").splitlines():
            if not line or line.startswith("#"):
                continue
            lemma, fl = line.split("\t")[:2]
            lemma = canon(lemma)
            for cls in ("N", "A", "V"):
                if (lemma, cls) not in entries:
                    continue
                if fl.startswith("-"):
                    flags[(lemma, cls)].discard(fl[1:])
                    stats[f"curated: no {fl[1:]}"] += 1
                else:
                    if fl == "drop":
                        alt = drop_last_vowel(lemma)
                        a, b = evidence(lat, alt, POSS), evidence(lat, lemma, POSS)
                        stats[f"curated drop (corpus {'agrees' if a > b else 'no evidence' if a == b == 0 else 'DISAGREES'})"] += 1
                    flags[(lemma, cls)].add(fl)
        # stems that are only the alternate form of another stem (shahr ← shahar, tilag ← tilak)
        alternates = {}
        for (w, cls), fl in flags.items():
            if "drop" in fl:
                alternates[drop_last_vowel(w)] = w
            if "kq" in fl:
                alternates[alt_kq(w)] = w
        for (w, cls) in list(entries):
            if w in alternates and lat.get(w, 0) < 0.05 * max(1, lat.get(alternates[w], 0)):
                del entries[(w, cls)]
                stats["removed: alternate form of another stem"] += 1
        # (c) proper nouns: written with a capital in ≥ 98 % of ≥ 50 occurrences
        for (w, cls) in list(entries):
            total, cap = lat.get(w, 0), title.get(w, 0)
            if total >= 50 and cap >= 0.98 * total and cls in ("N", "W", "A"):
                src = entries.pop((w, cls))
                name = w[0].upper() + w[1:]
                if (name, "NP") not in entries:
                    entries[(name, "NP")] = src + "+corpus-case"
                    flags[(name, "NP")] = flags.pop((w, cls), set())
                stats["proper noun (corpus case)"] += 1
        # (e) irregular Cyrillic spellings. A final ь drops before suffixes (медаль → медаллар), so
        # for final-ь candidates only the bare form distinguishes them from the rule spelling.
        exception_lemmas = set()
        for line in (ROOT / "data" / "orthography" / "exceptions.tsv").read_text(encoding="utf-8").splitlines():
            if line and not line.startswith("#") and "\t" in line:
                exception_lemmas.add(canon(line.split("\t")[1].split("#")[0].strip()))
        for (w, cls) in list(entries):
            if w in exception_lemmas:
                continue
            base = to_cyr(w.lower())
            best, best_ev, best_base_ev = None, 0, 0
            for cand in cyr_candidates(w, base):
                if cand.endswith("ь") and cand[:-1] == base:
                    ev, base_ev = cyrf.get(cand, 0), cyrf.get(base, 0)
                else:
                    ev, base_ev = evidence(cyrf, cand, CYR_SUFFIXES), evidence(cyrf, base, CYR_SUFFIXES)
                if ev > best_ev:
                    best, best_ev, best_base_ev = cand, ev, base_ev
            form = None if not best else (best if cls != "NP" else best[0].upper() + best[1:])
            if best and best_ev >= 5 and best_ev > 3 * best_base_ev:
                cyr[(w, cls)] = form
                stats["Cyrillic irregular (corpus)"] += 1
            elif best and best_ev >= 50 and best_ev * 2 >= best_base_ev:
                # both spellings in wide use (нефть / нефт): accept both
                variants.append(((w, cls), form))
                stats["Cyrillic variant kept beside the rule form (corpus)"] += 1
        # adjectives that uzmorph tags as nouns: the comparative -roq is attested
        for (w, cls) in list(entries):
            if cls == "N" and (w, "A") not in entries and evidence(lat, w, ["roq", "roqdir", "rogʻi", "roqqa", "roqda"]) >= 3:
                entries[(w, "A")] = entries[(w, cls)] + "+corpus-roq"
                flags[(w, "A")] = set(flags.get((w, cls), set()))
                stats["adjective (corpus -roq)"] += 1
    rows = sorted(entries.items(), key=lambda kv: (kv[0][0].lower(), kv[0][1]))
    with OUT.open("w", encoding="utf-8") as f:
        f.write("# UzImlo stem lexicon — generated by tools/lexicon/build_lexicon.py; review changes in git diff.\n")
        f.write(f"# Sources: uzmorph root.csv (MIT, github.com/UlugbekSalaev/uzmorph @ {commit}); corpus evidence\n")
        f.write("# from tahrirchi/uz-crawl and murodbek/uz-books (Apache-2.0). Format: lemma\tclass\tflags\tcyr\tsource\n")
        extra = collections.defaultdict(list)
        for key, form in variants:
            extra[key].append(form)
        for (w, cls), src in rows:
            fl = flags.get((w, cls), set())
            if fl:
                src += "+corpus-flag"
            c = cyr.get((w, cls), "")
            if c:
                src += "+corpus-cyr"
            out_cls = "NL" if cls == "N" and w.endswith("iya") else cls
            f.write(f"{w}\t{out_cls}\t{','.join(sorted(fl))}\t{c}\t{src}\n")
            for form in extra.get((w, cls), []):
                f.write(f"{w}\t{out_cls}\t{','.join(sorted(fl))}\t{form}\t{src}+corpus-cyr-variant\n")
    lines = ["# Stem lexicon report", "", f"Entries written: {len(rows)}", ""]
    lines += [f"- {k}: {v}" for k, v in sorted(stats.items())]
    REPORT.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("\n".join(lines))


if __name__ == "__main__":
    main()

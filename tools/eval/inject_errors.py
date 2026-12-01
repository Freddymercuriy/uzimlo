#!/usr/bin/env python3
"""Inject spelling errors into clean evaluation text (brief §9), deterministically.

For each line of a clean text, ~RATE of the eligible words (≥ 3 letters, one script, no digits) get
one error drawn from the error model of brief §6.5:
  Uzbek confusions — x↔h, oʻ↔o, oʻ↔u, gʻ↔g, q↔k, i↔u, a↔o, tutuq belgisi missing/extra, single↔double
  consonant (Cyrillic: х↔ҳ, ў↔у/о, ғ↔г, қ↔к, и↔у, а↔о, ъ missing/extra, ь missing, е↔э, doubling);
  generic typos — adjacent key (Uzbek Latin QWERTY / Uzbek Cyrillic layout), transposition,
  deletion, insertion.
Errors that happen to produce another valid word are NOT removed: they count as misses, so the
detection rate is honest. Output TSV: id, line (corrupted), start, length, corrupted, original, type.

Usage: inject_errors.py IN.txt OUT.tsv --script lat95|cyr [--rate 0.1] [--seed 2026]
"""
import random
import re
import sys

OKINA, TUTUQ = "ʻ", "ʼ"
LAT_ROWS = ["qwertyuiop", "asdfghjkl", "zxcvbnm"]
CYR_ROWS = ["йцукенгшўзхъ", "фқвапролджэ", "ячсмитьбю"]
WORD = re.compile(r"[^\W\d_](?:[^\W\d_]|[ʻʼ'‘’](?=[^\W\d_])|(?<=[oOgG])[ʻʼ'‘’])*")


def neighbours(rows):
    pos = {}
    for r, row in enumerate(rows):
        for c, ch in enumerate(row):
            pos[ch] = (r, c)
    out = {}
    for ch, (r, c) in pos.items():
        out[ch] = [o for o, (r2, c2) in pos.items() if o != ch and abs(r - r2) <= 1 and abs(c - c2) <= 1]
    return out


LAT_NB, CYR_NB = neighbours(LAT_ROWS), neighbours(CYR_ROWS)


def replace_one(w, a, b, rng):
    idx = [m.start() for m in re.finditer(re.escape(a), w)]
    if not idx:
        return None
    i = rng.choice(idx)
    return w[:i] + b + w[i + len(a):]


def uzbek_latin(w, rng):
    ops = [("x", "h"), ("h", "x"), ("oʻ", "o"), ("o", "oʻ"), ("oʻ", "u"), ("gʻ", "g"), ("g", "gʻ"), ("q", "k"),
           ("k", "q"), ("i", "u"), ("u", "i"), ("a", "o"), ("o", "a"), (TUTUQ, "")]
    rng.shuffle(ops)
    for a, b in ops:
        r = replace_one(w, a, b, rng)
        if r and r != w:
            return r, f"{a or '∅'}→{b or '∅'}"
    return None


def uzbek_cyrillic(w, rng):
    ops = [("х", "ҳ"), ("ҳ", "х"), ("ў", "у"), ("ў", "о"), ("у", "ў"), ("ғ", "г"), ("г", "ғ"), ("қ", "к"), ("к", "қ"),
           ("и", "у"), ("у", "и"), ("а", "о"), ("о", "а"), ("ъ", ""), ("ь", ""), ("е", "э"), ("э", "е")]
    rng.shuffle(ops)
    for a, b in ops:
        r = replace_one(w, a, b, rng)
        if r and r != w:
            return r, f"{a}→{b or '∅'}"
    return None


def tutuq_extra(w, rng, cyr):
    vowels = "аеиоуўэ" if cyr else "aeiou"
    idx = [i for i in range(1, len(w)) if w[i - 1] in vowels and w[i] not in vowels and w[i] not in (OKINA, TUTUQ)]
    if not idx:
        return None
    i = rng.choice(idx)
    return w[:i] + ("ъ" if cyr else TUTUQ) + w[i:], "tutuq extra"


def doubling(w, rng, cyr):
    vowels = set("аеёиоуўэюя" if cyr else "aeiou") | {OKINA, TUTUQ}
    doubles = [i for i in range(1, len(w)) if w[i] == w[i - 1] and w[i] not in vowels]
    if doubles and rng.random() < 0.6:
        i = rng.choice(doubles)
        return w[:i] + w[i + 1:], "double→single"
    singles = [i for i in range(1, len(w) - 1) if w[i] not in vowels and w[i].isalpha() and w[i - 1] != w[i]]
    if not singles:
        return None
    i = rng.choice(singles)
    return w[:i] + w[i] + w[i:], "single→double"


def generic(w, rng, cyr):
    letters = [i for i, ch in enumerate(w) if ch.isalpha() and ch not in (OKINA, TUTUQ)]
    if len(letters) < 2:
        return None
    kind = rng.choice(["adjacent", "transpose", "delete", "insert"])
    nb = CYR_NB if cyr else LAT_NB
    i = rng.choice(letters)
    if kind == "adjacent" and w[i].lower() in nb:
        return w[:i] + rng.choice(nb[w[i].lower()]) + w[i + 1:], "adjacent key"
    if kind == "transpose" and i + 1 < len(w) and w[i + 1].isalpha() and w[i] != w[i + 1] and w[i + 1] not in (OKINA, TUTUQ):
        return w[:i] + w[i + 1] + w[i] + w[i + 2:], "transposition"
    if kind == "delete":
        return w[:i] + w[i + 1:], "deletion"
    alphabet = "абвгдежзийклмнопрстуфхчшэюяўқғҳ" if cyr else "abdefghijklmnopqrstuvxyz"
    return w[:i] + rng.choice(alphabet) + w[i:], "insertion"


def corrupt(w, rng, cyr):
    r = rng.random()
    if r < 0.55:
        out = uzbek_cyrillic(w, rng) if cyr else uzbek_latin(w, rng)
    elif r < 0.65:
        out = tutuq_extra(w, rng, cyr)
    elif r < 0.75:
        out = doubling(w, rng, cyr)
    else:
        out = None
    return out or generic(w, rng, cyr)


def main(argv):
    src, dst = argv[1], argv[2]
    script = argv[argv.index("--script") + 1]
    rate = float(argv[argv.index("--rate") + 1]) if "--rate" in argv else 0.1
    seed = int(argv[argv.index("--seed") + 1]) if "--seed" in argv else 2026
    rng = random.Random(seed)
    cyr = script == "cyr"
    n = 0
    with open(src, encoding="utf-8") as fin, open(dst, "w", encoding="utf-8") as fout:
        fout.write(f"# id\tline\tstart\tlength\tcorrupted\toriginal\ttype — inject_errors.py seed={seed} rate={rate}\n")
        for line in fin:
            line = line.rstrip("\n")
            words = [m for m in WORD.finditer(line) if len(m.group(0)) >= 3]
            chosen = [m for m in words if rng.random() < rate]
            if not chosen:
                continue
            m = rng.choice(chosen)  # one error per line keeps contexts independent
            w = m.group(0)
            if w.isupper() or any(ch.isdigit() for ch in w):
                continue
            out = corrupt(w, rng, cyr)
            if not out or out[0] == w:
                continue
            bad, kind = out
            corrupted_line = line[: m.start()] + bad + line[m.end():]
            n += 1
            fout.write(f"{n}\t{corrupted_line}\t{m.start()}\t{len(bad)}\t{bad}\t{w}\t{kind}\n")
    print(f"{dst}: {n} errors", file=sys.stderr)


if __name__ == "__main__":
    main(sys.argv)

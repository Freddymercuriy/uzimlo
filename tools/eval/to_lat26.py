#!/usr/bin/env python3
"""Derive a lat26 evaluation file from a lat95 one (brief §9): oʻ→ö, gʻ→ğ, sh→ş, ch→ç, sʼh→sh
(ADR 0003), case-aware; recomputes offsets in error TSV files. Usage: to_lat26.py IN OUT"""
import re, sys
RULES = [("sʼh", "sh"), ("Sʼh", "Sh"), ("oʻ", "ö"), ("Oʻ", "Ö"), ("gʻ", "ğ"), ("Gʻ", "Ğ"),
         ("SH", "Ş"), ("Sh", "Ş"), ("sh", "ş"), ("CH", "Ç"), ("Ch", "Ç"), ("ch", "ç")]
PAT = re.compile("|".join(re.escape(a) for a, _ in RULES))
MAP = dict(RULES)
APOS = "'`\u2018\u2019\u00b4\u02bb\u02bc"
def canon(s):  # apostrophe variants → ʻ after o/g, ʼ elsewhere (as UzImlo's WordNormalizer)
    return re.sub("([oOgG]?)([" + APOS + "])(?=\\w)|(?<=[oOgG])([" + APOS + "])", lambda m: (m.group(1) or "") + ("\u02bb" if (m.group(1) or (m.group(3) and True)) else "\u02bc"), s)
def conv(s): return PAT.sub(lambda m: MAP[m.group(0)], canon(s))
src, dst = sys.argv[1], sys.argv[2]
with open(src, encoding="utf-8") as f, open(dst, "w", encoding="utf-8") as out:
    for line in f:
        line = line.rstrip("\n")
        if src.endswith(".tsv") and line and not line.startswith("#") and len(line.split("\t")) == 2:
            line = "\t".join(conv(x) for x in line.split("\t"))
        elif src.endswith(".tsv") and line and not line.startswith("#"):
            c = line.split("\t")
            start, length = int(c[2]), int(c[3])
            c[2] = str(len(conv(c[1][:start])))
            c[3] = str(len(conv(c[4])))
            c[1], c[4], c[5] = conv(c[1]), conv(c[4]), conv(c[5])
            line = "\t".join(c)
        elif not src.endswith(".tsv"):
            line = conv(line)
        out.write(line + "\n")

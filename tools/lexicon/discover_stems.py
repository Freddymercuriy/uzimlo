#!/usr/bin/env python3
"""Stage 3: discover stems missing from the lexicon (admission policy of ADR 0002).

Frequent corpus forms that the current compiled lexicon rejects are grouped under candidate stems
by stripping common suffix chains. A candidate is admitted only if
  * its forms occur ≥ MIN_TOTAL times in total and in ≥ 2 independent corpora (≥ 3 times each):
    news (Latin), books (Latin), telegram (Latin), and the Cyrillic corpora (forms converted by rule);
  * it is not a likely misspelling of a known word: no variant under the common Uzbek confusions
    (x↔h, oʻ↔o, gʻ↔g, q↔k, i↔u, a↔o, single↔double consonant, tutuq ±) is a known word that is
    ≥ 10× more frequent;
  * it is well formed (Uzbek Latin letters, a vowel, ≥ 3 letters).
Class: V when unambiguous verbal endings dominate, NP when ≥ 95 % of occurrences are capitalised,
otherwise N. Output: data/lexicon/discovered.tsv (provenance and counts per line).

Requires: tools/cache/freq (corpus_freq.py) and a Release build of the CLI.
Usage: .venv/bin/python -I tools/lexicon/discover_stems.py
"""
import collections
import pathlib
import re
import subprocess
import sys
import tempfile

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from build_lexicon import canon, well_formed, cyr_to_lat_rule, to_cyr, alt_kq, evidence, POSS, OKINA, TUTUQ  # noqa: E402

ROOT = pathlib.Path(__file__).resolve().parents[2]
FREQ = ROOT / "tools" / "cache" / "freq"
OUT = ROOT / "data" / "lexicon" / "discovered-names.tsv"
CANDIDATES = ROOT / "tools" / "lexicon" / "review" / "candidates-common.tsv"
REVIEWED = ROOT / "tools" / "lexicon" / "review" / "reviewed-common.tsv"
OUT_COMMON = ROOT / "data" / "lexicon" / "discovered-common.tsv"
CLI = ["dotnet", str(ROOT / "src" / "UzImlo.Cli" / "bin" / "Release" / "net10.0" / "uzimlo-cli.dll")]
MIN_FORM = 5
MIN_TOTAL = 50
MIN_EDITED = 30         # proper nouns: occurrences in edited text (news or books)
MIN_EDITED_COMMON = 100 # common words: occurrences in edited text
MIN_BARE_COMMON = 10    # common words: the bare stem itself must be attested in edited text
FOREIGN = set("""the and of to in is for on with by at from as are be this that or it an was not you we
all can new will has have more one about your our de la le et des les en el los del und der die das""".split())
RUSSIAN_ENDINGS = ("ogo", "omu", "skom", "skoy", "skiy", "skaya", "nyy", "yye", "iye", "ykh", "ymi", "ostyu", "eniye", "aniye", "yami", "ovaniye", "nogo", "noy", "ennyy", "stvennyy", "tsiya")

NOMINAL = ["", "lar", "ni", "ning", "ga", "ka", "qa", "da", "dan", "dagi", "gacha", "i", "si", "im", "ing", "imiz",
           "ingiz", "lari", "larni", "larning", "larga", "larda", "lardan", "laridan", "larida", "lariga", "larini",
           "larining", "laridagi", "ini", "ining", "iga", "ida", "idan", "idagi", "sini", "sining", "siga", "sida",
           "sidan", "sidagi", "imni", "imga", "imda", "imdan", "imizni", "imizga", "imizda", "imizning", "ingizni",
           "li", "lik", "likni", "likka", "likda", "likdan", "ligi", "ligini", "ligiga", "ligida", "ligidan", "siz",
           "chi", "chilar", "chilik", "cha", "dir", "mi", "lardagi", "dagilar", "liklar", "lilar"]
VERBAL = ["di", "dim", "ding", "dik", "dingiz", "dilar", "adi", "ydi", "adilar", "ydilar", "aman", "yman", "yapti",
          "yaptilar", "ib", "gan", "kan", "qan", "ganlar", "gani", "ganini", "ganligi", "ganda", "gandan", "ganidan",
          "uvchi", "vchi", "uvchilar", "moq", "moqda", "moqchi", "sa", "sin", "madi", "magan", "may", "masdan",
          "ayotgan", "yotgan", "adigan", "ydigan", "ilgan", "ildi", "ilib", "ish", "ishni", "ishga", "ishda", "ishi"]
CHAINS = sorted(set(NOMINAL + VERBAL), key=len, reverse=True)
UNAMBIGUOUS_VERBAL = set(VERBAL) - {"ish", "ishni", "ishga", "ishda", "ishi", "sa", "gani"}


def load(name):
    c = collections.Counter()
    path = FREQ / f"{name}.tsv"
    with path.open(encoding="utf-8") as f:
        for line in f:
            w, n = line.rstrip("\n").split("\t")
            c[w] += int(n)
    return c


def cli_unknown(words, script):
    with tempfile.NamedTemporaryFile("w", encoding="utf-8", suffix=".txt", delete=False) as tmp:
        tmp.write("\n".join(words) + "\n")
        name = tmp.name
    with open(name, encoding="utf-8") as stdin:
        out = subprocess.run(CLI + ["unknown", "--script", script], stdin=stdin, capture_output=True, text=True, check=True).stdout
    pathlib.Path(name).unlink()
    return set(out.split())


def confusion_variants(w):
    """Spellings a writer might have meant (single edits of the common Uzbek confusions)."""
    out = set()
    pairs = [("x", "h"), ("h", "x"), ("oʻ", "o"), ("o", "oʻ"), ("gʻ", "g"), ("g", "gʻ"), ("q", "k"), ("k", "q"),
             ("i", "u"), ("u", "i"), ("a", "o"), ("o", "a"), (TUTUQ, ""), ("e", "ye"), ("ye", "e"), ("ya", "a"),
             ("yu", "u"), ("yo", "o"), ("ts", "s"), ("s", "ts"), ("y", "i"), ("i", "y"), ("j", "dj"), ("dj", "j")]
    for a, b in pairs:
        start = 0
        while (i := w.find(a, start)) >= 0:
            out.add(w[:i] + b + w[i + len(a):])
            start = i + 1
    for i in range(1, len(w)):
        if w[i] == w[i - 1] and w[i] not in "aeiou":
            out.add(w[:i] + w[i + 1:])  # aval ← avval
        elif w[i] not in "aeiou" + OKINA + TUTUQ:
            out.add(w[:i] + w[i] + w[i:])  # avval ← aval
    for i in range(1, len(w)):
        if w[i - 1] in "aeiou":
            out.add(w[:i] + TUTUQ + w[i:])
    out.discard(w)
    return out


def main():
    sources = {name: load(name) for name in ("news.lat", "books.lat", "telegram.lat")}
    cyr_sources = {name: load(name) for name in ("books.cyr", "telegram.cyr", "news.cyr")}
    # lower-case aggregates per source; Cyrillic forms converted to Latin by rule (Russian words excluded)
    per_source = {}
    total = collections.Counter()
    title = collections.Counter()
    for name, c in sources.items():
        agg = collections.Counter()
        for w, n in c.items():
            lw = canon(w.lower())
            agg[lw] += n
            if w[:1].isupper() and w[1:] == w[1:].lower():
                title[lw] += n
        per_source[name] = agg
        total.update(agg)
    cyr_agg = collections.Counter()
    cyr_surface = {}
    for name, c in cyr_sources.items():
        for w, n in c.items():
            lw = w.lower()
            if any(ch in lw for ch in "щыэ") and not lw.startswith("э") or lw.endswith(("ого", "ому", "ыми", "ие", "ых", "ой", "ей", "ый")):
                continue  # Russian
            lat = canon(cyr_to_lat_rule(lw))
            cyr_agg[lat] += n
            cyr_surface.setdefault(lat, lw)
            if w[:1].isupper() and w[1:] == w[1:].lower():
                title[lat] += n
    per_source["cyr"] = cyr_agg
    for lat, n in cyr_agg.items():
        total[lat] += n
    # forms rejected by the current lexicon
    frequent = [w for w, n in total.items() if n >= 5 and all(well_formed(p) for p in w.split("-")) and "-" not in w]
    print(f"frequent well-formed forms: {len(frequent)}", file=sys.stderr)
    unknown = cli_unknown(frequent, "lat95")
    print(f"rejected by the lexicon: {len(unknown)}", file=sys.stderr)
    # candidate stems
    support = collections.Counter()
    forms = collections.defaultdict(set)
    verbal = collections.Counter()
    for f in unknown:
        n = total[f]
        for chain in CHAINS:
            if chain and not f.endswith(chain):
                continue
            stem = f[: len(f) - len(chain)] if chain else f
            if len(stem) < 3 or not any(v in stem for v in "aeiou") or not well_formed(stem):
                continue
            support[stem] += n
            forms[stem].add(f)
            if chain in UNAMBIGUOUS_VERBAL:
                verbal[stem] += n
    # never admitted: suffix chains written apart, rule spellings of official exceptions (sentyabr, byudjet)
    SUFFIX_WORDS = set(CHAINS)
    blocked = set()
    for line in (ROOT / "data" / "orthography" / "exceptions.tsv").read_text(encoding="utf-8").splitlines():
        if line and not line.startswith("#") and "\t" in line:
            c = [x.split("#")[0].strip() for x in line.split("\t")]
            rule = canon(cyr_to_lat_rule(c[0]))
            if rule != canon(c[1]):
                blocked.add(rule)
    # greedy admission: stems explaining most forms first; a form is explained once
    explained = set()
    admitted = []
    known_cache = {}
    order = sorted(support, key=lambda s: (-len(forms[s]), -support[s], len(s)))
    for stem in order:
        fs = forms[stem] - explained
        sup = sum(total[f] for f in fs)
        if sup < MIN_TOTAL or len(fs) == 0:
            continue
        src_ok = [name for name, agg in per_source.items() if sum(agg.get(f, 0) for f in fs) >= MIN_FORM]
        edited = sum(per_source["news.lat"].get(f, 0) + per_source["books.lat"].get(f, 0) for f in fs)
        if len(src_ok) < 2 or edited < MIN_EDITED or stem.endswith(RUSSIAN_ENDINGS) or stem in FOREIGN or stem in SUFFIX_WORDS or stem in blocked:
            continue
        proper = total.get(stem, 0) >= 10 and title.get(stem, 0) >= 0.95 * total.get(stem, 0)
        bare_edited = per_source["news.lat"].get(stem, 0) + per_source["books.lat"].get(stem, 0)
        if not proper and (edited < MIN_EDITED_COMMON or len(src_ok) < 3 or bare_edited < MIN_BARE_COMMON):
            continue
        admitted.append((stem, fs, sup, src_ok))
        explained |= fs
    # misspelling check against known words: compare whole paradigms (the same suffix chains)
    def chains_of(stem, fs):
        return [f[len(stem):] for f in fs]

    variant_forms = {}
    for stem, fs, sup, src_ok in admitted:
        for v in confusion_variants(stem):
            variant_forms[(stem, v)] = [v + c for c in chains_of(stem, fs)]
    probe = sorted({f for fl in variant_forms.values() for f in fl if total.get(f, 0) > 0})
    # a lower-case form is known if it or its capitalised form is accepted (proper nouns: Oʻzbekiston)
    unknown_lower = cli_unknown(probe, "lat95") if probe else set()
    unknown_title = cli_unknown([f[0].upper() + f[1:] for f in probe], "lat95") if probe else set()
    unknown_probe = {f for f in unknown_lower if (f[0].upper() + f[1:]) in unknown_title}
    rows = []
    rejected = collections.Counter()
    for stem, fs, sup, src_ok in admitted:
        better = False
        for v in confusion_variants(stem):
            vsup = sum(total.get(f, 0) for f in variant_forms[(stem, v)] if f not in unknown_probe)
            if vsup >= 5 * sup:
                better = True
                break
        if better:
            rejected["likely misspelling of a known word"] += 1
            continue
        cap = title.get(stem, 0) / max(1, total.get(stem, 0)) if total.get(stem, 0) >= 10 else 0
        if cap >= 0.95:
            cls, lemma = "NP", stem[0].upper() + stem[1:]
        elif verbal[stem] >= 0.6 * sup:
            cls, lemma = "V", stem
        else:
            cls, lemma = "N", stem
        flags = ""
        if cls in ("N", "NP") and alt_kq(stem) and evidence(total, alt_kq(stem), POSS) > 2 * evidence(total, stem, POSS) and evidence(total, alt_kq(stem), POSS) >= 3:
            flags = "kq"
        cyr = cyr_surface.get(stem, "")
        if cyr and cyr == to_cyr(stem):
            cyr = ""
        if cls == "NP" and cyr:
            cyr = cyr[0].upper() + cyr[1:]
        counts = ",".join(f"{name}={sum(per_source[name].get(f, 0) for f in fs)}" for name in per_source)
        rows.append((lemma, cls, flags, cyr, f"corpus({counts};forms={len(fs)})"))
    rows.sort(key=lambda r: r[0].lower())
    names = [r for r in rows if r[1] == "NP"]
    common = [r for r in rows if r[1] != "NP"]
    with OUT.open("w", encoding="utf-8") as f:
        f.write("# Proper nouns discovered in the corpora (tools/lexicon/discover_stems.py): capitalised in ≥ 95 % of\n")
        f.write(f"# occurrences, ≥ {MIN_EDITED} times in edited text, ≥ 2 independent corpora, no more frequent spelling nearby.\n")
        f.write("# Corpora: tahrirchi/uz-crawl (news, telegram_blogs), murodbek/uz-books (Apache-2.0). lemma\tclass\tflags\tcyr\tsource\n")
        for r in names:
            f.write("\t".join(r) + "\n")
    # common words need a human decision: candidates are written for review (not loaded by the compiler)
    def support(r):
        return sum(int(x) for x in re.findall(r"=(\d+)", r[4].split(";forms")[0]))
    CANDIDATES.parent.mkdir(parents=True, exist_ok=True)
    with CANDIDATES.open("w", encoding="utf-8") as f:
        f.write("# lemma\tclass\tflags\tcyr\tsource — candidates for manual review, by frequency\n")
        for r in sorted(common, key=support, reverse=True):
            f.write("\t".join(r) + "\n")
    reviewed = {}
    if REVIEWED.exists():
        for line in REVIEWED.read_text(encoding="utf-8").splitlines():
            if line and not line.startswith("#"):
                w, decision = line.split("\t")[:2]
                reviewed[w] = decision
    accepted = [r for r in common if reviewed.get(r[0]) == "+"]
    with OUT_COMMON.open("w", encoding="utf-8") as f:
        f.write("# Common words discovered in the corpora and confirmed by manual review (tools/lexicon/review/).\n")
        f.write("# lemma\tclass\tflags\tcyr\tsource\n")
        for r in accepted:
            f.write("\t".join(r[:4]) + "\t" + r[4] + "+reviewed\n")
    print(f"names {len(names)}, common candidates {len(common)}, reviewed accepted {len(accepted)}; rejected {dict(rejected)}", file=sys.stderr)


if __name__ == "__main__":
    main()

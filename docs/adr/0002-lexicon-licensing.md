# ADR 0002 — Licensing of linguistic data

- Status: accepted (2026-12-01)

## Context
Open Uzbek lexicons exist under very different terms (survey in `docs/DATA_SOURCES.md`): `uzmorph`
(MIT, 122 771 stems with POS), Apache-2.0 corpora (`uz-crawl`, `uz-books`), and copyleft resources
(`apertium-uzb` GPL-3.0, `uz-hunspell` GPL-3.0, Debian `uzbek-wordlist` GPL-2+, Wiktionary
CC BY-SA). The owner may later sell the product or choose any licence, so copyleft data must not
leak into the shipped lexicon.

## Decision
1. The shipped lexicon, morphology and rule data are built only from permissive sources (MIT,
   Apache-2.0, CC0, public-domain official texts) and original work in this repository. Every stem
   carries a provenance code.
2. GPL resources are used only at build time to measure coverage and to find gaps; no entry from
   them is copied. A gap found this way is admitted only through an independent permissive route
   (dictionary source or corpus agreement + frequency threshold), and its provenance says so.
3. Wiktionary definitions (CC BY-SA 4.0) ship as a separate file, `izoh-wiktionary.tsv`, with
   attribution; the program works fully without it (Izoh then shows the analyser's breakdown).
   This is flagged to the owner as a copyleft component.
4. Admission of corpus-derived stems needs agreement across at least two independent corpora (or
   both scripts) plus a frequency threshold; raw corpus tokens are never trusted as spellings.

## Consequences
Coverage may be lower than a GPL-based lexicon would give; the gap is measured and reported. The
`uzmorph` list has undocumented upstream provenance; this residual risk is recorded in
`DATA_SOURCES.md`.

## Addendum (2026-12-01, M4): provenance of uzmorph

Measured overlap: 92.2 % of uzmorph's stems occur verbatim in the GPL-3.0 uz-hunspell list and
95.3 % of uz-hunspell occurs in uzmorph. uzmorph documents no source for its list. Its MIT label may
therefore not hold. Status: the lexicon stays a separable data component (TSV sources + compiled
`.dfa` files, loaded at runtime); the decision whether to (a) keep it, (b) ask the uzmorph author for
provenance, or (c) rebuild from corpus evidence and manual review only, is the owner's. The builder
keeps per-entry provenance so (c) is a rebuild, not a rewrite.

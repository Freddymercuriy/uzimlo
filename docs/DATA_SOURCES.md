# Data sources and licences

Every dataset, word list and document that UzImlo uses, evaluated or rejected. Licences were
checked on 2026-12-01 against the publisher's own metadata (Hugging Face API, PyPI, GitHub API,
Debian `copyright` files). Libraries linked into the product are listed in
[`THIRD_PARTY_NOTICES.md`](../THIRD_PARTY_NOTICES.md).

Policy (see [ADR 0002](adr/0002-lexicon-licensing.md)):

- **Shipped lexicon and rule data** come only from permissive sources (MIT, Apache-2.0, CC0, public
  domain official texts) and from original work in this repository.
- **Copyleft sources (GPL)** are used only at build time to *measure* coverage; nothing from them is
  copied into the repository or the product.
- **CC BY-SA definitions** (Wiktionary) ship as a separate, attributed data file that the program
  works without (separable component, flagged).
- Raw corpora are never committed; scripts in `tools/` download or stream them, and only derived,
  reviewed data with provenance is committed.

## Official texts (public domain: Uzbekistan copyright law art. 8)

| Source | URL | Taken |
|---|---|---|
| Alphabet law 931-XII (1993/1995) and its 2027 wording (OʻRQ-1184) | <https://lex.uz/docs/112286>, <https://lex.uz/docs/8548754> | alphabets, letter correspondences, code points ([ORTHOGRAPHY.md](ORTHOGRAPHY.md)) |
| Spelling rules, resolution No. 339 (1995) | <https://lex.uz/docs/1625271> | spelling and morpheme-boundary rules, examples as test cases |
| Parallel Cyrillic/Latin legal texts: Constitution (6445145), Labour Code (6257288), Civil Code part I (111189), Family Code (104720), Land Code (152653), rules 1625271, resolution 61 (5281850) | <https://lex.uz/docs/N> and `/docs/-N` | golden transliteration set: aligned word pairs and paragraphs (`tests/golden/`, M3) |
| Parallel legal texts reserved for evaluation: Administrative Code (97664), Civil Code part II (180552), Customs Code (2876354), Budget Code (2304138) | same | clean evaluation text in both scripts (M4); never used to build data |

## Corpora

| Source | Licence | Version / size | Use | Status |
|---|---|---|---|---|
| `tahrirchi/uz-crawl` (Hugging Face) | Apache-2.0 | rev. 2024-06-03; `news` 1 250 018 docs (3.05 GB), `telegram_blogs` 368 017 docs (0.37 GB) | word frequencies, stem discovery, real misspellings (telegram) | planned M4 — streamed/sampled |
| `tahrirchi/uz-books` → `murodbek/uz-books` (Hugging Face) | Apache-2.0 | 39 712 books; `original` 19.2 GB, `lat` 13.6 GB | Cyrillic frequencies and Cyrillic forms of loanwords (ь, ц, э, ё) | planned M4 — a few shards only |
| Uzbek Wikipedia dump `uzwiki-20261101` | CC BY-SA 4.0 | 315 MB bz2 | coverage measurement only | optional |

## Lexicons and morphology

| Source | Licence | Version | Content | Status |
|---|---|---|---|---|
| `uzmorph` (U. Salaev), `uzmorph/data/root.csv` | **MIT** | 1.2.2 (PyPI), repo pushed 2026-03-26 | 122 771 Latin stems with POS (NOUN, VERB, ADJ …); noisy: some derived forms, mixed apostrophes, a few wrong POS; upstream provenance not documented | **candidate backbone** of the stem lexicon, after normalisation and corpus confirmation (M4) |
| `UzMorphAnalyser` (U. Salaev) | MIT | 0.0.22 | affix tables (`affixes.csv`), exception stems | reference for suffix inventory cross-check |
| `apertium-uzb` | GPL-3.0 | repo pushed 2026-10-18; `apertium-uzb.uzb.lexc` 2.8 MB | lexc lexicon + morphotactics | **evaluation only** (coverage comparison) |
| `uzbek-net/uz-hunspell` | GPL-3.0 | repo pushed 2025-11-29; `uz_UZ.dic` 1.7 MB, `uz_UZ_Cyrl.dic` 2.5 MB | Hunspell stems + affixes, Latin and Cyrillic | **evaluation only** |
| Debian `uzbek-wordlist` (binary `hunspell-uz`) | GPL-2+ | 0.6-7 | Cyrillic word list (M. Kuvatov, 2002–2006) | **evaluation only** |
| `uzbek-spell.github.io` / `uzbek-spell/spellchecker` | site CC0-1.0; data repo **no licence** | — | the CC0 repo is only a web page; the data repository has no licence (all rights reserved) and holds evaluation files only | **rejected** |

## Definitions ("Izoh")

| Source | Licence | Version | Use | Status |
|---|---|---|---|---|
| Uzbek Wiktionary dump `uzwiktionary-20261101` | CC BY-SA 4.0 (+ GFDL) | 26.8 MB bz2, 119 289 articles | short Uzbek definitions, shipped as a **separate attributed file** (`izoh-wiktionary.tsv`) | planned M6; flagged copyleft component |
| UzImlo's own analyser | — | — | root, part of speech, suffix breakdown when no definition exists | M6 |

## Reference product

| Source | Use |
|---|---|
| Public description at <https://yurida.uz/?page_id=11> | feature list only (clean-room; no binaries, databases or assets used). Its four sample misspellings (*меёрларга, конунсизлика, демакратик, фуқоролар*) are used as acceptance cases. |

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

## Hand-written data (original work, this repository)

`data/lexicon/closed.tsv` (pronoun forms, conjunctions, postpositions, particles, copula, numerals),
`data/morphology/uzbek.morph` (grammar), `data/orthography/*` (rule tables), `tools/lexicon/curated_flags.tsv`,
`tools/lexicon/review/reviewed-common.tsv` (manual decisions), `eval/real/*` (manually reviewed corrections).

## Corpora

| Source | Licence | Version / size | Use | Status |
|---|---|---|---|---|
| `tahrirchi/uz-crawl` (Hugging Face) | Apache-2.0 | rev. 2024-06-03; all 7 `news` shards + `telegram_blogs` (1.6 GB parquet, 333 M tokens) | word-form frequencies, flags, Cyrillic spellings, discovered names, frequency tables, real misspellings (telegram); 0.5 % of news documents held out for evaluation (`eval/clean/news.*`) | used (M4) |
| `tahrirchi/uz-books` → `murodbek/uz-books` (Hugging Face) | Apache-2.0 | `original` shards 00000, 00010, 00020, 00030 (0.9 GB, 160 M tokens); shard 00035 downloaded for evaluation only | Cyrillic and Latin frequencies, Cyrillic spellings | used (M4); OCR noise in many books — not used as clean evaluation text |
| Uzbek Wikipedia dump `uzwiki-20261101` | CC BY-SA 4.0 | 315 MB bz2 | coverage measurement only | optional |

## Lexicons and morphology

| Source | Licence | Version | Content | Status |
|---|---|---|---|---|
| `uzmorph` (U. Salaev), `uzmorph/data/root.csv` | **MIT** (declared) | commit 79d5202 (github.com/UlugbekSalaev/uzmorph), PyPI 1.2.2 | 122 771 Latin stems with POS; noisy (derived forms, mixed apostrophes, unreliable POS: "PRN" holds `-moq` infinitives) | **backbone of `data/lexicon/stems.tsv`** (normalised, re-classed, corpus flags). ⚠️ **Provenance risk:** 92.2 % of its stems occur verbatim in the GPL-3.0 uz-hunspell list and 95.3 % of uz-hunspell occurs in it (measured 2026-12-01); its README cites uz-hunspell as an evaluation set and does not document where the list came from. If it was derived from uz-hunspell, the MIT label does not hold and the lexicon may carry GPL obligations. Mitigations: the lexicon is a separate data component (TSV sources + compiled `.dfa` files); `build_lexicon.py` can rebuild without uzmorph; decision escalated to the owner (M4 report). |
| `UzMorphAnalyser` (U. Salaev) | MIT | 0.0.22 | affix tables (`affixes.csv`), exception stems | reference for suffix inventory cross-check |
| `apertium-uzb` | GPL-3.0 | repo pushed 2026-10-18; `apertium-uzb.uzb.lexc` 2.8 MB | lexc lexicon + morphotactics | not used |
| `uzbek-net/uz-hunspell` | GPL-3.0 | repo pushed 2025-11-29; `uz_UZ.dic` 1.7 MB, `uz_UZ_Cyrl.dic` 2.5 MB | Hunspell stems + affixes, Latin and Cyrillic | **evaluation only** (downloaded to the git-ignored cache; nothing copied): UzImlo accepts 99.5 % of its Latin and 97.8 % of its Cyrillic lower-case stems |
| Debian `uzbek-wordlist` (binary `hunspell-uz`) | GPL-2+ | 0.6-7 | Cyrillic word list (M. Kuvatov, 2002–2006) | **evaluation only**: UzImlo accepts 92.7 % of its lower-case words |
| `uzbek-spell.github.io` / `uzbek-spell/spellchecker` | site CC0-1.0; data repo **no licence** | — | the CC0 repo is only a web page; the data repository has no licence (all rights reserved) and holds evaluation files only | **rejected** |

## Definitions ("Izoh")

| Source | Licence | Version | Use | Status |
|---|---|---|---|---|
| Uzbek Wiktionary dump (`uzwiktionary-latest`, 2026-12-01) | CC BY-SA 4.0 (+ GFDL) declared | 26.8 MB bz2, 119 289 articles | — | **rejected (M6)**: the definitions of Uzbek headwords cite `{{OʻTIL}}` and reproduce the wording of *Oʻzbek tilining izohli lugʻati* (e.g. *kitob*: "… hajmi 48 sahifadan kam boʻlmagan bosma … asar"), a copyrighted dictionary; the clean-room rule excludes it whatever the wiki's licence says. The download was deleted. |
| English Wiktionary, Uzbek entries, via Wiktextract (kaikki.org) | **CC BY-SA 4.0** | extract of 2026-10-30, 4 599 entries | short **English** glosses of Uzbek lemmas: `data/izoh/glosses-en.tsv` (2 852 lemmas present in the UzImlo lexicon; built by `tools/izoh/build_glosses.py`) | **used (M6) as a separate, attributed data file** — copyleft component, flagged; the app works without it |
| UzImlo's own analyser + `data/morphology/tags.tsv` | original work | — | lemma, part of speech, suffix breakdown with Uzbek/English descriptions of each suffix | used (M6) |

## Reference product

| Source | Use |
|---|---|
| Public description at <https://yurida.uz/?page_id=11> | feature list only (clean-room; no binaries, databases or assets used). Its four sample misspellings (*меёрларга, конунсизлика, демакратик, фуқоролар*) are used as acceptance cases. |

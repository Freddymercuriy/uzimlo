# Changelog

All notable changes are listed here. Format: [Keep a Changelog](https://keepachangelog.com/),
versions: [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added (M4/M5 — lexicon, morphology, suggestions)
- Stem lexicon (125 k entries with provenance), hand-written closed-class words, discovered names.
- Morphotactics grammar compiled to one minimal automaton per script; Cyrillic й/ь boundary handling.
- Suggestions: weighted edit distance over the automaton, Uzbek confusion costs, keyboard
  neighbours, frequency ranking, missing-space splits; likely real-word typo detection.
- Evaluation: legal and news clean text, injected errors, 789 real misspellings; `eval-clean`,
  `eval-errors`, `bench`, `suggest`, `build-data` commands.

### Added (M3 — orthography engine)
- Data-driven transliteration engine (`data/orthography/*.tsv`): Cyrillic ↔ Latin 1995 ↔ Latin 2026 with
  context rules (е → ye/e, ц → ts/s, ъ, ь, сҳ → sʼh), case patterns, system and user exceptions
  (inflected, derived and hyphenated forms), Roman numerals and Latin abbreviations kept.
- Golden tests from official parallel texts (lex.uz): 12 545 word pairs, 300 paragraphs, round trip,
  131 hand-verified lat95 ↔ lat26 pairs.
- Paste sanitiser (HTML, clipboard fragments, entities, invisible characters) and clean-up commands
  (remove extra spaces, normalise apostrophes, fix homoglyphs) as minimal edits.
- CLI: `translit --to cyr|lat95|lat26`, `eval-translit`.

## [0.1.0] — 2026-12-01

Walking skeleton (milestone M2).

### Added
- Core: minimal acyclic automaton (build, minimise, save/load), tokeniser (hyphenated words,
  numbers with suffixes, URLs, e-mails, initials, Roman numerals, abbreviations, code-like strings),
  apostrophe normalisation, script detection for `cyr` / `lat95` / `lat26`, homoglyph detection,
  `lat95` ↔ `lat26` conversion, spell checker with personal dictionary and ignore list.
- CLI `uzimlo-cli`: `check`, `translit --to lat26|lat95`, `stats`.
- Desktop app: editor with red wavy underlines (overlay), debounced background checking, status
  bar with the active script, `--selftest`.
- Tiny test word list (190 words per script).
- CI on Linux (every push) and Windows (main and tags); release workflow with a portable zip.

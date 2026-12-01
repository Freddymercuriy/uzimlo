# Changelog

All notable changes are listed here. Format: [Keep a Changelog](https://keepachangelog.com/),
versions: [Semantic Versioning](https://semver.org/).

## [Unreleased]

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

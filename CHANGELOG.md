# Changelog

All notable changes are listed here. Format: [Keep a Changelog](https://keepachangelog.com/),
versions: [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.1.0] — 2026-12-02

Interface overhaul (M8, [docs/UI_DESIGN.md](docs/UI_DESIGN.md)). The checker, the lexicon and the
orthography data are unchanged.

### Added
- Light and dark themes: follow Windows by default, choice in Settings. All colours are design
  tokens with a light and a dark value; a test checks WCAG AA contrast for every pair.
- Command bar with icons and tooltips (file, undo/redo, check, next error, script switch, find,
  panels, settings); narrow windows get a compact layout.
- Script switch: the document's script is highlighted, one click converts the text or the selection.
- Status bar: error badge that opens the error list, script menu, word count, position, zoom control.
- Zoom 50–300 % (Ctrl+plus, Ctrl+minus, Ctrl+0, Ctrl+wheel), separate from the font size setting.
- Panels: collapsible, resizable, width and state remembered; Izoh shows the word as chips
  (stem + suffixes) with one row per suffix.
- Keyboard: F6 moves between editor and panels; error list with Up/Down, Space, Enter, Esc and the
  suggestions menu; Ctrl+. opens suggestions under the word with the first one selected.
- Placeholder in an empty document; text column centred and capped at a readable width.
- Find/replace panel translated into all four interface languages.
- Windows 11: Mica backdrop behind menu, command bar and status bar (solid colour elsewhere).
- Accessible names for every icon button, the editor, lists and dialog fields.

### Changed
- All dialogs (settings, personal dictionary, exceptions, about, print, messages) share one frame;
  list actions sit under the list, so buttons are never clipped; Delete removes the selected rows.
- Suggestions menu: icons, shortcuts, same menu from the error list.
- Application icon redrawn for each size (16–256 px); the window and taskbar use the multi-size
  .ico; the installer shows it in the wizard.
- Underline colours adapt to the theme.

### Fixed
- With a dark Windows theme forced on, v1.0.0 mixed black and white areas (hard-coded colours).
- `settings.json` without some keys (a file from an older version, or one edited by hand) lost the
  defaults of the missing settings, and a file without `recentFiles` stopped the program at
  start. Missing keys now keep their defaults and out-of-range values are replaced; the Windows
  smoke test starts the installed program with such a file.
- Status messages ("Saved…", "Converted…") were overwritten by the next check after 250 ms; they
  now stay for five seconds next to the error badge.

## [1.0.0] — 2026-12-02

### Added (M7 — packaging)
- Per-user Inno Setup installer (no administrator rights) with uninstaller; portable zip with
  `UserData` next to the program; SHA-256 checksums; ReadyToRun build with precompiled automata.
- Windows CI: silent install, self-test of the installed program, cold-start measurement, portable
  zip self-test, silent uninstall. User guide in Uzbek (`docs/QOLLANMA.md`), application icon.

### Added (M6 — desktop application)
- Editor with incremental background checking, underlines, context menu with suggestions, error list,
  Izoh panel (analyser + English glosses), transliteration and clean-up commands, sanitised paste.
- Files: .txt (UTF-8, UTF-16, Windows-1251), .docx and .rtf open; .txt and .docx save; printing
  (Windows).
- Personal dictionary manager, transliteration exceptions editor, settings, portable edition.
- Interface in Uzbek Latin (1995), new Latin (2026) and Cyrillic, English fallback.
- Lexicon-based Latin → Cyrillic spelling (ц, ь, э); `uzimlo-cli analyze`, `bench` typing figures.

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

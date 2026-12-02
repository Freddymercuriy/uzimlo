# UzImlo — specification

Requirement IDs: **F** features, **L** language behaviour, **Q** quality targets, **N** non-functional.
"Verified by" names the automated test class (or the manual check in `docs/manual-checks/`) that
proves the requirement. Status is updated at every milestone; the final state is in
[FINAL_REPORT.md](FINAL_REPORT.md).

## 1. Features

The reference product is a standalone Windows editor (public description only, see
[DATA_SOURCES.md](DATA_SOURCES.md)). F-01 … F-11 match its feature set; F-12 and later go beyond it.

| ID | Feature | Acceptance criteria | Verified by | Status |
|---|---|---|---|---|
| F-01 | Editor basics | New, Open, Save, Save As, Print, Cut/Copy/Paste, Undo/Redo, Find, Replace (all / next), font family and size; keyboard shortcuts; unsaved-changes prompt | `App.Tests/MainWindowTests` (open/save .txt/.docx, modified flag, replace all + undo); find/replace = AvaloniaEdit search panel; printing: Windows only, `TextPrinter`, manual check | done (M6) |
| F-02 | Red underlines | Misspelled words get a red wavy underline drawn as an overlay (document text unchanged), updated while typing and after paste; checking is incremental, debounced and off the UI thread | `App.Tests/MainWindowTests` (underlines, debounce, underlines follow edits), `Core.Tests/IncrementalCheckerTests` (identical to a full check) | done (M6) |
| F-03 | Context menu on a flagged word | Up to 7 suggestions; "replace", "replace all in text", "ignore (this session)", "add to personal dictionary" | `App.Tests/MainWindowTests.Context_menu_offers_suggestions_ignore_and_dictionary`, `Replace_all_is_one_undo_step` | done (M6) |
| F-04 | Error list | Panel listing only misspelled words with occurrence counts; click jumps to the next occurrence; can be closed and editing continues | `App.Tests/MainWindowTests.Error_list_groups_words_and_jumps_to_the_next_occurrence` | done (M6) |
| F-05 | Script-aware checking | Cyrillic and Latin text are checked against their own lexicon; status bar shows the active script(s) of the document (cyr / lat95 / lat26 / mixed) | `Core.Tests/ScriptDetectorTests`, `App.Tests/MainWindowTests` (status bar indicator) | done (M3/M6) |
| F-06 | One-click transliteration | Whole text (or selection) converted cyr → lat95, lat95 → cyr, lat95 ↔ lat26, cyr ↔ lat26; undoable as one step | `Core.Tests/TransliterationRuleTests`, `GoldenTransliterationTests`, `TextTransliterationTests`, `LexiconCyrillicSpellerTests`, `App.Tests/MainWindowTests.Transliteration_converts_the_text_in_one_undo_step` | done (M3/M6) |
| F-07 | Transliteration exceptions | User-editable list of word pairs (Cyrillic ↔ Latin) applied in both directions on top of the system list; import/export | `Core.Tests/TransliterationRuleTests` (system + user exceptions, inflected forms), `App.Tests/UserDataTests`; editor dialog: manual | done (M3/M6) |
| F-08 | Personal dictionary | Add/remove/edit words (terms, loanwords, names, abbreviations); words are accepted in all their script forms; import/export as UTF-8 text | `Core.Tests/UserDictionaryTests`, `IncrementalCheckerTests`, `App.Tests/MainWindowTests` (add to dictionary), `UserDataTests`; manager dialog: manual | done (M6) |
| F-09 | Izoh (word explanation) | For the selected word: root, part of speech, suffix breakdown from UzImlo's analyser, plus a definition of the root when the attributed definitions file has one | `Core.Tests/AnalyzerTests` (incl. every accepted word has an analysis), `App.Tests/MainWindowTests.Izoh_panel_explains_the_word` | done (M6) |
| F-10 | Remove extra spaces | Collapses runs of spaces/tabs between words, trims line ends, removes spaces before punctuation; never joins lines | `Core.Tests/CleanupTests`, `App.Tests/MainWindowTests.Cleanup_and_paste_sanitising` | done (M3/M6) |
| F-11 | Offline | No network access at runtime: no telemetry, no update check, no accounts | `App.Tests/NoNetworkTests` (no networking assembly referenced, no network API in the source) | done |
| F-12 | Paste sanitising | Pasted HTML/RTF/web text is reduced to clean text: HTML tags and entities, NBSP, zero-width characters, soft hyphens, BOMs, stray control characters | `Core.Tests/TextSanitizerTests`, `App.Tests/MainWindowTests.Cleanup_and_paste_sanitising` | done (M3/M6) |
| F-13 | No prerequisites | Self-contained build; installs and runs on clean Windows 10/11 x64 without admin rights, .NET or VC++ runtimes | CI Windows smoke test | planned M7 |
| F-14 | Reformed Latin (`lat26`) | Check, suggest and convert `lat26` exactly like the other scripts | `Core.Tests/Lat26TransliterationTests`, `SpellCheckerTests`, `LocalizationTests` (lat26 interface) | done (M3/M4) |
| F-15 | Apostrophe clean-up | "Normalise apostrophes" command; variants are not errors unless *strict typography* is on | `Core.Tests/WordNormalizerTests`, `CleanupTests` | done (M3) |
| F-16 | Homoglyphs | Mixed-script words are reported as a separate error type with a one-click fix | `Core.Tests/ScriptDetectorTests`, `CleanupTests`, `SpellCheckerTests` | done (M3) |
| F-17 | Mixed documents | Per-word script detection; option to skip words that are clearly Russian or English | `Core.Tests/ForeignWordDetectorTests`, `TypoVersusForeignTests`, `TextTransliterationTests` | done (M4) |
| F-18 | Interface language | UI in Uzbek `lat95`, `lat26`, `cyr`, generated from one string set by UzImlo's own transliterator; English fallback; no hard-coded strings | `App.Tests/LocalizationTests` (keys exist; every string passes UzImlo's checker in lat95, lat26, cyr; live switching) | done (M6) |
| F-19 | File formats | Open .txt (UTF-8, UTF-16, Windows-1251 detected), .docx, .rtf as text; save .txt (UTF-8) and .docx | `Core.Tests/DocumentTests` (LibreOffice-written .docx/.rtf, legacy RTF 1251, UTF-16 without BOM, our .docx opened by LibreOffice) | done (M6) |
| F-20 | User data | Settings, personal dictionary and exceptions in `%APPDATA%\UzImlo\` as plain UTF-8 files with import/export | `App.Tests/UserDataTests` (round trips, damaged file kept aside, portable edition) | done (M6) |
| F-21 | Installer | Per-user Inno Setup installer with uninstaller; portable zip; SHA-256 checksums | release workflow | planned M7 |
| F-22 | Self-test | `UzImlo.exe --selftest` loads all data, checks known words in every script and exits 0 | `App.Tests/MainWindowTests.Selftest_passes`, CI Windows job | done (M6); installer smoke test M7 |
| F-23 | Command line | `uzimlo-cli check | suggest | translit | stats` for batch work and benchmarks | `Cli.Tests` | done |
| F-24 | Themes (v1.1) | Light and dark themes from one token set; follows the OS, manual choice in Settings; WCAG AA contrast | `App.Tests/DesignSystemTests`, `UiOverhaulTests.Theme_*`, `Settings_dialog_*` | done (M8) |
| F-25 | Command bar and status bar (v1.1) | Icon commands with tooltips and shortcuts, script switch, error badge that opens the list, zoom 50–300 % separate from the font size, compact layout at the minimum window size | `UiOverhaulTests.Command_bar_*`, `Zoom_*`, `Narrow_window_*` | done (M8) |
| F-26 | Keyboard and accessibility (v1.1) | Every command reachable by keyboard: F6 between panes, error list keys, suggestions at the caret (Ctrl+.); accessible names on icon buttons, editor, lists and fields | `UiOverhaulTests.Status_bar_badge_*`, `Suggestions_menu_*`, `Command_bar_*` | done (M8) |
| F-27 | Panels (v1.1) | Error list and Izoh resizable, collapsible, state remembered | `UiOverhaulTests.Panels_*` | done (M8) |

## 2. Language behaviour

| ID | Requirement | Verified by |
|---|---|---|
| L-01 | `cyr`, `lat95`, `lat26` are all first-class: each can be checked, corrected and converted to/from the other two ([ORTHOGRAPHY.md](ORTHOGRAPHY.md)) | golden tests per script |
| L-02 | Script detection per document and per word; mixed documents are normal | `ScriptDetectorTests` |
| L-03 | Apostrophes: U+0027, U+0060, U+2018, U+2019, U+00B4, U+02BB, U+02BC accepted; meaning (oʻ/gʻ modifier vs tutuq) from context | `ApostropheTests` |
| L-04 | Homoglyphs: Latin a o e c p x y … inside Cyrillic words and the reverse | `HomoglyphTests` |
| L-05 | Tokens: hyphenated pairs (*asta-sekin*), numbers with suffixes (*5-sinf, 2026-yil*), abbreviations (*BMT, ToshDUning*), initials (*A.J. Jabborov*), Roman numerals (*XX asr*); URLs, e-mails and code-like strings skipped | `TokenizerTests` |
| L-06 | Pasted text normalisation (NBSP, zero-width, soft hyphen, HTML remnants) | `TextSanitizerTests` |
| L-07 | Transliteration: official letter rules incl. context rules (е → ye/e, ц → ts/s, ъ → ʼ, sʼh), lexical exceptions (system + user), lexicon-based choices for Latin → Cyrillic, case patterns (Шаҳар → Shahar, ШАҲАР → SHAHAR, Ш. → Sh.), punctuation, numbers and line structure preserved, URLs/e-mails/foreign fragments untouched | `Transliteration*Tests`, ≥ 2 000 golden pairs, paragraph and round-trip tests |
| L-08 | Morphology: stem lexicon (lemma, POS, flags, irregular per-script forms); suffix morphotactics as a state machine (nominal, verbal, derivation, particles attached and hyphenated); sound changes at boundaries (*tilak+i → tilagi, qishloq+i → qishlogʻi, huquq+i → huquqi, burun+i → burni, ogʻiz+i → ogʻzi, tok+ga → tokka, qishloq+ga → qishloqqa*); compiled into a minimal automaton; lookup cost depends on word length only; every rule has positive and negative examples | `MorphologyTests`, `OvergenerationTests` |
| L-09 | Suggestions: weighted edit distance ≤ 2 over the automaton (only valid words); cheap Uzbek confusions (x↔h, oʻ↔o, oʻ↔u, gʻ↔g, q↔k, i↔u, a↔o, tutuq ±, single/double consonants, adjacent keys on both layouts, transpositions, missing/extra space); ranking by cost and corpus frequency; best 5–7. Must work in every script: *habar → xabar, xafta → hafta, shaxar → shahar, maxalla → mahalla, xatto → hatto, tugri → toʻgʻri, mumkun → mumkin, aval → avval* | `SuggesterTests` |
| L-10 | Acceptance cases from the reference description: *меёрларга → меъёрларга, конунсизлика → қонунсизликка, демакратик → демократик, фуқоролар → фуқаролар* | `SuggesterTests` |

## 3. Quality targets (brief §9)

Measured on `eval/` (texts not used to build the lexicon). Latest figures: [PROGRESS.md](PROGRESS.md).

| ID | Metric | Target |
|---|---|---|
| Q-01 | False alarms on clean text (correct words flagged ÷ all words), per script | ≤ 2 % |
| Q-02 | Injected errors detected | ≥ 90 % |
| Q-03 | Correct fix in top 5 / at rank 1 | ≥ 85 % / ≥ 60 % |
| Q-04 | Transliteration, golden pairs | ≥ 99 % of words |
| Q-05 | Cyrillic → Latin → Cyrillic round trip, dictionary words | ≥ 98 % |
| Q-06 | `lat95` ↔ `lat26`, golden set | 100 % apart from documented rule differences |
| Q-07 | Batch checking speed | ≥ 50 000 words/s on an ordinary laptop |
| Q-08 | Typing | no perceptible lag in a 100-page document |
| Q-09 | Cold start / memory | ≤ 3 s / ≤ 400 MB with all scripts loaded |
| Q-10 | Tests | Core line coverage ≥ 80 %; all golden tests pass; CI green on Linux and Windows |

## 4. Non-functional

| ID | Requirement |
|---|---|
| N-01 | Windows 10/11 x64 release target; Core and App also build and run on Linux (tests, screenshots) |
| N-02 | Core has no UI or OS dependencies and is thread-safe |
| N-03 | Alphabets, rule tables, exceptions and morphotactics are data files, not code |
| N-04 | Licence seam: no licensing code in v1.0, but a single `ILicenseGate`-style extension point is left open in the App composition root |
| N-05 | Out of scope for v1.0: licence activation, MS Word add-in, grammar/punctuation, neural models, cloud services, macOS/Linux packages |

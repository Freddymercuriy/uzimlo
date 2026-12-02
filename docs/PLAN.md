# UzImlo — plan

Task list for the whole job. `[x]` done, `[ ]` open, `[~]` partly done / parked (see note).
The chronological log, decisions, messages and metrics are in [PROGRESS.md](PROGRESS.md).
A fresh agent resumes from the first unchecked task of the earliest unfinished milestone.

Milestones: M0 Preflight · M1 Research & spec · M2 Walking skeleton & repo · M3 Orthography engine ·
M4 Lexicon & morphology · M5 Suggestions & performance · M6 Full application · M7 Package & release.

## M0 Preflight
- [x] Inventory environment (OS, .NET, git, gh, Python, Hermes)
- [x] Install .NET SDK 10.0 (LTS) per user in `~/.dotnet` (`scripts/env.sh`)
- [x] Hermes checks: status, targets, test message
- [x] `gh auth status` (logged in, scopes repo+workflow)
- [x] `scripts/notify.sh`, `scripts/secret-scan.sh` (+ pre-push hook), `.gitignore`, `.gitattributes`
- [x] Ask Hermes once about forwarding `#uzimlo` messages to `INBOX.md`
- [x] Kickoff message

## M1 Research and specification
- [x] Read the reference product page (public description only) → feature list (SPEC F-01…F-11)
- [x] Fetch official orthography documents from lex.uz (rules No. 339 of 1995; alphabet law 931-XII; Law OʻRQ-1184; programme = draft, new rules = unpublished) → `docs/ORTHOGRAPHY.md`, `docs/sources/`
- [x] Survey open data & licences → `docs/DATA_SOURCES.md`
- [x] Name check: "UzImlo" is used by several small Uzbek spelling Telegram bots → alternatives proposed (Imlokor, Qalamdosh, Harfdon); working name kept until the owner answers
- [x] `docs/SPEC.md`, `docs/ARCHITECTURE.md`, ADRs 0001–0005
- [x] Refine this plan

## M2 Walking skeleton and repository
- [x] Solution (`UzImlo.slnx`): Core, Cli (`uzimlo-cli`), App (`UzImlo.exe`), 3 test projects; central package versions; SDK pinned (`global.json`)
- [x] Tiny lexicon (`data/lexicon/mini`, 190 words/script); Core checks a sentence; CLI `check`, `translit`, `stats`
- [x] Minimal Avalonia window: AvaloniaEdit editor, red wavy underline overlay, debounced background check, status bar; headless screenshot (`docs/screenshots/m2-main-window.png`)
- [x] Unit tests (152); CI (`ci.yml`: ubuntu every push, windows on main/tags with published-exe self-test); `release.yml`
- [x] GitHub repo (private), README/LICENSE/THIRD_PARTY_NOTICES/CHANGELOG
- [x] Tag `v0.1.0`, CI produces runnable Windows zip

## M3 Orthography engine
- [x] Alphabet & rule tables as data (`data/orthography/*`, embedded in Core) for cyr / lat95 / lat26; rule engine with context conditions
- [x] Normalisation (apostrophes, NBSP, ZW chars, soft hyphen, bidi controls, HTML remnants, CF_HTML fragments) — `TextSanitizer`
- [x] Tokeniser (hyphenated pairs, numbers+suffix, abbreviations, initials, Roman numerals, URLs/e-mails/code)
- [x] Script detection (document & word, ambiguous "sh" resolved by the document), homoglyph detection + fix
- [x] Transliteration cyr↔lat95↔lat26 with context rules, case patterns, exceptions (system + user, inflected/derived forms, hyphenated)
- [x] Clean-up commands as minimal edits: remove extra spaces, normalise apostrophes, fix homoglyphs
- [x] Golden tests: 12 545 word pairs from lex.uz parallel text, 300 paragraphs, round trip, 131 lat95↔lat26 pairs
- [x] (M4) Latin → Cyrillic lexicon hints for the 49 remaining golden types (`LexiconCyrillicSpeller`: 31/49 solved, rest missing from the lexicon)

## M4 Lexicon and morphology
- [x] Python env (`.venv`), `tools/` pipeline (`corpus_freq`, `build_lexicon`, `discover_stems`, `build_frequencies`)
- [x] Normalise `uzmorph` root.csv (apostrophes, ts → s, POS re-classing) → `data/lexicon/stems.tsv` with provenance
- [x] Corpus frequencies: uz-crawl (news + telegram, 0.5 % news held out) + 4 uz-books shards — 490 M tokens
- [x] Cyrillic stem forms (ь, ц, э, йо) learned from the Cyrillic corpus; variants kept when both are in wide use
- [x] Morphotactics DSL (`data/morphology/uzbek.morph`, 66 classes): nominal, verbal, derivation, particles; boundary alternations as markers/flags
- [x] Compiler: stem trie + continuation classes → determinise → minimise → serialise (`uzimlo-cli build-data`, 7–8 s for 125 k entries)
- [x] Positive/negative examples (fixtures/morph-cases.tsv, 320 cases); overgeneration control (no productive -lash on nouns/adjectives)
- [x] Evaluation sets: clean legal (lex.uz) + held-out news, cyr/lat95/lat26; injected errors; 421 + 368 real misspellings (lat26 derived)
- [x] `uzimlo-cli eval-clean` / `eval-errors` / `bench`
- [x] Discovery: 16 k proper nouns (auto), 51 common words (manually reviewed out of 400)
- [x] Coverage against GPL lists (evaluation only): uz-hunspell 99.5 % Latin / 97.8 % Cyrillic, Debian 92.7 %
- [~] Owner decision pending: uzmorph provenance (92 % overlap with GPL uz-hunspell) — see ADR 0002 addendum

## M5 Suggestions and performance
- [x] Weighted edit-distance search over the automaton (≤ 2), Uzbek confusion costs, keyboard adjacency (both layouts) — data in `data/orthography/confusions-*.tsv`
- [x] Ranking with corpus frequency (`data/frequency/`); top 7; missing-space splits
- [x] Required examples pass in every script (`SuggesterTests`, 28 cases)
- [x] Likely real-word typo check (rare valid word one confusion from a very frequent word)
- [x] Benchmarks (`uzimlo-cli bench`): 1.06 M words/s, 8.9 ms per suggestion, 243 MB peak
- [x] Lexicon-based Latin → Cyrillic (`LexiconCyrillicSpeller`): golden 99.98 % of tokens
- [x] News false-alarm estimate by manual review of 200 flags per script (lat95 1.5 %, cyr 2.1 %)
- [x] Cold start of the desktop app: 1.8–2.0 s Linux JIT build (M6); Windows release build measured in M7

## M6 Full application
- [x] Editor basics (new/open/save/print/clipboard/undo/redo/find-replace/font)
- [x] Underlines while typing & after paste (incremental, debounced, off UI thread)
- [x] Context menu (suggestions, replace, replace all, ignore, add to dictionary)
- [x] Error list panel (counts, click-to-jump, closable)
- [x] Script indicator; separate cyr / lat checking; transliterate command
- [x] Exceptions editor; personal dictionary manager (import/export)
- [x] Izoh panel (definitions + analyser breakdown)
- [x] Clean-up commands (extra spaces, normalise apostrophes), paste sanitising
- [x] Settings; UI language lat95 / lat26 / cyr (+ English fallback)
- [x] File formats: .txt (UTF-8/UTF-16/1251), .docx, .rtf open; .txt/.docx save; printing
- [x] UI tests + screenshots

## M7 Package and release
- [x] Self-contained win-x64 publish; portable zip
- [x] Inno Setup per-user installer + uninstaller
- [x] `release.yml`: publish, installer, SHA256SUMS, GitHub Release
- [x] Windows smoke test in CI (silent install, `UzImlo.exe --selftest`)
- [x] README (uz + en), user guide (uz, screenshots), CHANGELOG
- [x] `docs/FINAL_REPORT.md`; tag `v1.0.0`; final Telegram message

## M8 UI overhaul (v1.1.0)
Brief: `.agent/UI_BRIEF.md`; design: [UI_DESIGN.md](UI_DESIGN.md).
- [x] Audit: gallery test renders every screen (4 languages, light/dark); critique and plan in `UI_DESIGN.md`
- [x] Design system as resources: colour tokens (light/dark), type, spacing, radius, icons; theme follows the OS, switch in Settings; contrast test
- [x] Main window: command bar, script switch, editor surface (margins, placeholder, zoom), status bar
- [x] Panels: resizable, collapsible, remembered, keyboard navigation; Izoh chips
- [x] Suggestions menu: icons, opens at the caret from the keyboard; same menu from the error list
- [x] Dialogs: one frame for settings, dictionary, exceptions, about, messages, print
- [x] App icon redrawn per size (.ico 16–256) for window, taskbar, installer
- [x] Windows 11 Mica with solid fallback
- [x] Strings complete in lat95 / lat26 / cyr / en (checked by UzImlo); find panel translated
- [x] Accessibility: automation names, focus, F6, contrast test, 200 % render
- [x] Measurements before/after (start-up, memory, typing); Windows screenshots from CI (found and fixed: settings file with missing keys)
- [x] Docs, screenshots, CHANGELOG, release notes
- [ ] Release v1.1.0 (tag, release workflow, smoke test, checksums); final Telegram message

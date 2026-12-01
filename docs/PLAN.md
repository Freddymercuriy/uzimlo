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
- [ ] (M4) Latin → Cyrillic lexicon hints for the 49 remaining golden types (`ICyrillicSpeller`)

## M4 Lexicon and morphology
- [ ] Python env (`.venv`), `tools/` pipeline skeleton, `tools/README.md`
- [ ] Normalise `uzmorph` root.csv (apostrophes, POS map, junk filter) → `data/lexicon/stems.tsv` with provenance
- [ ] Corpus frequencies: stream `uz-crawl` (news + telegram) and a sample of `uz-books` (Latin + Cyrillic)
- [ ] Cyrillic stem forms (ь, ц, э, ё/йо, ъ) learned from the Cyrillic corpus; irregular forms into stems.tsv
- [ ] Morphotactics DSL (`data/morphology/*.morph`): nominal, verbal, derivation, particles; boundary alternations as flags
- [ ] Compiler: stem trie + continuation classes → determinise → minimise → serialise (`uzimlo-cli build-data`)
- [ ] Positive/negative examples for every rule; overgeneration tests
- [ ] Evaluation sets in `eval/`: clean text (lex.uz cyr + lat, ≥ 50k tokens each), injected copy, ≥ 300 real misspellings per script; lat26 derived
- [ ] `uzimlo eval` harness → metrics JSON + Markdown
- [ ] Corpus-confirmed stem discovery (agreement + frequency), proper names; iterate on false alarms (2 rounds)
- [ ] Measure coverage against GPL lists (evaluation only, nothing copied)

## M5 Suggestions and performance
- [ ] Weighted edit-distance search over the automaton (≤ 2), Uzbek confusion costs, keyboard adjacency
- [ ] Ranking with corpus frequency; top 5–7
- [ ] Required examples pass in every script (habar→xabar …)
- [ ] Benchmarks (words/s, cold start, memory)

## M6 Full application
- [ ] Editor basics (new/open/save/print/clipboard/undo/redo/find-replace/font)
- [ ] Underlines while typing & after paste (incremental, debounced, off UI thread)
- [ ] Context menu (suggestions, replace, replace all, ignore, add to dictionary)
- [ ] Error list panel (counts, click-to-jump, closable)
- [ ] Script indicator; separate cyr / lat checking; transliterate command
- [ ] Exceptions editor; personal dictionary manager (import/export)
- [ ] Izoh panel (definitions + analyser breakdown)
- [ ] Clean-up commands (extra spaces, normalise apostrophes), paste sanitising
- [ ] Settings; UI language lat95 / lat26 / cyr (+ English fallback)
- [ ] File formats: .txt (UTF-8/UTF-16/1251), .docx, .rtf open; .txt/.docx save; printing
- [ ] UI tests + screenshots

## M7 Package and release
- [ ] Self-contained win-x64 publish; portable zip
- [ ] Inno Setup per-user installer + uninstaller
- [ ] `release.yml`: publish, installer, SHA256SUMS, GitHub Release
- [ ] Windows smoke test in CI (silent install, `UzImlo.exe --selftest`)
- [ ] README (uz + en), user guide (uz, screenshots), CHANGELOG
- [ ] `docs/FINAL_REPORT.md`; tag `v1.0.0`; final Telegram message

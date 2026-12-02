# UzImlo — architecture

Decisions with alternatives considered are in [adr/](adr/). Requirement IDs refer to [SPEC.md](SPEC.md).

## 1. Repository layout

```
src/UzImlo.Core       normalisation, tokeniser, script detection, transliteration, lexicon
                      compiler + automaton, morphology analyser, checker, suggester, user data.
                      net10.0, no UI/OS dependencies, thread-safe, no network code.
src/UzImlo.Cli        `uzimlo-cli check | suggest | translit | stats | build-data | eval`
src/UzImlo.App        Avalonia 12 desktop application (Windows release target, runs on Linux)
tests/                xUnit v3 test projects (Core, Cli, App headless)
eval/                 evaluation sets + harness output (metrics JSON/Markdown)
tools/                build-time data pipeline (Python 3.12, never shipped)
data/orthography/     alphabets, transliteration rules, apostrophe/homoglyph tables (TSV)
data/lexicon/         stems (TSV with provenance), exceptions, frequencies (derived, reviewed)
data/morphology/      suffix morphotactics and boundary rules (text DSL)
installer/            Inno Setup script, icons
docs/                 specification, architecture, ADRs, progress, sources
```

## 2. Runtime data flow

```
text ─► TextSanitizer ─► Tokenizer ─► per token: ScriptDetector ─► Normalizer ─► Checker
        (paste/HTML,      (words,        (cyr / lat95 / lat26 /      (apostrophes,   │
         NBSP, ZW, SHY)    hyphen pairs,  foreign / mixed)            NFC, case)      ▼
                           numbers,                                         Automaton[script].Accepts()
                           URLs, e-mail)                                    ∪ UserDictionary
                                                                            ∪ Ignore list
                                                                              │ no
                                                                              ▼
                                                          Issue {range, kind: Spelling | Homoglyph |
                                                                 Apostrophe(strict) | OldLetters(lat26)}
                                                                              │ on demand
                                                                              ▼
                                                     Suggester (weighted edit distance ≤ 2 over the
                                                     automaton, confusion costs, frequency ranking)
```

- **Checker** works on line ranges: the editor reports changed ranges; the checker re-tokenises the
  affected lines (extended to whole tokens), and publishes a new immutable issue list. Lookups are
  pure functions of the token, so the checker is safe to call from any thread.
- **Transliterator** is a rule engine driven by `data/orthography/*.tsv` with three layers:
  user exceptions → system exceptions/lexicon forms → context rules. Tokens that are URLs, e-mails,
  numbers or detected as foreign are copied unchanged. Case patterns are re-applied after conversion.

## 3. Lexicon, morphology and the automaton (L-08)

Source data (text, reviewed, versioned):

- `data/lexicon/stems.tsv` — `lemma  pos  flags  cyr_form  provenance`; the Latin `lat95` form is
  canonical, the Cyrillic form is stored only when the rules cannot derive it (ь, ц, э, ё/йо, ъ),
  `lat26` is always derived.
- `data/morphology/*.morph` — continuation classes (state machine) with suffix allomorphs, written
  in `lat95` with phonological conditions on the stem end (vowel / consonant / k / q / doubled
  consonant), plus negative examples per rule.
- `data/morphology/alternations.tsv` — stem alternations as lexical flags: k→g, q→gʻ before
  vowel-initial possessives (*tilak → tilagi*, not *huquq → huquqi*), vowel drop (*burun → burni*),
  y-merging in Cyrillic (*қўй + а → қўя*), pronoun stems (*u → un-*), etc.

Compilation (`uzimlo-cli build-data`, code in `UzImlo.Core.Compilation`):

1. Expand each stem into its surface stem variants per script, each tagged with the continuation
   class it may be followed by.
2. Build a stem trie per script; connect every stem end, via ε, to the entry state of its
   continuation class for that phonological context; suffix strings are transliterated per script
   at compile time (the only context effect across a boundary is the Cyrillic y-merge).
3. Determinise (subset construction) and minimise (Hopcroft / incremental register) → one minimal
   DFA per script. Lookup walks one transition per character: cost depends on word length only.
4. Serialise to `uzimlo-<script>.dfa` (compact CSR arrays, little-endian, versioned header).

The analyser for Izoh (F-09) keeps the non-determinised form (stem trie with lemma ids + tagged
suffix automata) and returns `lemma + POS + suffix chain` by backtracking over a single word.
Compiled files are produced by the build (CI and release) from committed sources; development and
tests compile on first use into a cache keyed by the hash of the inputs.

## 4. Suggestions (L-09)

Depth-first search of the script's DFA, carrying one row of a weighted Damerau–Levenshtein matrix
per depth; branches whose minimum row cost exceeds the budget (2.0) are pruned, so only valid words
are produced. Edit costs come from `data/orthography/confusions-<script>.tsv` (x↔h, oʻ↔o, q↔k,
tutuq ±, doubled consonants, keyboard neighbours of the Uzbek Latin and Cyrillic layouts …).
Candidates are ranked by `cost − λ·log(freq)` with frequencies from `data/lexicon/freq-*.tsv`
(top surface forms, backed off to lemma frequency). Missing/extra spaces are tried by splitting
the token or joining it with its neighbour.

## 5. Desktop application

- Avalonia 12 + AvaloniaEdit 12; MVVM with CommunityToolkit.Mvvm; Fluent theme.
- Design system (v1.1, [UI_DESIGN.md](UI_DESIGN.md)) in `src/UzImlo.App/Styles/`: `Theme.axaml`
  (colour tokens as theme dictionaries, light and dark), `Icons.axaml` (vector geometry, generated
  by `tools/icon/make_icons_axaml.py`), `Controls.axaml` (component styles). Views use tokens only;
  `Controls/Icon.cs` draws icons on their 20 px grid. `App.ApplyTheme` maps the `theme` setting
  (system / light / dark) to the Avalonia theme variant; the spelling renderer and the editor
  selection take their colours from the tokens on every theme change.
- Dialogs are built in code on one frame (`Dialogs.Frame`: heading, body, footer with buttons).
- Windows 11: the main window asks for the Mica backdrop and keeps the solid chrome colour
  whenever the system does not grant it (`MainWindow.UpdateBackdrop`).
- Red wavy underlines are drawn by an `IBackgroundRenderer` from the current issue list (overlay;
  the document is never modified). Edits are debounced (≈250 ms) and checked on a background task
  with cancellation; results are marshalled to the UI thread.
- Panels: error list (dockable, closable), Izoh, dictionary manager, exceptions editor, settings.
- Commands are view-model commands so that headless UI tests can drive them (`Avalonia.Headless`).
- Strings: one resource set in `lat95`; `lat26` and `cyr` are generated with UzImlo's transliterator
  at build time; English fallback.
- User data in `%APPDATA%\UzImlo\` (`~/.config/UzImlo/` on Linux): `settings.json`,
  `dictionary.txt`, `exceptions.tsv` — UTF-8, human-editable, import/export.
- `--selftest`: loads all data, checks known words in each script, transliterates, exits 0/1.
- No network code anywhere (F-11); composition root has a single seam for a future licence gate (N-04).

## 6. Packaging (F-13, F-21)

`dotnet publish -r win-x64 --self-contained` (ReadyToRun, single folder) → portable zip;
Inno Setup 6 per-user installer (`PrivilegesRequired=lowest`, install under
`{localappdata}\Programs\UzImlo`) with uninstaller. Built in CI on `windows-latest`; locally via a
Wine container. Unsigned binaries trigger SmartScreen; documented in the README.

## 7. As built (M6) — differences from the plan above

- Alternations are lexicon flags (`kq`, `drop`, `-TAG`) and grammar markers (`!`, `^`, `~kq`) in
  `data/morphology/uzbek.morph`; there is no `alternations.tsv`. Compiler and analyser live in
  `UzImlo.Core.Morphology` and share `StemVariants`; grammar edges can be limited to one script
  (`TAG@cyr`).
- Izoh: `MorphAnalyzer` backtracks over the same grammar the compiler uses (every accepted word has
  an analysis — tested); `WordExplainer` shows the result in the word's script with descriptions from
  `data/morphology/tags.tsv`; English glosses come from a separate CC BY-SA file
  (`data/izoh/glosses-en.tsv`). The analyser is built in the background on first use.
- Incremental checking: `IncrementalChecker` re-checks only paragraphs whose text changed (results
  identical to a full check — tested); the editor's `SpellingRenderer` moves underlines with each
  edit until the next check arrives.
- Latin → Cyrillic uses the Cyrillic automaton (`LexiconCyrillicSpeller`) on top of the rules.
- Documents: `UzImlo.Core.Documents` (.txt encodings, .docx reader/writer on System.IO.Compression,
  RTF reader); no Open XML SDK dependency.
- Interface strings: `src/UzImlo.App/Resources/strings.tsv` (lat95 + English); `Localizer` generates
  lat26 and Cyrillic at start-up with the transliterator (not at build time) and switches live.
- User files: `UserDataStore` (`settings.json`, `dictionary.txt`, `exceptions.tsv`); portable edition
  when `portable.txt` sits next to the executable.
- Printing: Windows only, `System.Drawing.Common` (GDI+), own dialog (printer, copies).

# UzImlo — progress log

How to resume: read [PLAN.md](PLAN.md) (task checkboxes), the latest entries below, and
[adr/](adr/) for decisions. Then continue with the first open task.
Environment setup on a fresh shell: `. scripts/env.sh` (puts the per-user .NET SDK on PATH).

## Current status

- **Milestone:** M6 Full application — next (M0–M5 done; owner decision pending on uzmorph provenance)
- **Repository:** https://github.com/Freddymercuriy/uzimlo (private) · release v0.1.0 (pre-release)
- **Blockers:** none

## Metrics (latest measured)

| Metric | Target | Measured | When |
|---|---|---|---|
| False alarms, clean legal text (lex.uz) cyr / lat95 / lat26 | ≤ 2 % | 0.15 % / 0.16 % / 0.16 % (raw flags; include source typos) | M4 |
| Raw flags, held-out news cyr / lat95 / lat26 | ≤ 2 % | 4.15 % / 2.43 % / 2.42 % (include non-standard spellings such as sentyabr/byudjet, names, Arabic religious phrases) | M4 |
| Injected errors detected cyr / lat95 / lat26 | ≥ 90 % | 90.9 % / 89.9 % / 89.0 % (misses are real-word errors) | M5 |
| Correct fix top-5 / top-1 (injected) | ≥ 85 % / ≥ 60 % | cyr 99.4 / 93.8, lat95 99.5 / 96.2, lat26 98.8 / 94.6 % | M5 |
| Real misspellings (421 cyr, 368 lat): top-5 / top-1 | ≥ 85 % / ≥ 60 % | cyr 100 / 96.7 %, lat95 100 / 96.2 %, lat26 100 / 96.2 % (detection 100 % by construction) | M5 |
| Transliteration golden pairs cyr → lat95 / lat95 → cyr | ≥ 99 % | 100.000 % / 99.94 % of 208 442 tokens | M3 |
| Round trip cyr → lat → cyr | ≥ 98 % | 99.61 % of word types | M3 |
| lat95 ↔ lat26 golden | 100 % | 131/131 | M3 |
| Batch checking speed | ≥ 50 000 words/s | 1 057 000 words/s (255 k words, CLI, this machine) | M5 |
| Memory (all scripts + frequencies) | ≤ 400 MB | 243 MB peak (CLI) | M5 |
| Tests | all pass | 365 pass (Core 350, CLI 11, App 4) | M5 |
| Core line coverage | ≥ 80 % | 91.6 % | M3 |

## Log

Newest at the bottom. Notifications sent by `scripts/notify.sh` are appended automatically.

### 2026-12-01 15:15 UTC — M0 started

Environment inventory:

| Item | Found |
|---|---|
| OS | Ubuntu 24.04.4 LTS, Linux 6.17, x86_64, 24 cores, 30 GiB RAM, 1.2 TB free |
| .NET | missing → installed SDK **10.0.404** (runtime 10.0.15, current LTS) to `~/.dotnet` via official `dotnet-install.sh` (no sudo). .NET 11 is STS, so 10 is the right LTS. |
| git | 2.43.0, global identity set (not changed) |
| gh | 2.63.2, logged in, scopes `repo`, `workflow`, `read:org` |
| Python | 3.12.3 (venv available; pipeline deps go in `.venv/`, ignored by git) |
| Hermes | Agent v0.23.5 (2026.9.24), gateway running, platform Telegram, home channel configured |
| Docker | usable (will host Wine + Inno Setup for local installer builds) |
| sudo | needs a password → no system packages installed; no Xvfb/Wine on the host |
| Display | X11 `:1` (owner's desktop) — not used; UI screenshots via Avalonia headless (Skia) |

Hermes channel: `hermes send --list telegram` shows the home channel; test message
"🚀 [UzImlo] Aloqa tekshiruvi: agent ishga tushdi." delivered (exit 0).

### 2026-12-01 15:45 UTC — Hermes INBOX question (section 4.6)

- Asked Hermes once (`hermes -z`, question in `.agent/inbox-question.md`) whether it can append the
  owner's `#uzimlo` Telegram messages to `INBOX.md`. The one-shot ran for 600 s exploring its own
  source with terminal commands and was stopped by the timeout **without an answer**; it changed
  nothing (no file in `~/.hermes` or in the project mentions the tag except its own log).
- A trivial one-shot (`hermes -z "Reply OK"`) answers in ~6 s, so the CLI itself works.
- A narrower retry that would have had Hermes save a standing instruction in its built-in memory
  was **not run**: the local permission policy treats it as changing Hermes configuration, which the
  brief also forbids. Decision: leave forwarding unconfigured; tell the owner in the kickoff message
  that answers can be written to `INBOX.md` directly, or that they can ask Hermes themselves.
- `INBOX.md` created (git-ignored). It is read at every milestone boundary.

#### 2026-12-01T15:30:07Z · notification · delivered via hermes

> 🚀 [UzImlo] M0/7 tugadi: ish muhiti tayyor (.NET 10 LTS, GitHub, Hermes aloqasi).
> Reja:
> M1 — tadqiqot: lex.uz dagi imlo qoidalari, yangi alifbo qonuni (OʻRQ-1184), ochiq lugʻatlar va litsenziyalar
> M2 — skelet, GitHub (private) va CI, v0.1.0
> M3 — imlo dvigateli: kirill ↔ lotin ↔ yangi lotin
> M4 — lugʻat va morfologiya (avtomat)
> M5 — tuzatish takliflari va tezlik
> M6 — toʻliq ilova (oyna, xatolar roʻyxati, izoh)
> M7 — oʻrnatish fayli va v1.0.0 relizi
> Sizdan hozircha hech narsa kerak emas. Javob yozmoqchi boʻlsangiz: ~/projects/uzimlo/INBOX.md. #uzimlo xabarlarini Hermes orqali avtomatik yozish sozlanmagan (Hermes javob bermadi); xohlasangiz, buni Hermesdan oʻzingiz soʻrang.

### 2026-12-01 16:00 UTC — M1 research and specification done

- Reference product: public page read; F-01…F-11 in `docs/SPEC.md`; its four sample misspellings
  become acceptance cases (L-10).
- Official sources (details and copies: `docs/ORTHOGRAPHY.md`, `docs/sources/`):
  - Law OʻRQ-1184 (21.10.2026) confirmed on lex.uz (doc 8548754): Ö Ğ Ş Ç, 28 letters + ʼ (U+02BC),
    **Ng no longer a letter**, in force **22.04.2027**; status "not yet in force".
  - Implementation programme (required within 2 months by art. 3): Cabinet **draft** published
    21.11.2026, discussion until 06.12.2026 (old blank forms until 01.01.2028, packaging transition
    to 22.04.2029, textbooks 2027–2031).
  - New spelling rules for the reformed alphabet: **not published** (discussion planned Dec 2026,
    Cabinet Jan 2027) → ADR 0003 provisional `lat26` rules (`sʼh → sh`).
  - Cyrillic 1956 rules: no official online text found; morphological principles from the 1995 rules.
  - No contradiction with the brief.
- Data survey (`docs/DATA_SOURCES.md`): permissive backbone = `uzmorph` root.csv (MIT, 122 771
  stems with POS) + Apache-2.0 corpora; GPL lists (apertium-uzb, uz-hunspell, Debian) for evaluation
  only; `uzbek-spell` data has no licence → rejected; Wiktionary (CC BY-SA) as separate Izoh file
  (flagged copyleft component) — ADR 0002.
- Name check: "UzImlo" already used by ≥ 6 small Uzbek spelling Telegram bots on GitHub (e.g.
  `UzImlo_Az_bot`, `UzImloBot`). Free alternatives (no GitHub repos, no .uz/.com DNS):
  **Imlokor**, **Qalamdosh**, **Harfdon** (also Imlodosh, Bitikchi). Keeping the working name until
  the owner answers.
- Stack versions verified (ADR 0001): .NET 10.0.404, Avalonia 12.2.1, AvaloniaEdit 12.0.0.
- INBOX.md: empty.

#### 2026-12-01T15:44:41Z · notification · delivered via hermes

> ✅ [UzImlo] M1/7 tugadi: tadqiqot va spetsifikatsiya.
> • Yangi alifbo qonuni (OʻRQ-1184) lex.uz da tekshirildi: Ö Ğ Ş Ç, 28 harf + ʼ, kuchga kirishi 22.04.2027; Ng endi alohida harf emas. Yangi imlo qoidalari hali eʼlon qilinmagan, shuning uchun yangi lotin uchun vaqtinchalik qoida (sʼh → sh) maʼlumot faylida turadi.
> • Lugʻat asosi: uzmorph (MIT, 122 771 oʻzak) + Apache-2.0 korpuslar. GPL manbalar faqat oʻlchash uchun. Diqqat: Wiktionary izohlari (CC BY-SA) alohida faylda boʻladi.
> Keyingi bosqich: M2 — skelet, GitHub repozitoriy va CI.

#### 2026-12-01T15:44:47Z · notification · delivered via hermes

> ❓ [UzImlo] Savol: "UzImlo" nomi bir nechta Telegram imlo botlarida allaqachon ishlatilgan. Boʻsh muqobillar: Imlokor, Qalamdosh, Harfdon. Qaysi birini tanlaysiz? Javob boʻlmasa, UzImlo bilan davom etaman.

### 2026-12-01 16:35 UTC — M2 walking skeleton done

- Solution `UzImlo.slnx`: Core, Cli (`uzimlo-cli`), App (`UzImlo.exe`), 3 test projects; .NET 10,
  Avalonia 12.2.1, AvaloniaEdit 12.0.0 — built without API changes.
- Core: minimal acyclic DFA (trie + bottom-up register minimisation, CSR arrays, binary
  save/load), tokeniser, apostrophe normalisation, script/homoglyph detection, lat95↔lat26,
  checker with personal dictionary/ignore list. CLI: `check`, `translit`, `stats`.
- App: AvaloniaEdit editor, red wavy underline overlay (IBackgroundRenderer), 250 ms debounce,
  background check, status bar with script indicator, `--selftest`. Headless screenshot:
  `docs/screenshots/m2-main-window.png` (checked visually: underlines under the four errors,
  purple underline under the homoglyph word).
- Issues found and fixed: raw U+2028 written into a C# char literal (added `scripts/check-sources.sh`
  to CI); `UzImlo.exe` vs `uzimlo.exe` collide on case-insensitive Windows file systems → CLI renamed
  `uzimlo-cli`; GitHub's pwsh wrapper propagated an intended exit code 1 → explicit `exit 0`.
- GitHub: private repo created, CI green on Linux and Windows (Windows job publishes the
  self-contained exe and runs `--selftest`), tag `v0.1.0` → release workflow → pre-release with
  `UzImlo-0.1.0-portable-win-x64.zip` (47 MB) + `SHA256SUMS.txt` (verified after download).

#### 2026-12-01T16:18:55Z · notification · delivered via hermes

> ✅ [UzImlo] M2/7 tugadi: ishlaydigan skelet tayyor.
> • Oyna: matn muharriri, xato soʻzlar qizil toʻlqinli chiziq bilan belgilanadi, holat satrida alifbo koʻrinadi. Hozircha lugʻat juda kichik (sinov uchun).
> • GitHub: https://github.com/Freddymercuriy/uzimlo (private). CI Linux va Windowsda yashil; Windowsda tayyor exe oʻz-oʻzini tekshirishdan oʻtdi.
> • v0.1.0 sinov relizi: portable zip (47 MB), 152 ta test oʻtdi.
> Keyingi bosqich: M3 — imlo dvigateli va transliteratsiya (kirill ↔ lotin ↔ yangi lotin).

#### 2026-12-01T16:19:19Z · notification · delivered via hermes

> ✅ [UzImlo] Javob: ha, dastur Windows 10/11 (64-bit) uchun qilinmoqda. Hozir sinov uchun zip (ichida UzImlo.exe), 1.0 versiyada oddiy oʻrnatish fayli (UzImlo-Setup.exe) boʻladi. Administrator huquqi ham, internet ham kerak emas. Menga yozmoqchi boʻlsangiz, xabarni #uzimlo bilan boshlang.

### 2026-12-01 18:05 UTC — M3 orthography engine done

- INBOX (15:55Z): owner asked for a Windows program — confirmed on Telegram that Windows 10/11 x64 is
  the target (installer in v1.0). Hermes reports a `uzimlo-inbox` plugin forwards `#uzimlo` messages.
- All alphabet/rule tables are data in `data/orthography/` (embedded in Core): rule engine with
  `start/end/after/before/followed` conditions, longest match, case re-application (Ш → Sh, ШАҲАР → SHAHAR).
- Transliterator: cyr↔lat95↔lat26, user + system exceptions with inflected/derived forms
  (сентябрда ↔ sentabrda, rayonlashtirish), Roman numerals / ID / PDF kept, foreign words skipped,
  homoglyphs repaired, ambiguous "sh" (ш in lat95, s+h in lat26) resolved by the document's orthography.
- Golden data from lex.uz parallel documents (official texts, `tools/golden/`): 12 545 word pairs,
  300 paragraphs; 4 further codes reserved for M4 evaluation. Rule fixes driven by the data:
  ъ after a vowel keeps the tutuq (меъёр → meʼyor), `ts → ц` only before iy/io/ia/e or at the end
  (not layoqat+siz, ayt+sin), `ks → кц` before iya/ion, ʼ ↔ Ъ in capitals.
- Found real homoglyph errors in official lex.uz Cyrillic text (Latin p in шаpт) — excluded from
  the golden set and documented (ORTHOGRAPHY §3.4).
- TextSanitizer (HTML/CF_HTML, entities, NBSP, zero-width, soft hyphen, bidi, controls) and
  clean-up commands as minimal edits (extra spaces, apostrophes, homoglyphs).
- Tooling: `scripts/fix-escapes.py` + stricter `check-sources.sh` (the file-writing path turned some
  `\uXXXX` escapes into raw invisible characters; now caught in CI). Coverage script fixed:
  M2's 77 % was under-reported (same file under two path roots, generated regex code counted).

#### 2026-12-01T16:39:07Z · notification · delivered via hermes

> ✅ [UzImlo] M3/7 tugadi: transliteratsiya (kirill ↔ lotin ↔ yangi lotin) ishlayapti.
> • Sinov uchun lex.uz dagi rasmiy matnlar ishlatildi (Konstitutsiya, Mehnat kodeksi va boshqalar, ikki alifboda): 12 545 ta soʻz juftligi.
> • Kirill → lotin: 100 % toʻgʻri (208 442 ta soʻzdan). Lotin → kirill: 99,94 % (qolgani ь/ц kabi hollar, lugʻat bilan tuzatiladi). Yangi lotin: 131/131.
> • Internetdan koʻchirilgan matn avtomatik tozalanadi, ortiqcha boʻshliq va apostroflar tuzatiladi.
> Keyingi bosqich: M4 — lugʻat va morfologiya (eng katta qism).

### 2026-12-01 19:10 UTC — M4 lexicon and morphology done, M5 mostly done

- Lexicon: 125 k entries — `stems.tsv` (108 k from uzmorph MIT, normalised, re-classed, corpus flags
  k→g/q→gʻ, curated vowel drop, 613 proper nouns by case ratio, 1 922 irregular Cyrillic spellings,
  104 Cyrillic double spellings), `closed.tsv` (hand-written function words), `discovered-names.tsv`
  (16 k names admitted by corpus agreement), `discovered-common.tsv` (51 words manually reviewed).
- Grammar `data/morphology/uzbek.morph` (66 classes) compiled to minimal DFAs: ~130 k states,
  ~547 k transitions, ~1.4 MB per script; 7–8 s for all three scripts. Generative count is in the
  hundreds of billions of forms (dominated by verb paradigms with nominalised participles).
- Data-driven fixes from evaluation: -ki particle, -iy + -si (rule 35.3), participle + -lik,
  -gunga/-guniga, -dirlar, -ardi/-gandi/-masdi, -inglar, -arlar; abbreviations, suffixes after
  quotes/numbers; closed-class bug (verb "bor" lost); c/w typo vs foreign word; productive -lash on
  nouns removed (overgeneration). Discovery pitfalls found and fixed (Russian, English, suffixes,
  non-standard spellings, case of proper nouns in the misspelling check).
- Evaluation sets (eval/): legal (lex.uz codes held out since M3), news (0.5 % of uz-crawl held out),
  injected errors (seeded), 789 real misspellings mined from Telegram/news and corrected by hand.
  The OCR book sample was dropped as "clean" text (OCR noise, Russian fragments).
- Suggester (M5): weighted Damerau–Levenshtein DFS over the DFA; costs as data; frequency ranking.
- ⚠️ Licensing: uzmorph overlaps 92 % with GPL uz-hunspell; escalated to the owner (default: keep the
  lexicon as a separable data component, flagged; rebuild without uzmorph if the owner prefers).

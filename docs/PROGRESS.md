# UzImlo — progress log

How to resume: read [PLAN.md](PLAN.md) (task checkboxes), the latest entries below, and
[adr/](adr/) for decisions. Then continue with the first open task.
Environment setup on a fresh shell: `. scripts/env.sh` (puts the per-user .NET SDK on PATH).

## Current status

- **Milestone:** M2 Walking skeleton — next (M0, M1 done)
- **Repository:** not yet created (planned at M2)
- **Blockers:** none

## Metrics (latest measured)

| Metric | Target | Measured | When |
|---|---|---|---|
| — | — | — | — |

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

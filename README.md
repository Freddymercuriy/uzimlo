# UzImlo

**Oʻzbek tilidagi matnlar uchun imlo tekshiruvi** — kirill, lotin (1995) va yangi lotin (2026)
alifbolarida. Windows uchun mustaqil dastur: internet kerak emas, qoʻshimcha komponent oʻrnatish
shart emas.

> **Holat:** ishlab chiqilmoqda (bosqich M2 — ishlaydigan skelet). Hozirgi versiyada lugʻat juda
> kichik (sinov uchun). Rejalar va natijalar: [docs/PLAN.md](docs/PLAN.md), [docs/PROGRESS.md](docs/PROGRESS.md).

## Imkoniyatlar (reja)

- Notoʻgʻri soʻzlar yozish paytida va matn qoʻyilganda qizil toʻlqinli chiziq bilan belgilanadi.
- Sichqonchaning oʻng tugmasi: tuzatish takliflari, matndagi barchasini almashtirish, eʼtiborsiz
  qoldirish, shaxsiy lugʻatga qoʻshish.
- Xatolar roʻyxati, soʻz izohi ("Izoh"), ortiqcha boʻshliqlarni olib tashlash, apostroflarni tartiblash.
- Bir tugma bilan kirill ↔ lotin ↔ yangi lotin transliteratsiyasi; istisnolar roʻyxati.
- 2026-yil 21-oktabrdagi OʻRQ-1184-son Qonun bilan tasdiqlangan yangi alifbo (Ö, Ğ, Ş, Ç) qoʻllab-quvvatlanadi.
- Veb-sahifadan koʻchirilgan matn avtomatik tozalanadi (Bloknot orqali oʻtkazish shart emas).

## Oʻrnatish

Reliz sahifasidan `UzImlo-…-portable-win-x64.zip` faylini yuklab oling, oching va
`UzImlo\UzImlo.exe` ni ishga tushiring. (Oʻrnatuvchi `UzImlo-Setup-….exe` 1.0 versiyada boʻladi.)

Dastur raqamli imzosiz boʻlgani uchun Windows SmartScreen *"Windows kompyuteringizni himoya qildi"*
degan ogohlantirish chiqarishi mumkin: **"Batafsil"** → **"Baribir ishga tushirish"** ni bosing.

## Buyruq satri

```
uzimlo-cli check matn.txt          # xato soʻzlar roʻyxati (satr:ustun)
uzimlo-cli translit --to lat26     # 1995 lotin → 2026 lotin
uzimlo-cli stats                   # lugʻat hajmi
```

---

# UzImlo (English)

**Spelling checker for Uzbek** in Cyrillic, Latin (1995) and the reformed Latin alphabet (2026).
A standalone, fully offline Windows application with no prerequisites.

> **Status:** in development (milestone M2, walking skeleton). The current build uses a tiny test
> word list. See [docs/PLAN.md](docs/PLAN.md) and [docs/PROGRESS.md](docs/PROGRESS.md).

## Build from source

Requirements: .NET SDK 10.0.404 or later 10.0.x (`global.json`). Linux or Windows.

```bash
dotnet test UzImlo.slnx                      # all tests (UI tests run headless)
dotnet run --project src/UzImlo.App          # desktop app
dotnet run --project src/UzImlo.Cli -- check file.txt
scripts/publish.sh win-x64                   # self-contained portable zip in artifacts/dist/
```

## Repository

| Path | Content |
|---|---|
| `src/UzImlo.Core` | normalisation, tokeniser, script detection, transliteration, automaton, checker |
| `src/UzImlo.Cli` | `uzimlo` command-line tool |
| `src/UzImlo.App` | Avalonia desktop application |
| `data/` | alphabets, rules, lexicon sources (text, reviewed) |
| `tools/` | build-time data pipeline (Python) |
| `docs/` | [SPEC](docs/SPEC.md), [ARCHITECTURE](docs/ARCHITECTURE.md), [ORTHOGRAPHY](docs/ORTHOGRAPHY.md), [DATA_SOURCES](docs/DATA_SOURCES.md), [ADRs](docs/adr/) |

Windows binaries are not code-signed, so SmartScreen may warn on first start ("More info" →
"Run anyway").

## Licence

All rights reserved (placeholder, see [LICENSE](LICENSE)). Third-party components:
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). Data sources and their licences:
[docs/DATA_SOURCES.md](docs/DATA_SOURCES.md).

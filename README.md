# UzImlo

**Oʻzbek tilidagi matnlar uchun imlo tekshiruvi** — kirill, lotin (1995) va yangi lotin (2026)
alifbolarida. Windows 10/11 uchun mustaqil dastur: internet kerak emas, administrator huquqi va
qoʻshimcha komponentlar talab qilinmaydi, hech qanday maʼlumot yuborilmaydi.

![UzImlo oynasi](docs/screenshots/v1.1-main-light.png)

## Imkoniyatlar

- Notoʻgʻri soʻzlar yozish paytida va matn qoʻyilganda qizil toʻlqinli chiziq bilan belgilanadi
  (aralash kirill-lotin harfli soʻzlar — binafsha, apostrof va eski alifbo — koʻk).
- Sichqonchaning oʻng tugmasi: tuzatish takliflari, matndagi barchasini almashtirish, oʻtkazib
  yuborish, shaxsiy lugʻatga qoʻshish, soʻz izohi.
- Xatolar roʻyxati (har bir xato soʻz va soni; bosilganda keyingi uchrashgan joyiga oʻtadi).
- **Izoh:** soʻzning asosiy shakli, turkumi va qoʻshimchalari (*kitob + lar + imiz + da*).
- Bir buyruq bilan kirill ↔ lotin ↔ yangi lotin transliteratsiyasi; istisnolar roʻyxati.
- 2026-yil 21-oktabrdagi OʻRQ-1184-son Qonun bilan tasdiqlangan yangi alifbo (Ö, Ğ, Ş, Ç).
- Ortiqcha boʻshliqlarni olib tashlash, apostroflarni tartiblash, aralash harflarni tuzatish.
- Veb-sahifadan koʻchirilgan matn avtomatik tozalanadi (Bloknot orqali oʻtkazish shart emas).
- Fayllar: .txt (UTF-8, UTF-16, Windows-1251), .docx, .rtf ochiladi; .txt va .docx saqlanadi; chop etish.
- Interfeys tili: lotin, yangi lotin, kirill yoki ingliz.
- Qulay koʻrinish: tugmalar paneli, alifbo almashtirgich, yorugʻ va qorongʻi mavzu (Windows
  mavzusiga ergashadi), matn kattaligi, klaviatura bilan toʻliq boshqarish.

![Windows 11 da qorongʻi mavzu](docs/screenshots/v1.1-windows-dark.png)

## Oʻrnatish

[Reliz sahifasidan](../../releases) birini yuklab oling:

- `UzImlo-Setup-1.1.0.exe` — oʻrnatuvchi (faqat joriy foydalanuvchi uchun, administrator huquqi
  soʻralmaydi; Boshlash menyusida yorliq; “Dasturlar” orqali oʻchiriladi);
- `UzImlo-1.1.0-portable-win-x64.zip` — oʻrnatishsiz versiya: oching va `UzImlo\UzImlo.exe` ni
  ishga tushiring (sozlamalar shu papkadagi `UserData` ichida saqlanadi).

Dastur raqamli imzosiz boʻlgani uchun Windows SmartScreen *“Windows kompyuteringizni himoya qildi”*
degan ogohlantirish chiqarishi mumkin: **“Batafsil”** → **“Baribir ishga tushirish”**. Fayllarning
butunligini `SHA256SUMS.txt` bilan tekshirish mumkin. Batafsil qoʻllanma:
[docs/QOLLANMA.md](docs/QOLLANMA.md).

## Sifat (oʻlchangan natijalar)

| Koʻrsatkich | Natija |
|---|---|
| Toʻgʻri soʻzni xato deb belgilash, qonun matnlari | 0,15 % |
| Xuddi shu, yangiliklar (qoʻlda tekshirilgan tanlov) | lotin ≈ 1,5 %, kirill ≈ 2,1 % |
| Sunʼiy xatolarni topish | kirill 90,9 %, lotin 89,9 %, yangi lotin 89,0 % |
| Toʻgʻri tuzatish 1-oʻrinda / beshtalikda | 94–96 % / 99 % |
| Transliteratsiya (rasmiy matnlar) | kirill → lotin 100 %, lotin → kirill 99,98 % |
| Tezlik | ~1 mln soʻz/soniya; 200 betlik matnda qayta tekshirish ~20 ms |

Barcha raqamlar va ularni oʻlchash usuli: [docs/PROGRESS.md](docs/PROGRESS.md).

## Buyruq satri

```
uzimlo-cli check matn.txt          # xato soʻzlar roʻyxati (satr:ustun)
uzimlo-cli suggest tugri           # tuzatish takliflari
uzimlo-cli translit --to lat26     # 1995 lotin → 2026 lotin (stdin → stdout)
uzimlo-cli analyze kitoblarimizda  # soʻz tarkibi (Izoh)
```

---

# UzImlo (English)

**Spelling checker for Uzbek** in Cyrillic, Latin (1995) and the reformed Latin alphabet (2026).
A standalone, fully offline Windows 10/11 application: no internet, no administrator rights, no
prerequisites, no telemetry.

Features: underlines while typing, suggestions with replace / replace all / ignore / add to
dictionary, error list, *Izoh* word analysis (lemma, part of speech, suffixes), one-click
transliteration between the three scripts with a user exception list, clean-up commands, sanitised
paste, .txt/.docx/.rtf files, printing, interface in Uzbek (three scripts) or English, light and
dark themes that follow Windows, command bar, zoom, full keyboard navigation
([UI design](docs/UI_DESIGN.md)). Measured
quality: see the table above and [docs/PROGRESS.md](docs/PROGRESS.md).

## Build from source

Requirements: .NET SDK 10.0.404 or later 10.0.x (`global.json`). Linux or Windows.

```bash
dotnet test UzImlo.slnx                      # all tests (UI tests run headless)
dotnet run --project src/UzImlo.App          # desktop app
dotnet run --project src/UzImlo.Cli -- check file.txt
scripts/publish.sh win-x64 1.1.0             # self-contained package + portable zip in artifacts/
pwsh scripts/windows-smoke-test.ps1 -Version 1.1.0   # Windows: installer + install/uninstall test
```

## Repository

| Path | Content |
|---|---|
| `src/UzImlo.Core` | normalisation, tokeniser, script detection, transliteration, automaton compiler, morphology analyser, checker, suggester, documents |
| `src/UzImlo.Cli` | `uzimlo-cli` command-line tool (check, suggest, translit, analyze, eval, bench) |
| `src/UzImlo.App` | Avalonia desktop application |
| `data/` | alphabets, rules, lexicon and grammar sources (text, reviewed), frequencies, Izoh glossary |
| `eval/` | evaluation sets (held-out clean text, injected errors, real misspellings) |
| `tools/` | build-time data pipeline (Python) |
| `installer/` | Inno Setup script |
| `docs/` | [SPEC](docs/SPEC.md), [ARCHITECTURE](docs/ARCHITECTURE.md), [ORTHOGRAPHY](docs/ORTHOGRAPHY.md), [DATA_SOURCES](docs/DATA_SOURCES.md), [UI_DESIGN](docs/UI_DESIGN.md), [ADRs](docs/adr/), [FINAL_REPORT](docs/FINAL_REPORT.md) |

Windows binaries are not code-signed, so SmartScreen may warn on first start ("More info" →
"Run anyway").

## Licence

All rights reserved (placeholder, see [LICENSE](LICENSE)). Third-party components:
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). Data sources and their licences, including the
separately licensed Izoh glossary (CC BY-SA 4.0) and an open provenance question about the stem
list: [docs/DATA_SOURCES.md](docs/DATA_SOURCES.md).

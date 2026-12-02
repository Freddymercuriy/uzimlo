# UzImlo — foydalanuvchi qoʻllanmasi

UzImlo oʻzbek tilidagi matnlarni kirill, lotin (1995) va yangi lotin (2026) alifbolarida imlo
jihatidan tekshiradi, tuzatish takliflarini beradi va matnni bir alifbodan boshqasiga oʻgiradi.
Dastur internetsiz ishlaydi va hech qanday maʼlumotni hech qayerga yubormaydi.

## 1. Oʻrnatish

**Oʻrnatuvchi.** `UzImlo-Setup-1.0.0.exe` faylini ishga tushiring. Administrator huquqi
soʻralmaydi: dastur faqat sizning foydalanuvchingiz uchun `%LOCALAPPDATA%\Programs\UzImlo`
papkasiga oʻrnatiladi va Boshlash menyusida “UzImlo” yorligʻi paydo boʻladi. Oʻchirish:
*Sozlamalar → Ilovalar* yoki *Boshqaruv paneli → Dasturlar* orqali.

**Oʻrnatishsiz versiya.** `UzImlo-1.0.0-portable-win-x64.zip` ni istalgan papkaga (masalan,
fleshkaga) oching va `UzImlo\UzImlo.exe` ni ishga tushiring. Sozlamalar va shaxsiy lugʻat shu
papkadagi `UserData` ichida saqlanadi.

**SmartScreen.** Dastur raqamli imzosiz, shuning uchun birinchi marta Windows *“Windows
kompyuteringizni himoya qildi”* deb ogohlantirishi mumkin. **“Batafsil”** ni, soʻng **“Baribir
ishga tushirish”** ni bosing. Yuklab olingan fayl butunligini `SHA256SUMS.txt` bilan solishtirish
mumkin (PowerShell: `Get-FileHash UzImlo-Setup-1.0.0.exe`).

Talablar: Windows 10 yoki 11 (64 bit). .NET yoki boshqa qoʻshimcha dastur kerak emas.

## 2. Asosiy oyna

![Asosiy oyna](screenshots/m6-main-window.png)

Matnni yozing, faylni oching yoki boshqa joydan koʻchirib qoʻying. Tekshirish avtomatik:
yozishni toʻxtatganingizdan keyin bir lahzada xatolar belgilanadi.

| Chiziq | Maʼnosi |
|---|---|
| qizil toʻlqinli | lugʻatda yoʻq soʻz (ehtimoliy xato) |
| binafsha | kirill va lotin harflari aralashgan soʻz (masalan, kirillcha soʻz ichida lotincha “o”) |
| koʻk | apostrof belgisi notoʻgʻri (qatʼiy rejimda) yoki yangi lotin matnida eski harflar |

Pastki qatorda: xatolar soni, soʻzlar soni, kursor oʻrni va matnning alifbosi (masalan,
“Lotin (1995) + Kirill”).

## 3. Xatolarni tuzatish

- Xato soʻz ustida **sichqonchaning oʻng tugmasini** bosing: yuqorida tuzatish takliflari
  (eng ehtimolligi birinchi). Taklifni bosing — soʻz almashtiriladi.
- **Hammasini almashtirish** — matndagi shu xatoning barcha nusxalarini bitta amalda
  almashtiradi (Ctrl+Z bilan bir marta bekor qilinadi).
- **Oʻtkazib yuborish** — soʻz shu ish seansi davomida xato hisoblanmaydi.
- **Lugʻatga qoʻshish** — soʻz shaxsiy lugʻatga yoziladi va barcha alifbolarda toʻgʻri
  hisoblanadi.
- **F8** — keyingi xatoga oʻtish, **F7** — hozir tekshirish.
- **Xatolar roʻyxati** (oʻngda): har bir xato soʻz va necha marta uchragani. Soʻzni bossangiz,
  kursor uning keyingi uchrashgan joyiga oʻtadi. Roʻyxatni × bilan yopish va *Koʻrinish* menyusidan
  qayta ochish mumkin.

## 4. Izoh

Soʻzni belgilang yoki kursorni ustiga qoʻyib **Ctrl+I** ni bosing (yoki oʻng tugma → *Izoh*).
Izoh panelida soʻzning tarkibi, asosiy shakli va turkumi koʻrsatiladi, har bir qoʻshimcha
izohlanadi:

```
kitob + lar + imiz + da
Asosiy shakli: kitob · ot
  -lar  — koʻplik qoʻshimchasi
  -imiz — egalik qoʻshimchasi, I shaxs koʻplik (bizning)
  -da   — oʻrin-payt kelishigi
```

Baʼzi soʻzlar uchun inglizcha tarjima ham chiqadi (manba: Wiktionary, CC BY-SA 4.0 litsenziyasi).

## 5. Alifboni oʻgirish

*Alifbo* menyusi:

| Buyruq | Tugmalar |
|---|---|
| Kirillga oʻgirish | Ctrl+Shift+K |
| Lotinga oʻgirish (1995) | Ctrl+Shift+L |
| Yangi lotinga oʻgirish (2026) | Ctrl+Shift+Y |

Matnning bir qismi belgilangan boʻlsa — faqat shu qism, aks holda butun matn oʻgiriladi. Har qanday
alifbodagi matnni (aralash boʻlsa ham) tanlangan alifboga oʻgiradi. Natijani **Ctrl+Z** bilan bir
qadamda bekor qilish mumkin. Ruscha va inglizcha soʻzlar, havolalar, elektron pochta manzillari
oʻzgartirilmaydi.

Lotindan kirillga oʻgirishda lugʻatdan foydalaniladi: *konferensiya → конференция*,
*fakultet → факультет*. Dastur notoʻgʻri oʻgiradigan soʻzlar uchun **Istisnolar roʻyxati**ga juftlik
qoʻshing (masalan, *Оксфорд — Oksford*): u ikkala yoʻnalishda ham, qoʻshimchali shakllarda ham
qoʻllanadi.

## 6. Tozalash buyruqlari (*Xizmat* menyusi)

- **Ortiqcha boʻshliqlarni olib tashlash** — soʻzlar orasidagi ketma-ket boʻshliqlar, qator
  oxiridagi boʻshliqlar va tinish belgisi oldidagi boʻshliq olib tashlanadi; qatorlar
  birlashtirilmaydi.
- **Apostroflarni tuzatish** — `'`, `‘`, `’`, `` ` `` kabi belgilar oʻrniga toʻgʻri belgilar:
  oʻ/gʻ uchun **ʻ**, tutuq belgisi uchun **ʼ**.
- **Aralash harflarni tuzatish** — kirillcha soʻz ichidagi lotin harflari (va aksincha)
  almashtiriladi.

Internetdan koʻchirib qoʻyilgan matn avtomatik tozalanadi: HTML qoldiqlari, uzilmas boʻshliqlar,
koʻrinmas belgilar olib tashlanadi.

## 7. Shaxsiy lugʻat

*Imlo → Shaxsiy lugʻat…*: atamalar, ismlar, qisqartmalar roʻyxati. Soʻz qoʻshish, oʻchirish,
fayldan olish (har qatorda bitta soʻz, UTF-8) va faylga saqlash mumkin.

## 8. Fayllar va chop etish

- **Ochish (Ctrl+O):** .txt (UTF-8, UTF-16, Windows-1251 avtomatik aniqlanadi), .docx, .rtf.
  Word va RTF fayllaridan faqat matn olinadi (formatlash saqlanmaydi).
- **Saqlash (Ctrl+S):** .txt (UTF-8) yoki .docx. RTF fayli .txt yoki .docx sifatida saqlanadi.
- **Chop etish (Ctrl+P):** printer va nusxalar sonini tanlang.
- Saqlanmagan oʻzgarishlar boʻlsa, dastur yopishdan yoki boshqa fayl ochishdan oldin soʻraydi.

## 9. Sozlamalar (*Xizmat → Sozlamalar…*)

- **Interfeys tili:** oʻzbekcha (lotin), oʻzbekcha (yangi lotin), oʻzbekcha (kirill), inglizcha.
- **Shrift va oʻlchami** (Ctrl + / Ctrl − bilan ham kattalashtirish va kichiklashtirish mumkin).
- **Lotin imlosi:** matndan aniqlash, 1995-yilgi alifbo yoki 2026-yilgi yangi alifbo.
- **Tekshirish:** apostroflarni qatʼiy tekshirish; ruscha va inglizcha soʻzlarni tekshirmaslik;
  qisqartmalarni tekshirmaslik; ehtimoliy xatolarni belgilash (masalan, *hol* oʻrniga kam
  ishlatiladigan *xol* yozilgan boʻlsa).

Sozlamalar, shaxsiy lugʻat va istisnolar oddiy UTF-8 fayllarda saqlanadi:
`%APPDATA%\UzImlo\settings.json`, `dictionary.txt`, `exceptions.tsv` (oʻrnatishsiz versiyada —
`UserData` papkasida). Dastur oʻchirilganda bu fayllar saqlanib qoladi.

## 10. Buyruq satri

Dastur papkasidagi `uzimlo-cli.exe` koʻp fayllarni tekshirish uchun:

```
uzimlo-cli check matn.txt          # xatolar: satr:ustun
uzimlo-cli suggest tugri           # takliflar
uzimlo-cli translit --to cyr < lotin.txt > kirill.txt
uzimlo-cli analyze kitoblarimizda  # soʻz tarkibi
```

## 11. Cheklovlar

- Dastur imloni tekshiradi; grammatika va tinish belgilarini tekshirmaydi.
- Lugʻatda yoʻq atoqli otlar (kam uchraydigan ismlar, xorijiy nomlar) xato deb belgilanishi
  mumkin — ularni shaxsiy lugʻatga qoʻshing.
- Kirill yozuvidagi qoʻshib yoziladigan *-у/-ю* bogʻlovchisi (*меҳру шафқат*) hozircha
  tanilmaydi: uni qabul qilish *китоби → китобу* kabi xatolarni yashirib qoʻyar edi.
- Yangi lotin (2026) imlosining *sʼh → sh* kabi baʼzi qoidalari hali rasman toʻliq eʼlon
  qilinmagan; dastur hozirgi qonun matniga tayanadi.
- Oʻrnatuvchi oynasi ingliz yoki rus tilida.
- MS Word ichida ishlaydigan qoʻshimcha 1.0 versiyada yoʻq.

# Orthography: official sources, findings and decisions

Research done 2026-12-01 for milestone M1. Cleaned copies of the official texts are in
[`docs/sources/`](sources/) (official legislative texts are not objects of copyright under the
Law of the Republic of Uzbekistan "On copyright and related rights", art. 8).
Machine-readable tables live in `data/orthography/` (milestone M3); this document explains them.

## 1. Official documents

| ID | Document | Where | Status (2026-12-01) | Used for |
|---|---|---|---|---|
| S1 | Law No. 931-XII of 02.09.1993 "Lotin yozuviga asoslangan oʻzbek alifbosini joriy etish toʻgʻrisida", art. 1 as amended by Law No. 71-I of 06.05.1995 | <https://lex.uz/docs/112286> · [copy](sources/lex-112286-alifbo-1995.txt) | in force until 21.04.2027 | `lat95` alphabet, letter ↔ Cyrillic correspondence |
| S2 | Cabinet of Ministers resolution No. 339 of 24.08.1995, annex "Oʻzbek tilining asosiy imlo qoidalari" (82 rules) | <https://lex.uz/docs/1625271> · [copy](sources/lex-1625271-imlo-qoidalari-1995.txt) | in force | spelling of letters, suffixes and boundary changes, compounds, hyphenation, capitals |
| S3 | Law OʻRQ-1184 of 21.10.2026 amending Law No. 931-XII (Legislative Chamber 07.07.2026, Senate 10.09.2026) | <https://lex.uz/docs/8548754> · [copy](sources/lex-8548754-ORQ-1184.txt) | signed; **not yet in force** | `lat26` alphabet |
| S4 | Law No. 931-XII, art. 1 in the wording of OʻRQ-1184 | <https://lex.uz/docs/112286?ONDATE=22.04.2027> · [copy](sources/lex-112286-alifbo-2027.txt) | in force from **22.04.2027** | `lat26` letter list, order and code points |
| S5 | Draft Cabinet resolution "Oʻzbek alifbosiga kiritilgan oʻzgartirishlarni jamiyat hayotining barcha sohalariga joriy etish chora-tadbirlari toʻgʻrisida" (implementation programme required by S3 art. 3) | regulation.adliya.uz, project 11980; reported by [gazeta.uz, 21.11.2026](https://www.gazeta.uz/oz/2026/11/21/alphabet-uzb/), [kun.uz, 28.11.2026](https://kun.uz/news/2026/11/28/ozbekistonda-yangi-alifboga-otish-tartibi-belgilanmoqda-62610) | **draft**, public discussion until 06.12.2026 | transition periods (informative only) |
| S6 | New "Oʻzbek tilining imlo qoidalari" based on the reformed alphabet | — | **not published**: public discussion planned for December 2026, submission to the Cabinet in January 2027; punctuation rules by February 2027; a two-volume spelling dictionary planned for 2027–2028 (same reports as S5). Re-checked before release 1.0.0 (2026-12-02): still not published | — |
| S7 | Cyrillic orthography: "Ўзбек орфографиясининг асосий қоидалари" (Council of Ministers of the Uzbek SSR, 1956) | no official online text found on lex.uz or elsewhere (searched 2026-12-01) | historical; Cyrillic remains in wide use | Cyrillic letter inventory; morphological spelling principles are the same as in S2 |

### Findings that add to the brief

- S3/S4 confirm the brief: Oʻ→**Ö**, Gʻ→**Ğ**, Sh→**Ş**, Ch→**Ç**, 28 letters plus the tutuq belgisi,
  in force 22.04.2027 (S3 art. 4: six months after official publication on 21.10.2026).
- **Ng is no longer a letter combination** in `lat26` (it is simply *n* + *g*; spelling unchanged).
- Exact code points used in the official text: Ç U+00C7, ç U+00E7, Ö U+00D6, ö U+00F6, Ğ U+011E,
  ğ U+011F, Ş U+015E, ş U+015F, tutuq belgisi **ʼ U+02BC**.
- Official letter order (collation) of `lat26`:
  `A B D E F G Ğ H I J K L M N O Ö P Q R S Ş Ç T U V X Y Z ʼ`.
- S3 art. 2: documents, currency and securities issued with the old letters remain valid; signs and
  attributes are used until worn out or until a deadline set by the programme (S5).
- S5 (draft): ID cards etc. in the new alphabet after 22.04.2027, old blank forms until 01.01.2028;
  packaging may use either alphabet 22.04.2027–22.04.2028, old packaging stock until 22.04.2029;
  school textbooks 2027–2031; lenient spelling assessment in schools until 01.08.2028.
- **Consequence for UzImlo:** until S6 is published, `lat26` spelling = `lat95` spelling with the
  four letters substituted. All letter mappings and rules are data (`data/orthography/`), so the
  official rules become a data update. Re-check S5/S6 before the v1.0.0 release.

## 2. The three orthographies

| Script ID | Letters (official order) |
|---|---|
| `cyr` | А Б В Г Д Е Ё Ж З И Й К Л М Н О П Р С Т У Ф Х Ц Ч Ш Ъ Ь Э Ю Я Ў Қ Ғ Ҳ |
| `lat95` | A B D E F G H I J K L M N O P Q R S T U V X Y Z Oʻ Gʻ Sh Ch Ng ʼ (S1: 26 letters + 3 combinations; ʻ is U+02BB, ʼ is U+02BC) |
| `lat26` | A B D E F G Ğ H I J K L M N O Ö P Q R S Ş Ç T U V X Y Z ʼ (S4) |

S1 as published on lex.uz renders the modifier of oʻ/gʻ with a backtick (`O\`o\``); this is a
typographic artefact of the site. The typographic standard (Unicode, CLDR `uz_Latn`, the 1995 rules
text itself in its examples) is U+02BB for oʻ/gʻ and U+02BC for the tutuq belgisi.

## 3. Transliteration rules

Neither S1 nor S2 contains a complete letter-by-letter conversion procedure; S1 gives the letter
correspondence, and the context rules below are the established conventions that the examples in
S2 follow (e.g. *radiostansiya* rule 48, *Rossiya Federatsiyasi* rule 71, *sentabr, noyabr* rule 1,
*poyezd* rules 6 and 31, *sheʼr, eʼlon* rule 32, *Isʼhoq* rule 17).

### 3.1 `cyr` → `lat95`

| Cyrillic | Latin | Condition |
|---|---|---|
| а б в г д ж з и й к л м н о п р с т у ф х ч ш | a b v g d j z i y k l m n o p r s t u f x ch sh | always |
| ў қ ғ ҳ | oʻ q gʻ h | always |
| е | **ye** | word-initially, after a vowel, after ъ or ь (*ер → yer, поезд → poyezd, объект → obyekt*) |
| е | e | elsewhere (*кел → kel*) |
| э | e | always (*экран → ekran, поэма → poema*) |
| ё ю я | yo yu ya | always (*ёз → yoz, юлдуз → yulduz*) |
| ц | **ts** | after a vowel (*милиция → militsiya, абзац → abzats*) |
| ц | s | word-initially and after a consonant (*цирк → sirk, концерт → konsert*) |
| ъ | — | before е ё ю я **after a consonant** (Russian loans; the vowel yields y: *съезд → syezd, объект → obyekt*) |
| ъ | ʼ | elsewhere (*маъно → maʼno, шеър → sheʼr*), including before ё ю я after a vowel (Arabic loans: *меъёр → meʼyor, маъюс → maʼyus*; found in the golden set) |
| ўъ | oʻ | no tutuq after oʻ (S2 rule 32: *мўъжиза → moʻjiza*) |
| ь | y | before о (*бульон → bulyon, павильон → pavilyon*) |
| ь | — | elsewhere dropped (*медаль → medal*; before е ё ю я the vowel itself yields y: *пьеса → pyesa*) |
| с + ҳ | **sʼh** | marks s + h, distinct from sh = ш (*Исҳоқ → Isʼhoq*, S2 rule 17) |

Case: a Cyrillic capital that becomes two Latin letters is written title-case (Ш → Sh) unless the
word is in capitals (ШАҲАР → SHAHAR); a single capital followed by a full stop (an initial) stays
title-case (Ш. → Sh.). The modifier ʻ has no case (Ў → Oʻ, ЎЗБЕК → OʻZBEK).

### 3.2 `lat95` → `cyr`

Inverse of 3.1, plus decisions that need the lexicon (milestones M3–M4):

| Latin | Cyrillic | How it is decided |
|---|---|---|
| sh ch oʻ gʻ ng sʼh ʼ | ш ч ў ғ нг сҳ ъ | always |
| ye yo yu ya | е ё ю я | default (also across a morpheme boundary: *qoʻy + a → қўя*) |
| yo | йо | lexicon (*rayon → район*) |
| e | э | word-initially and after a vowel (*ekran → экран, poema → поэма*), else е |
| ts | ц | after a vowel and before *iy, io, ia, e* or at the end of a word (*militsiya → милиция, revolyutsion, benefitsiar, dotsent, abzats*) |
| ts | тс | elsewhere — a t + s morpheme boundary (*ketsa → кетса, aytsin → айтсин, layoqatsiz → лаёқатсиз*) |
| ks | кц | before *iya, ion* (*aksiya → акция, auksion → аукцион, funksional → функционал*) |
| s | ц | lexicon only (*sirk → цирк, konsert → концерт*) |
| — | ь, ъ | restored from the lexicon (*medal → медаль, obyekt → объект*) |
| whole word | anything | exception list, system and user (*sentabr ↔ сентябрь, oktabr ↔ октябрь, rol ↔ роль, sirk ↔ цирк, budjet ↔ бюджет*); inflected and derived forms follow the stem |
| II, XX, ID, PDF … | unchanged | Roman numerals and `keep-latin.tsv` abbreviations stay in Latin letters |

**ь before suffixes.** Official Cyrillic text drops a final ь before a suffix: *апрель → апрелдаги*
(×297 on lex.uz), *июль → июлдаги* (×78; *июльдаги* only ×8), *медаль → медаллари*. UzImlo follows
this when it converts inflected forms of exception words.

### 3.3 `lat95` ↔ `lat26`

| `lat95` | `lat26` | Note |
|---|---|---|
| oʻ Oʻ gʻ Gʻ | ö Ö ğ Ğ | any apostrophe variant after o/g is accepted on input (§4) |
| sh Sh SH | ş Ş Ş | |
| ch Ch CH | ç Ç Ç | |
| sʼh | sh | **provisional** (S6 not published): in `lat26` *sh* can only mean s + h, so the separator is no longer needed (*Isʼhoq → Ishoq, asʼhob → ashob*). Reverse: every `lat26` *sh* → `lat95` *sʼh*. One data flag switches this. |
| ng, ʼ, all other letters | unchanged | Ng is no longer a separate letter (S4) |

Case: Ş/Ç/Ö/Ğ → Sh/Ch/Oʻ/Gʻ in title case, SH/CH/Oʻ/Gʻ when the word is in capitals.

### 3.4 Measured accuracy (milestone M3)

Golden set: 12 545 Cyrillic–Latin word pairs (208 442 tokens) aligned from seven lex.uz documents
published in both scripts (`tests/golden/translit-pairs.tsv`, built by `tools/golden/`), 300
aligned paragraphs, and 131 hand-verified `lat95`–`lat26` pairs.

| Direction | Result |
|---|---|
| `cyr` → `lat95` | 100.000 % of tokens (12 545 / 12 545 word types) |
| `lat95` → `cyr` | 99.94 % of tokens; the 49 remaining types need the lexicon (ь, ц after a consonant: *aksept → акцепт, fakultet → факультет*) |
| round trip `cyr` → `lat95` → `cyr` | 99.61 % of word types |
| paragraphs `cyr` → `lat95` | 300 / 300 exact |
| `lat95` ↔ `lat26` | 131 / 131, only documented difference *sʼh → sh* |

#### Lexicon-based Latin → Cyrillic (M5)

`LexiconCyrillicSpeller` (L-07) consults the Cyrillic automaton: when the rule spelling is not a
dictionary word it searches for the nearest one reachable by orthographic alternations only (с→ц,
тс→ц, е↔э, а/у/о→я/ю/ё after a consonant, йо→ё …, ъ↔ь, inserted ь; at most 3, words of 4+
letters); when both spellings are in the lexicon (*факултет / факультет*) the one with ь or ц wins
only if the Cyrillic corpus uses it more often. Words it cannot place keep the rule spelling.

| `lat95` → `cyr` on the golden set (86 source-error pairs excluded) | Tokens | Types | Pairs marked *lexicon* |
|---|---|---|---|
| rules only | 99.93 % | 99.57 % | 0 / 49 |
| rules + lexicon | **99.98 %** | **99.84 %** | 31 / 49 |

The 18 unsolved *lexicon* pairs are missing from the lexicon in their Cyrillic spelling
(*принципал, акцепт, рельеф, кабель, цивилизация* — the lexicon has only the rule-derived
*сивилизация*) or are corpus-preferred variants (*фестивал* 208 × vs *фестиваль* 161 ×).

The aligned text also contains defects of the source itself (excluded from the golden set and
reported here): Latin *p* typed instead of Cyrillic *р* (*шаpт*, so lex.uz's own Latin shows
*shapt*), Cyrillic letters inside Latin examples of the 1995 rules, and typos such as *таьминоти*.

## 4. Input normalisation (all scripts)

- oʻ, gʻ: accept U+02BB, U+0027, U+0060, U+2018, U+2019, U+00B4, U+02BC after o/g; normalise to U+02BB.
- tutuq belgisi: accept the same set elsewhere; normalise to U+02BC. Context decides: after o or g
  and before a letter that cannot follow the tutuq in that position, it is the oʻ/gʻ modifier;
  `oʼ`/`gʼ` followed by a vowel stays ambiguous and is resolved by the lexicon (*vaʼda* vs *oʻ*).
- `lat26` look-alikes: Ș/ș U+0218/0219 → Ş/ş; Ǧ U+01E6 → Ğ; decomposed sequences → NFC.
- Homoglyphs (Latin a o e c p x y vs Cyrillic а о е с р х у …) inside a word are reported as their
  own error type.
- A word is not flagged for its apostrophe variant unless "strict typography" is switched on.

## 5. Deviations from the brief

None. The official documents confirm the brief and add details (§1). Open items: S5 and S6 are
drafts or unpublished, so `lat26` uses the provisional rules above; this is listed as a known
limitation and re-checked before release.

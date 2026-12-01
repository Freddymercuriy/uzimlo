# Orthography tables

All alphabet and conversion rules of UzImlo live here (brief §6.1, ADR 0003). They are embedded in
`UzImlo.Core.dll` at build time; a rule change is a change to these files only. Sources and the
reasoning behind each rule: [docs/ORTHOGRAPHY.md](../../docs/ORTHOGRAPHY.md).

| File | Content |
|---|---|
| `alphabets.tsv` | letters of `cyr`, `lat95`, `lat26` in official order, with vowel flags |
| `cyr-lat95.tsv` | Cyrillic → Latin (1995) rules |
| `lat95-cyr.tsv` | Latin (1995) → Cyrillic rules (defaults; the lexicon and exceptions decide ambiguous cases) |
| `lat95-lat26.tsv`, `lat26-lat95.tsv` | 1995 ↔ 2026 Latin |
| `exceptions.tsv` | system transliteration exceptions (stems), applied in both directions |
| `keep-latin.tsv` | international Latin abbreviations kept unchanged in Cyrillic text (ID, PDF …) |
| `homoglyphs.tsv` | Latin/Cyrillic look-alike letters |

## Rule file format

Tab-separated: `from`, `to`, `when`. At each position the longest `from` that matches is used;
among rules with the same `from`, the first whose conditions all hold wins. An empty `to` deletes.
Matching is case-insensitive; capitalisation is re-applied to the output (Ш → Sh, ШАҲАР → SHAHAR).

Conditions in `when` (comma-separated, all must hold; `!` negates):

| Condition | Meaning |
|---|---|
| `start` | at the start of a word or a hyphenated part |
| `end` | at the end of a word or a hyphenated part |
| `after=X` | the previous character is in X |
| `before=X` | the next character after the match is in X |
| `followed=a\|b` | the text after the match starts with one of the `\|`-separated sequences |

`X` is a list of literal characters or a class: `@vowel`, `@consonant`, `@letter` (from `alphabets.tsv`).

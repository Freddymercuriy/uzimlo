# ADR 0003 — `lat26` before the official spelling rules exist

- Status: accepted (2026-12-01); revisit when the new "Oʻzbek tilining imlo qoidalari" are published

## Context
Law OʻRQ-1184 (in force 22.04.2027) fixes the reformed alphabet (Ö Ğ Ş Ç, 28 letters + ʼ; Ng no
longer a letter). The new spelling rules are not published yet (public discussion planned for
December 2026). The 1995 rules use *sʼh* to separate s + h from sh = ш.

## Decision
- `lat26` spelling = `lat95` spelling with oʻ→ö, gʻ→ğ, sh→ş, ch→ç (case-aware).
- *sʼh* (s + h) becomes plain *sh* in `lat26`, because *sh* can no longer mean ш; the reverse maps
  every `lat26` *sh* to `lat95` *sʼh*. This is one flag in `data/orthography/lat95-lat26.tsv`.
- In a `lat26` document, words written with the old letters are reported as a distinct issue
  ("old alphabet") with a one-click fix, not as plain misspellings.
- Everything is data; when the official rules appear, update the tables and the golden tests.

## Consequences
The `lat95 ↔ lat26` golden set is 100 % by construction except the documented *sʼh* difference.
Known limitation until the official rules are published.

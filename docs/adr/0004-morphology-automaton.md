# ADR 0004 — Morphology compiled to one minimal DFA per script

- Status: accepted (2026-12-01)

## Context
Uzbek is agglutinative; the reference advertises > 1.7 billion forms. Storing forms is impossible;
lookup must cost O(word length) and suggestions must only return valid words.

## Options
1. Full-form DAFSA built by enumerating all forms — enumeration of 10^9 strings is too slow.
2. Hunspell-style affix stripping at runtime — cost depends on affix tables, weak control of order.
3. **Continuation-class compilation**: stem trie + suffix state machine joined by ε at stem ends,
   determinised and minimised offline into one DFA per script.

## Decision
Option 3. Suffix allomorphs are selected by the stem end class at compile time (vowel/consonant,
k/q, doubled consonant), stem alternations are lexical flags producing restricted stem variants.
Per-script DFAs (cyr, lat95, lat26) are compiled from the same `lat95` sources; Cyrillic stem forms
come from the lexicon when irregular. A separate non-determinised analyser serves Izoh.

## Consequences
Lookup and suggestion search share one structure; the generative count is reported by counting
paths (`uzimlo-cli stats`). Strict continuation classes plus negative examples guard against
overgeneration.

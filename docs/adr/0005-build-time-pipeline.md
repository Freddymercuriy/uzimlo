# ADR 0005 — Build-time data pipeline: Python for corpora, C# for compilation

- Status: accepted (2026-12-01)

## Context
Corpus work (streaming Hugging Face parquet shards, counting, candidate mining) is fastest to write
in Python; the shipped product must not need Python, and CI should not download corpora.

## Decision
- `tools/*.py` (run manually, Python 3.12 in `.venv/`) turn sources into reviewed, deterministic TSV
  files under `data/` with provenance; these derived files are committed, raw corpora are not.
- The compiler is C# (`UzImlo.Core.Compilation`, `uzimlo-cli build-data`), so CI builds the binary
  automata from committed sources with only the .NET SDK.

## Consequences
Re-running the pipeline needs network access and a few GB of scratch space; CI never does.

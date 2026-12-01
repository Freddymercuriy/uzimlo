#!/usr/bin/env bash
# Downloads the corpus shards used by the lexicon pipeline into tools/cache/hf/ (git-ignored).
# Apache-2.0 datasets: tahrirchi/uz-crawl (all shards), murodbek/uz-books (4 of 39 "original" shards).
# Resumable (curl -C -). Total ≈ 2.7 GB.
set -euo pipefail
cd "$(dirname "$0")/../.."
dest=tools/cache/hf
mkdir -p "$dest/uz-crawl" "$dest/uz-books"
get() { # url file
  if [[ -s "$2" && ! -f "$2.part" ]]; then echo "have $2"; return; fi
  touch "$2.part"
  curl -sSL --fail --retry 5 --retry-delay 5 -C - -o "$2" "$1" && rm -f "$2.part" && echo "got $2 ($(du -h "$2" | cut -f1))"
}
base=https://huggingface.co/datasets/tahrirchi/uz-crawl/resolve/main/data
for i in 0 1 2 3 4 5 6; do get "$base/news-0000$i-of-00007.parquet" "$dest/uz-crawl/news-$i.parquet"; done
get "$base/telegram_blogs-00000-of-00001.parquet" "$dest/uz-crawl/telegram.parquet"
api=https://huggingface.co/api/datasets/murodbek/uz-books/tree/main/data
for n in 00000 00010 00020 00030; do
  path=$(curl -sS "$api" | python3 -I -c "import json,sys; print([f['path'] for f in json.load(sys.stdin) if f['path'].startswith('data/original-$n-')][0])")
  get "https://huggingface.co/datasets/murodbek/uz-books/resolve/main/$path" "$dest/uz-books/original-$n.parquet"
done
echo "download: done"

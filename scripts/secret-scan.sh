#!/usr/bin/env bash
# secret-scan.sh — refuse to push secrets, forbidden paths or oversized files.
#
# Scans every file tracked by git (working tree) plus the patches of commits
# not yet on the remote. Prints only file names / commit ids, never the
# matching text. Exit 0 = clean, 1 = problem found.
#
# Installed as .git/hooks/pre-push by scripts/install-hooks.sh.

set -u
REPO_DIR="$(git rev-parse --show-toplevel 2>/dev/null)" || { echo "secret-scan: not a git repo" >&2; exit 1; }
cd "$REPO_DIR" || exit 1

fail=0
tmp="$(mktemp -d)"; chmod 700 "$tmp"
trap 'rm -rf "$tmp"' EXIT

# 1. Well-known token formats.
cat > "$tmp/patterns" <<'EOF'
[0-9]{8,10}:AA[0-9A-Za-z_-]{30,}
gh[pousr]_[A-Za-z0-9]{36,}
github_pat_[A-Za-z0-9_]{60,}
sk-ant-[A-Za-z0-9_-]{20,}
sk-(proj-)?[A-Za-z0-9]{32,}
-----BEGIN ([A-Z]+ )?PRIVATE KEY-----
AKIA[0-9A-Z]{16}
xox[baprs]-[0-9A-Za-z-]{10,}
hf_[A-Za-z0-9]{30,}
EOF

# 2. Exact values of every secret in the local Hermes configuration
#    (values >= 12 chars), kept in a private temp file and never printed.
if [[ -r "$HOME/.hermes/.env" ]]; then
  sed -nE 's/^[[:space:]]*(export[[:space:]]+)?[A-Za-z_][A-Za-z0-9_]*[[:space:]]*=[[:space:]]*//p' "$HOME/.hermes/.env" \
    | sed -E "s/[[:space:]]+#.*$//; s/^['\"]//; s/['\"][[:space:]]*$//" \
    | awk 'length($0) >= 12' > "$tmp/values"
else
  : > "$tmp/values"
fi

mapfile -d '' files < <(git ls-files -z --cached --others --exclude-standard)

check_stream() {  # $1 = label; stdin = content
  local label="$1" hit=0
  local content; content="$(cat)"
  if printf '%s' "$content" | grep -qE -f "$tmp/patterns"; then hit=1; fi
  if [[ -s "$tmp/values" ]] && printf '%s' "$content" | grep -qF -f "$tmp/values"; then hit=1; fi
  if [[ $hit -eq 1 ]]; then echo "secret-scan: possible secret in ${label}" >&2; return 1; fi
  return 0
}

for f in "${files[@]}"; do
  [[ -f "$f" ]] || continue
  # Forbidden paths.
  case "$f" in
    .agent/*|*/.agent/*|.env|*/.env|*.env|INBOX.md|*.pem|*.pfx|*.p12|id_rsa*|*/.hermes/*)
      echo "secret-scan: forbidden path tracked: $f" >&2; fail=1; continue ;;
  esac
  # Size limit (50 MB).
  size=$(stat -c %s "$f" 2>/dev/null || echo 0)
  if (( size > 50*1024*1024 )); then echo "secret-scan: file over 50 MB: $f" >&2; fail=1; fi
  # Skip binary content for the text scan (but large-binary check above still applies).
  if grep -qI . "$f" 2>/dev/null || [[ ! -s "$f" ]]; then
    if grep -qE -f "$tmp/patterns" "$f" 2>/dev/null; then
      echo "secret-scan: token-like string in $f" >&2; fail=1
    fi
    if [[ -s "$tmp/values" ]] && grep -qF -f "$tmp/values" "$f" 2>/dev/null; then
      echo "secret-scan: a value from ~/.hermes/.env appears in $f" >&2; fail=1
    fi
  fi
done

# 3. Unpushed history (patches of commits not on any remote branch).
if git rev-parse --verify -q HEAD >/dev/null; then
  if git rev-parse --verify -q '@{upstream}' >/dev/null 2>&1; then
    range='@{upstream}..HEAD'
  elif [[ -n "$(git remote)" ]] && [[ -n "$(git branch -r 2>/dev/null)" ]]; then
    range="HEAD --not --remotes"
  else
    range="HEAD"
  fi
  # shellcheck disable=SC2086
  for c in $(git rev-list $range 2>/dev/null); do
    git show --format= --no-color "$c" | check_stream "commit ${c:0:10}" || fail=1
  done
fi

if [[ $fail -ne 0 ]]; then
  echo "secret-scan: FAILED — push blocked." >&2
  exit 1
fi
echo "secret-scan: clean (${#files[@]} files checked)"
exit 0

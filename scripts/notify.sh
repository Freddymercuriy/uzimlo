#!/usr/bin/env bash
# notify.sh — send a progress message to the project owner (Telegram via Hermes).
#
# Usage:
#   scripts/notify.sh "<text>"            # plain message (Uzbek, Latin script)
#   scripts/notify.sh --file <path>       # long content as a text file
#   scripts/notify.sh "MEDIA:/abs/path.png caption"   # attachment (Hermes syntax)
#
# Order of attempts: `hermes send --to $TELEGRAM_TARGET`, then the Telegram
# Bot API directly with credentials read from ~/.hermes/.env.
# Every message is appended to docs/PROGRESS.md with a UTC timestamp and the
# delivery result. Secrets are never printed. The script ALWAYS exits 0 so a
# failed notification can never break a build.
#
# Environment:
#   TELEGRAM_TARGET   default "telegram" (Hermes home channel); or telegram:<chat_id>
#   NOTIFY_DRY_RUN=1  log only, do not send (used by tests)

set -u
umask 077

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
PROGRESS="$REPO_DIR/docs/PROGRESS.md"
TARGET="${TELEGRAM_TARGET:-telegram}"
HERMES_ENV="${HOME}/.hermes/.env"

mode="text"
payload=""
if [[ "${1:-}" == "--file" ]]; then
  mode="file"
  payload="${2:-}"
  if [[ -z "$payload" || ! -f "$payload" ]]; then
    echo "notify: file not found: ${payload}" >&2
    exit 0
  fi
else
  payload="${1:-}"
  if [[ -z "$payload" && ! -t 0 ]]; then payload="$(cat)"; fi
  if [[ -z "$payload" ]]; then
    echo "notify: empty message, nothing sent" >&2
    exit 0
  fi
fi

ts="$(date -u +%Y-%m-%dT%H:%M:%SZ)"

# Read one KEY=value from ~/.hermes/.env without sourcing the file and without
# ever echoing the value to the terminal.
env_value() {
  local key="$1"
  [[ -r "$HERMES_ENV" ]] || return 1
  sed -nE "s/^[[:space:]]*(export[[:space:]]+)?${key}[[:space:]]*=[[:space:]]*//p" "$HERMES_ENV" \
    | tail -n 1 | sed -E "s/[[:space:]]+#.*$//; s/^['\"]//; s/['\"][[:space:]]*$//"
}

send_hermes() {
  command -v hermes >/dev/null 2>&1 || return 1
  if [[ "$mode" == "file" ]]; then
    timeout 120 hermes send --to "$TARGET" --quiet --file "$payload" >/dev/null 2>&1
  else
    timeout 120 hermes send --to "$TARGET" --quiet "$payload" >/dev/null 2>&1
  fi
}

send_botapi() {
  command -v curl >/dev/null 2>&1 || return 1
  (
    token="$(env_value TELEGRAM_BOT_TOKEN)" || exit 1
    [[ -n "$token" ]] || exit 1
    chat_id=""
    if [[ "$TARGET" == telegram:* ]]; then chat_id="${TARGET#telegram:}"; chat_id="${chat_id%%:*}"; fi
    [[ -n "$chat_id" ]] || chat_id="$(env_value TELEGRAM_HOME_CHANNEL)"
    if [[ -z "$chat_id" ]]; then
      allowed="$(env_value TELEGRAM_ALLOWED_USERS)"
      chat_id="${allowed%%,*}"
    fi
    [[ -n "$chat_id" ]] || exit 1
    # The URL (which contains the token) is passed through a curl config on
    # stdin, so it never appears in the process list or in any log.
    if [[ "$mode" == "file" ]]; then
      printf 'url = "https://api.telegram.org/bot%s/sendDocument"\n' "$token" |
        curl -sS --fail --max-time 60 -K - \
          --form-string "chat_id=${chat_id}" \
          -F "document=@${payload}" >/dev/null 2>&1
    elif [[ "$payload" =~ ^MEDIA:([^[:space:]]+)[[:space:]]*(.*)$ ]]; then
      media="${BASH_REMATCH[1]}"; caption="${BASH_REMATCH[2]}"
      [[ -f "$media" ]] || exit 1
      printf 'url = "https://api.telegram.org/bot%s/sendPhoto"\n' "$token" |
        curl -sS --fail --max-time 60 -K - \
          --form-string "chat_id=${chat_id}" \
          --form-string "caption=${caption:0:1000}" \
          -F "photo=@${media}" >/dev/null 2>&1
    else
      printf 'url = "https://api.telegram.org/bot%s/sendMessage"\n' "$token" |
        curl -sS --fail --max-time 60 -K - \
          --data-urlencode "chat_id=${chat_id}" \
          --data-urlencode "text=${payload:0:4000}" >/dev/null 2>&1
    fi
  )
}

result=""
if [[ "${NOTIFY_DRY_RUN:-0}" == "1" ]]; then
  result="dry-run (not sent)"
elif send_hermes; then
  result="delivered via hermes"
elif send_botapi; then
  result="delivered via Bot API fallback (hermes failed)"
else
  result="NOT DELIVERED (hermes and Bot API both failed)"
fi

# Log to PROGRESS.md (create the file if needed).
mkdir -p "$(dirname "$PROGRESS")"
[[ -f "$PROGRESS" ]] || printf '# UzImlo — progress log\n\n' > "$PROGRESS"
{
  printf '\n#### %s · notification · %s\n\n' "$ts" "$result"
  if [[ "$mode" == "file" ]]; then
    printf '> (file sent: `%s`)\n' "${payload#"$REPO_DIR"/}"
  else
    printf '%s\n' "$payload" | sed 's/^/> /'
  fi
} >> "$PROGRESS"

echo "notify: ${result}"
exit 0

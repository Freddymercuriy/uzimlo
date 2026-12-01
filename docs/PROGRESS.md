# UzImlo — progress log

How to resume: read [PLAN.md](PLAN.md) (task checkboxes), the latest entries below, and
[adr/](adr/) for decisions. Then continue with the first open task.
Environment setup on a fresh shell: `. scripts/env.sh` (puts the per-user .NET SDK on PATH).

## Current status

- **Milestone:** M0 Preflight — in progress
- **Repository:** not yet created (planned at M2)
- **Blockers:** none

## Metrics (latest measured)

| Metric | Target | Measured | When |
|---|---|---|---|
| — | — | — | — |

## Log

Newest at the bottom. Notifications sent by `scripts/notify.sh` are appended automatically.

### 2026-12-01 15:15 UTC — M0 started

Environment inventory:

| Item | Found |
|---|---|
| OS | Ubuntu 24.04.4 LTS, Linux 6.17, x86_64, 24 cores, 30 GiB RAM, 1.2 TB free |
| .NET | missing → installed SDK **10.0.404** (runtime 10.0.15, current LTS) to `~/.dotnet` via official `dotnet-install.sh` (no sudo). .NET 11 is STS, so 10 is the right LTS. |
| git | 2.43.0, global identity set (not changed) |
| gh | 2.63.2, logged in, scopes `repo`, `workflow`, `read:org` |
| Python | 3.12.3 (venv available; pipeline deps go in `.venv/`, ignored by git) |
| Hermes | Agent v0.23.5 (2026.9.24), gateway running, platform Telegram, home channel configured |
| Docker | usable (will host Wine + Inno Setup for local installer builds) |
| sudo | needs a password → no system packages installed; no Xvfb/Wine on the host |
| Display | X11 `:1` (owner's desktop) — not used; UI screenshots via Avalonia headless (Skia) |

Hermes channel: `hermes send --list telegram` shows the home channel; test message
"🚀 [UzImlo] Aloqa tekshiruvi: agent ishga tushdi." delivered (exit 0).

### 2026-12-01 15:45 UTC — Hermes INBOX question (section 4.6)

- Asked Hermes once (`hermes -z`, question in `.agent/inbox-question.md`) whether it can append the
  owner's `#uzimlo` Telegram messages to `INBOX.md`. The one-shot ran for 600 s exploring its own
  source with terminal commands and was stopped by the timeout **without an answer**; it changed
  nothing (no file in `~/.hermes` or in the project mentions the tag except its own log).
- A trivial one-shot (`hermes -z "Reply OK"`) answers in ~6 s, so the CLI itself works.
- A narrower retry that would have had Hermes save a standing instruction in its built-in memory
  was **not run**: the local permission policy treats it as changing Hermes configuration, which the
  brief also forbids. Decision: leave forwarding unconfigured; tell the owner in the kickoff message
  that answers can be written to `INBOX.md` directly, or that they can ask Hermes themselves.
- `INBOX.md` created (git-ignored). It is read at every milestone boundary.

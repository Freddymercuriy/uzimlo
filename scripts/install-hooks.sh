#!/usr/bin/env bash
# Install the local git hooks (pre-push secret scan). Hooks are not versioned
# by git, so run this once after cloning.
set -eu
REPO_DIR="$(git rev-parse --show-toplevel)"
hook="$REPO_DIR/.git/hooks/pre-push"
cat > "$hook" <<'EOF'
#!/usr/bin/env bash
exec "$(git rev-parse --show-toplevel)/scripts/secret-scan.sh"
EOF
chmod +x "$hook"
echo "installed: $hook"

#!/usr/bin/env bash
set -euo pipefail

# The devtasks service (deploy/devtasks) to the server: its files copied to <DEPLOY_DIR>/devtasks, which the
# lapin-devtasks container mounts read-only, then the container restarted and its health checked. The tests run first.
#
#   deploy/devtasks/deploy.sh [--dry-run]    copy, restart, check
#   deploy/devtasks/deploy.sh --init         first install: the data folder, devtasks.env with an owner key made ON the
#                                            server, the key copied to ~/.config/lapin-devtasks/key (never printed);
#                                            the compose service is added by hand (docker-compose.example.yml)
#   deploy/devtasks/deploy.sh --new-key <label>      a key for one person: lands in ~/.config/lapin-devtasks/keys/<label>
#   deploy/devtasks/deploy.sh --revoke-key <label>   remove that person's key
#
# The server comes from deploy/devtasks/.env (not committed; see .env.example) or the environment.

HERE="$(cd "$(dirname "$0")" && pwd)"
[[ -f "$HERE/.env" ]] && source "$HERE/.env"
SERVER="${DEPLOY_SERVER:?Set DEPLOY_SERVER (user@host) in deploy/devtasks/.env, see .env.example}"
REMOTE_DIR="${DEPLOY_DIR:-/opt/lapin}"
ENV_FILE="$REMOTE_DIR/devtasks.env"
CONFIG="$HOME/.config/lapin-devtasks"
FILES=(server.mjs store.mjs boards.mjs app.mjs schedule.mjs notify.mjs ui.html)

label_of() { printf '%s' "$1" | tr 'A-Z' 'a-z' | tr -cd 'a-z0-9._-'; }

# Run a snippet on the server with the env file's path and one argument.
remote() { ssh "$SERVER" "ENV_FILE='$ENV_FILE' ARG='${2:-}' bash -s" <<<"$1"; }

case "${1:-}" in
  --init)
    remote '
set -euo pipefail
mkdir -p "$(dirname "$ENV_FILE")/devtasks" "$(dirname "$ENV_FILE")/devtasks-data"
chmod 755 "$(dirname "$ENV_FILE")/devtasks"
umask 077
chown 1000:1000 "$(dirname "$ENV_FILE")/devtasks-data" 2>/dev/null || true
if [ -f "$ENV_FILE" ]; then echo "$ENV_FILE exists: left as it is"; exit 0; fi
{
  echo "DEVTASKS_API_KEY=dtk_$(openssl rand -hex 24)"
  echo "DEVTASKS_API_KEYS="
  echo "TZ=Europe/Bucharest"
  echo "# DEVTASKS_PUBLIC_URL=https://tasks.example"
  echo "# Where blocked / done / reminder events are announced (notify.mjs):"
  echo "# DEVTASKS_NOTIFY_URL=https://ntfy.sh/<secret-topic>"
  echo "# DEVTASKS_NOTIFY_KIND=ntfy"
} > "$ENV_FILE"
echo "created $ENV_FILE"
'
    mkdir -p "$CONFIG"; umask 077
    ssh "$SERVER" "grep '^DEVTASKS_API_KEY=' '$ENV_FILE' | cut -d= -f2-" > "$CONFIG/key"
    chmod 600 "$CONFIG/key"
    echo "Owner key saved to $CONFIG/key. Next: add the service from docker-compose.example.yml to $REMOTE_DIR/docker-compose.yml, then run deploy.sh."
    exit 0 ;;
  --new-key)
    label="$(label_of "${2:?usage: --new-key <label>}")"
    [[ -n "$label" ]] || { echo "empty label" >&2; exit 1; }
    remote '
set -euo pipefail
label="$ARG"
cur=$(grep "^DEVTASKS_API_KEYS=" "$ENV_FILE" | cut -d= -f2- || true)
if echo "$cur" | tr "," "\n" | grep -q "^${label}:"; then echo "key for $label exists: revoke it first" >&2; exit 1; fi
minted="${label}:dtk_$(openssl rand -hex 24)"
new=$([ -n "$cur" ] && echo "${cur},${minted}" || echo "$minted")
grep -v "^DEVTASKS_API_KEYS=" "$ENV_FILE" > "$ENV_FILE.new" || true
echo "DEVTASKS_API_KEYS=${new}" >> "$ENV_FILE.new"
mv "$ENV_FILE.new" "$ENV_FILE"; chmod 600 "$ENV_FILE"
echo "minted key: $label (restart the container to load it)"
' "$label"
    mkdir -p "$CONFIG/keys"; umask 077
    ssh "$SERVER" "grep '^DEVTASKS_API_KEYS=' '$ENV_FILE' | cut -d= -f2- | tr ',' '\n' | grep '^${label}:' | cut -d: -f2-" > "$CONFIG/keys/$label"
    chmod 600 "$CONFIG/keys/$label"
    echo "Key saved to $CONFIG/keys/$label: hand it over on a safe channel, then run deploy.sh to restart."
    exit 0 ;;
  --revoke-key)
    label="$(label_of "${2:?usage: --revoke-key <label>}")"
    remote '
set -euo pipefail
label="$ARG"
cur=$(grep "^DEVTASKS_API_KEYS=" "$ENV_FILE" | cut -d= -f2- || true)
new=$(echo "$cur" | tr "," "\n" | grep -v "^${label}:" | paste -sd, - || true)
grep -v "^DEVTASKS_API_KEYS=" "$ENV_FILE" > "$ENV_FILE.new" || true
echo "DEVTASKS_API_KEYS=${new}" >> "$ENV_FILE.new"
mv "$ENV_FILE.new" "$ENV_FILE"; chmod 600 "$ENV_FILE"
echo "revoked key: $label (restart the container to apply)"
' "$label"
    exit 0 ;;
esac

DRY=0
[[ "${1:-}" == "--dry-run" ]] && DRY=1

for f in server store boards app schedule notify; do node --check "$HERE/$f.mjs"; done
node --test "$HERE/devtasks.test.mjs" >/dev/null || { echo "✗ The devtasks tests fail: nothing deployed."; exit 1; }

if [[ $DRY == 1 ]]; then
  printf 'would copy %s to %s:%s/devtasks/\n' "${FILES[*]}" "$SERVER" "$REMOTE_DIR"
  exit 0
fi
(cd "$HERE" && COPYFILE_DISABLE=1 tar -cf - "${FILES[@]}") | ssh "$SERVER" "mkdir -p '$REMOTE_DIR/devtasks' && tar -xf - --no-same-owner -C '$REMOTE_DIR/devtasks' && find '$REMOTE_DIR/devtasks' -name '._*' -delete && chmod 755 '$REMOTE_DIR/devtasks' && chmod 644 '$REMOTE_DIR/devtasks'/*"
ssh "$SERVER" "cd '$REMOTE_DIR' && docker compose up -d devtasks && docker compose restart devtasks && sleep 2 && docker logs --tail 5 lapin-devtasks && curl -fsS http://127.0.0.1:3003/api/health"
echo
echo "✓ The devtasks service is deployed."

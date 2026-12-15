#!/usr/bin/env bash
set -euo pipefail

UPDATE_JSON_URL="https://raw.githubusercontent.com/Raytolfas/Assets/refs/heads/main/RaytolfasLauncherMC/update.json"

if [ "$(id -u)" -eq 0 ]; then
  INSTALL_DIR="/usr/local/bin"
  APP_DIR="/usr/share/applications"
else
  INSTALL_DIR="${HOME}/.local/bin"
  APP_DIR="${HOME}/.local/share/applications"
fi

BIN_PATH="${INSTALL_DIR}/raytolfas-launcher"
DESKTOP_PATH="${APP_DIR}/raytolfas-launcher.desktop"

download_file() {
  local url="$1"
  local dest="$2"
  if command -v curl >/dev/null 2>&1; then
    curl -fsSL "$url" -o "$dest"
  elif command -v wget >/dev/null 2>&1; then
    wget -qO "$dest" "$url"
  else
    echo "Error: curl or wget is required." >&2
    exit 1
  fi
}

fetch_stdout() {
  local url="$1"
  if command -v curl >/dev/null 2>&1; then
    curl -fsSL "$url"
  elif command -v wget >/dev/null 2>&1; then
    wget -qO- "$url"
  else
    echo "Error: curl or wget is required." >&2
    exit 1
  fi
}

TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

echo "Fetching latest version info..."
JSON_DATA="$(fetch_stdout "$UPDATE_JSON_URL")"

ARCH="$(uname -m)"
if [ "$ARCH" = "aarch64" ] || [ "$ARCH" = "arm64" ]; then
  URL_KEYS="linux_arm64_url linux_url download_url_linux"
else
  URL_KEYS="linux_url download_url_linux"
fi

parse_json_key() {
  local key="$1"
  if command -v python3 >/dev/null 2>&1; then
    python3 -c 'import json,sys; d=json.loads(sys.argv[1]); print(d.get(sys.argv[2],"") or "")' "$JSON_DATA" "$key"
  elif command -v jq >/dev/null 2>&1; then
    printf '%s' "$JSON_DATA" | jq -r --arg k "$key" '.[$k] // empty'
  else
    printf '%s' "$JSON_DATA" | grep -oE "\"${key}\"[[:space:]]*:[[:space:]]*\"[^\"]*\"" | head -n1 | sed -E 's/^"[^"]+"[[:space:]]*:[[:space:]]*"([^"]*)"$/\1/'
  fi
}

VERSION="$(parse_json_key "version")"
DOWNLOAD_URL=""
for k in $URL_KEYS; do
  CANDIDATE="$(parse_json_key "$k")"
  if [ -n "$CANDIDATE" ]; then
    DOWNLOAD_URL="$CANDIDATE"
    break
  fi
done

if [ -z "$DOWNLOAD_URL" ]; then
  echo "Error: could not find Linux download URL in update.json." >&2
  exit 1
fi

echo "Installing Raytolfas Launcher ${VERSION:-latest} (${ARCH})..."
TMP_BIN="${TMP_DIR}/raytolfas-launcher"
download_file "$DOWNLOAD_URL" "$TMP_BIN"
chmod +x "$TMP_BIN"

pkill -f "raytolfas-launcher" >/dev/null 2>&1 || true
pkill -f "RaytolfasLauncher" >/dev/null 2>&1 || true
sleep 1

mkdir -p "$INSTALL_DIR" "$APP_DIR"
mv -f "$TMP_BIN" "$BIN_PATH"
chmod +x "$BIN_PATH"

cat > "$DESKTOP_PATH" <<EOF
[Desktop Entry]
Name=Raytolfas Launcher
Comment=Raytolfas Minecraft Launcher
Exec=${BIN_PATH}
Terminal=false
Type=Application
Categories=Game;
EOF
chmod 644 "$DESKTOP_PATH"

if command -v update-desktop-database >/dev/null 2>&1; then
  update-desktop-database "$APP_DIR" >/dev/null 2>&1 || true
fi

echo "Raytolfas Launcher ${VERSION:-latest} installed to ${BIN_PATH}"

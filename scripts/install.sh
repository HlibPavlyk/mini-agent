#!/usr/bin/env bash
# Installs the .NET 10 SDK and Ollama into the home directory (no sudo needed).
set -euo pipefail

# .NET 10 SDK -> ~/.dotnet
if [ ! -x "$HOME/.dotnet/dotnet" ]; then
  curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
  bash /tmp/dotnet-install.sh --channel 10.0 --install-dir "$HOME/.dotnet"
fi

# zstd (needed to unpack Ollama) -> ~/.local/bin
mkdir -p "$HOME/.local/bin"
if ! command -v zstd >/dev/null && [ ! -x "$HOME/.local/bin/zstd" ]; then
  tmp=$(mktemp -d)
  (cd "$tmp" && apt-get download zstd >/dev/null && dpkg -x zstd_*.deb x)
  cp "$tmp/x/usr/bin/zstd" "$HOME/.local/bin/zstd"
  rm -rf "$tmp"
fi
export PATH="$HOME/.local/bin:$PATH"

# Ollama -> ~/.local/ollama
if [ ! -x "$HOME/.local/ollama/bin/ollama" ]; then
  mkdir -p "$HOME/.local/ollama"
  curl -fL --progress-bar https://ollama.com/download/ollama-linux-amd64.tar.zst \
    | zstd -d | tar -xf - -C "$HOME/.local/ollama"
fi
ln -sf "$HOME/.local/ollama/bin/ollama" "$HOME/.local/bin/ollama"

# PATH in ~/.bashrc (only once)
if ! grep -q "mini-agent PATH" "$HOME/.bashrc"; then
  cat >> "$HOME/.bashrc" <<'EOF'
# mini-agent PATH
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.dotnet:$HOME/.dotnet/tools:$HOME/.local/bin:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
EOF
fi

echo "OK: $("$HOME/.dotnet/dotnet" --version), $("$HOME/.local/bin/ollama" --version 2>&1 | tail -1)"
echo "Next: open a new terminal, run scripts/start-ollama.sh, then 'ollama pull qwen3:4b-instruct' in another one."

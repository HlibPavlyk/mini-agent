#!/usr/bin/env bash
# Restores demo/ to its initial state (with the bug), builds it and warms up the model.
set -euo pipefail
cd "$(dirname "$0")/.."
MODEL="${AGENT_MODEL:-qwen3:4b-instruct}"

rm -rf demo-original/bin demo-original/obj
mkdir -p demo
find demo -mindepth 1 -maxdepth 1 ! -name bin ! -name obj -exec rm -rf {} +
cp -r demo-original/. demo/
# Touch the sources so .NET always rebuilds them.
find demo -path demo/bin -prune -o -path demo/obj -prune -o -type f -exec touch {} +

result=$(cd demo && dotnet test --nologo 2>&1 || true)
if [[ "$result" == *"Failed!"* ]]; then
  echo "✓ demo/ reset: tests fail, the bug is in place"
else
  echo "✗ demo/ reset, but the tests do not fail - something is wrong"; exit 1
fi

# Load the model into GPU memory in advance so the first step does not wait.
curl -sf localhost:11434/api/generate -d "{\"model\":\"$MODEL\",\"keep_alive\":\"60m\"}" >/dev/null \
  && echo "✓ model $MODEL is warmed up" \
  || echo "✗ Ollama is not responding: run scripts/start-ollama.sh in another terminal"

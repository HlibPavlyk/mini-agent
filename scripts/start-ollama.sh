#!/usr/bin/env bash
# Starts the Ollama server with settings for a 6 GB GPU. Keep this terminal open.
export OLLAMA_CONTEXT_LENGTH=16384   # the default context window is too small for an agent
export OLLAMA_FLASH_ATTENTION=1      # saves GPU memory
export OLLAMA_KV_CACHE_TYPE=q8_0     # halves the memory used by the context
export OLLAMA_KEEP_ALIVE=60m         # keep the model loaded between steps
exec "$HOME/.local/bin/ollama" serve

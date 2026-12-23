# Mini Agent

A small coding agent in the spirit of Claude Code, written in C# (.NET 10). It runs a local model (qwen3 4B through Ollama) and fixes a bug in a sample project on its own: it runs the tests, reads the code, edits the file and checks the result.

It was built for a university talk "How an AI agent works" (in Ukrainian). Slides: **[slides.pdf](slides.pdf)**.

## How it works

A language model can only read text and write text. The program around it does everything else: it tells the model which tools exist, runs the tool the model asks for, and sends the result back. Repeat that in a loop and you get an agent.

```
        your task
            │
            ▼
   ┌─────────────────┐   tool call    ┌───────────────────┐
   │  model (qwen3)  │ ─────────────► │ program runs it   │
   │ reads the whole │                │ bash, edit_file,  │
   │     history     │ ◄───────────── │ skill, subagent   │
   └─────────────────┘     result     └───────────────────┘
            │ answers with plain text
            ▼
   Stop hook: are the tests green? ── no ──► back into the loop
            │ yes
            ▼
          done
```

| Part | What it does | Code |
|---|---|---|
| Agent loop | Sends the whole history to the model, runs the tools it asks for, appends the results and repeats (15 steps max) | `Agent.RunLoopAsync` |
| Tools | `bash`, `edit_file`, `skill`, `subagent` | `Tools.cs`, `Agent.cs` |
| Permissions | Asks before every command or edit: `y`/Enter = yes, `n` = no, `a` = yes to everything | `Tools.Allowed` |
| Project rules | `AGENT.md` (like `CLAUDE.md`) is always part of the system prompt | `Skills.BuildSystemPrompt` |
| Skills | Only the name and description are in the prompt; the model loads the full text when it needs it | `Skills.cs` |
| Subagent | The same loop with an empty history, without `edit_file` and told not to modify files; only its final answer comes back | `Agent.RunSubagentAsync` |
| Stop hook | Before the agent may finish, `stop.sh` runs the tests; if they fail, the output goes back to the model | `StopHook.cs` |
| Memory | Just the list of messages: `/history` shows it, `/clear` empties it, `/compact` replaces it with a summary | `Agent.History` |
| Chat log | Every request to the model and every response, in full, in `logs/chat-*.md` | `ChatLog.cs` |

## Results

The sample bug: `ApplyDiscount` computes `price * (100 + percent) / 100` instead of `100 - percent`, so 2 of 4 tests fail.

- **5 of 5** automated runs fixed it (tests green, test file untouched): 23–30 s and 9–12 model calls per run on a laptop with an RTX 4050 (6 GB), WSL2, plugged in. On battery the GPU slows down and a run takes several times longer. The earlier single-file version from the talk passed 8 of 8 runs.
- The small model makes mistakes on almost every run, and the program catches them:
  - it invents code that is not in the file → `edit_file` answers "Fragment not found", and the model reads the file;
  - it says "fixed" without changing anything → the Stop hook runs the tests and sends it back to work.
- In an earlier series one run out of five failed: the subagent suggested a wrong formula and the agent kept claiming success. The hook blocked it 12 times until the step limit, so the agent never reported a false success.
- A harder variant (the upper bound of `percent` changed from 100 to 10000) was never solved (0 of 4): the model has to read a test and draw a conclusion from it. The loop does not make the model smarter.

Sample run (shortened; the hook lines are printed before the model's text that triggered them):

```
> The tests are failing. Ask a subagent to find the cause, then fix it.
▶ subagent: Find the cause of the failing tests in PriceCalculator.cs
   │ ▶ skill: run-tests
   │ ▶ bash: dotnet test --nologo 2>&1 | grep -E "Failed |Expected|Actual|Passed!|Failed!|error"
   │   Failed Shop.PriceCalculatorTests.TenPercentOff_100_Is_90 [9 ms]
   │   Expected: 90
   │   Actual:   110
   │ ✔ The tests fail in PriceCalculator.cs due to incorrect logic in the discount calculations. ...
⚑ Stop hook: checking whether the task is really done…
⚑ Tests are still failing: → the agent keeps working
The failing tests were caused by incorrect discount calculations ... I updated the discount logic to correctly compute these reductions.
▶ edit_file: PriceCalculator.cs: "return price - (price * discountPercent / 100); ..." → ...
  Fragment not found. Read the file (cat) and copy the fragment exactly.
▶ bash: cat PriceCalculator.cs
I misread the code. ... The fix: change `price * (100 + percent) / 100` to `price * (100 - percent) / 100`. ...
▶ edit_file: PriceCalculator.cs: "return price * (100 + percent) / 100;" → "return price * (100 - percent) / 100;"
  File PriceCalculator.cs updated.
⚑ Stop hook: checking whether the task is really done…
✔ The failing tests were caused by a logical error in the discount calculation: the code was adding the discount percentage instead of subtracting it. ...
steps: 9 · time: 23s
```

## Quick start

Ubuntu/Debian on x86_64, or WSL2 with Ubuntu:

```bash
scripts/install.sh                   # .NET 10 SDK and Ollama into your home directory, no sudo; then open a new terminal
scripts/start-ollama.sh              # terminal 1, keep it open
ollama pull qwen3:4b-instruct        # terminal 2, once
scripts/reset-demo.sh                # copies demo-original/ to demo/ (with the bug) and warms up the model
dotnet run --project src/MiniAgent
```

Then type: `The tests are failing. Ask a subagent to find the cause, then fix it.`

Run `scripts/reset-demo.sh` again to bring the bug back. Settings: `AGENT_MODEL` (default `qwen3:4b-instruct`), `AGENT_DIR` (default `demo`).

## Project structure

```
├─ src/MiniAgent/
│  ├─ Program.cs       console loop and commands
│  ├─ Agent.cs         agent loop, subagent, /clear, /compact
│  ├─ Tools.cs         bash, edit_file, skill, permissions
│  ├─ Skills.cs        skills and the system prompt
│  ├─ StopHook.cs      Stop hook
│  ├─ ChatLog.cs       chat log
│  └─ ConsoleUi.cs     console output
├─ demo-original/      sample project with the bug
│  ├─ AGENT.md                        project rules
│  ├─ .agent/skills/run-tests/SKILL.md
│  └─ .agent/hooks/stop.sh
├─ scripts/            install.sh, start-ollama.sh, reset-demo.sh
└─ slides.pdf          slides from the talk (Ukrainian)
```

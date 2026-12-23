using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;
using OllamaSharp;

namespace MiniAgent;

sealed class Agent
{
    private const int MainAgentMaxSteps = 15;
    private const int SubagentMaxSteps = 10;
    private const string SubagentIndent = "   │ ";
    private const string SubagentRules =
        "\nYou are a research subagent. Do NOT modify files. First run the tests and read the code, " +
        "and only then answer in 1-3 sentences: what you found, in which file and line, and how to fix it.";
    private const string CompactRequest =
        "Summarize the whole conversation above in 3-5 bullet points: what the task was, " +
        "what was found, what was changed. Do not call tools.";

    private readonly OllamaApiClient _ollama;
    private readonly IChatClient _chat;
    private readonly Tools _tools;
    private readonly Skills _skills;
    private readonly StopHook _stopHook;
    private readonly ChatLog _log;
    private readonly AITool[] _mainTools;

    public Agent(OllamaApiClient ollama, Tools tools, Skills skills, StopHook stopHook, ChatLog log)
    {
        _ollama = ollama;
        _chat = ollama;
        _tools = tools;
        _skills = skills;
        _stopHook = stopHook;
        _log = log;

        var subagentTool = AIFunctionFactory.Create(
            ([Description("What exactly to find out")] string task) => RunSubagentAsync(task),
            "subagent", "Delegate research to a subagent with a clean memory. Returns only its conclusion.");
        _mainTools = [tools.BashTool, tools.EditFileTool, tools.SkillTool, subagentTool];

        History = [new ChatMessage(ChatRole.System, skills.BuildSystemPrompt())];
    }

    // The agent's whole memory: the list of messages that is sent to the model on every step.
    public List<ChatMessage> History { get; }

    public int Steps { get; private set; }

    public async Task RunAsync(string input)
    {
        History.Add(new ChatMessage(ChatRole.User, input));
        Steps = 0;
        var timer = Stopwatch.StartNew();
        try
        {
            await RunLoopAsync(History, _mainTools, "", MainAgentMaxSteps);
        }
        catch (Exception e)
        {
            ConsoleUi.Print($"Model error: {e.Message}", ConsoleColor.Red);
        }
        ConsoleUi.Print($"steps: {Steps} · time: {timer.Elapsed.TotalSeconds:0}s", ConsoleColor.DarkGray);
    }

    // The model answers; if it asks for tools, run them, add the results to the history and ask again.
    // A plain text answer ends the loop, but only if the Stop hook agrees that the task is done.
    public async Task<string> RunLoopAsync(List<ChatMessage> history, AITool[] tools, string indent, int maxSteps)
    {
        var options = new ChatOptions { Tools = tools };
        for (var step = 1; step <= maxSteps; step++)
        {
            var response = await ThinkAsync(history, options, indent);
            history.AddMessages(response);

            var calls = response.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>().ToList();
            if (calls.Count == 0)
            {
                var hookMessage = indent == "" ? _stopHook.Check() : null;
                if (hookMessage is null)
                {
                    ConsoleUi.Say(indent, "✔ " + response.Text, ConsoleColor.Green);
                    return response.Text;
                }
                ConsoleUi.Say(indent, response.Text, ConsoleColor.White);
                history.Add(new ChatMessage(ChatRole.User, hookMessage));
                continue;
            }

            ConsoleUi.Say(indent, response.Text, ConsoleColor.White);
            foreach (var call in calls)
            {
                var result = await ExecuteAsync(call, tools, indent);
                history.Add(new ChatMessage(ChatRole.Tool, [new FunctionResultContent(call.CallId, result)]));
            }
        }
        ConsoleUi.Say(indent, $"⏹ Stopped: reached the limit of {maxSteps} steps.", ConsoleColor.Red);
        return "Stopped: step limit reached.";
    }

    // A subagent is the same loop with its own empty history and read-only tools.
    // Only its final answer gets back into the main agent's history.
    public async Task<string> RunSubagentAsync(string task)
    {
        List<ChatMessage> history =
        [
            new(ChatRole.System, _skills.BuildSystemPrompt() + SubagentRules),
            new(ChatRole.User, task),
        ];
        var answer = await RunLoopAsync(history, [_tools.BashTool, _tools.SkillTool], SubagentIndent, SubagentMaxSteps);
        _tools.Indent = "";
        return answer;
    }

    public void Clear()
    {
        History.RemoveRange(1, History.Count - 1);
        _log.MarkLogged(History, 1);
        _log.Write("\n---\n## /clear: memory cleared, only the system prompt is left\n");
    }

    public async Task<string> CompactAsync()
    {
        var request = History.Append(new ChatMessage(ChatRole.User, CompactRequest)).ToList();
        _log.MarkLogged(request, History.Count);
        var summary = (await ThinkAsync(request, new ChatOptions(), "")).Text;

        History.RemoveRange(1, History.Count - 1);
        History.Add(new ChatMessage(ChatRole.User, "Summary of the previous conversation:\n" + summary));
        _log.MarkLogged(History, 1);
        _log.Write("\n---\n## /compact: history replaced with a summary (the model gets it with the next request)\n");
        return summary;
    }

    private async Task<string> ExecuteAsync(FunctionCallContent call, AITool[] tools, string indent)
    {
        _tools.Indent = indent;
        var args = call.Arguments ?? new Dictionary<string, object?>();
        string Arg(string key) => args.TryGetValue(key, out var value) ? value?.ToString() ?? "" : "";
        var shown = call.Name == "edit_file"
            ? $"{Arg("path")}: \"{Arg("oldText")}\" → \"{Arg("newText")}\""
            : string.Join(" ", args.Values);
        ConsoleUi.Print($"{indent}▶ {call.Name}: {shown}", ConsoleColor.Yellow);

        var tool = tools.OfType<AIFunction>().FirstOrDefault(t => t.Name == call.Name);
        if (tool is null) return $"Error: there is no tool '{call.Name}'.";
        try
        {
            var raw = await tool.InvokeAsync(new AIFunctionArguments(args));
            var text = raw is JsonElement { ValueKind: JsonValueKind.String } json ? json.GetString()! : raw?.ToString() ?? "";
            if (call.Name is "bash" or "edit_file") ConsoleUi.Preview(indent, text);
            if (call.Name == "skill") ConsoleUi.Print($"{indent}  (loaded {text.Split('\n').Length} lines of instructions)", ConsoleColor.DarkGray);
            return text;
        }
        catch (Exception e)
        {
            return $"Error running {call.Name}: {e.Message}";
        }
    }

    private async Task<ChatResponse> ThinkAsync(List<ChatMessage> messages, ChatOptions options, string indent)
    {
        Steps++;
        var timer = Stopwatch.StartNew();
        _log.LogRequest(messages, Steps, indent);

        var task = _chat.GetResponseAsync(messages, options);
        if (!Console.IsOutputRedirected)
        {
            while (!task.IsCompleted)
            {
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.Write($"\r{indent}● {_ollama.SelectedModel} is thinking… {timer.Elapsed.TotalSeconds:0}s ");
                Console.ResetColor();
                await Task.WhenAny(task, Task.Delay(250));
            }
            Console.Write("\r" + new string(' ', 60) + "\r");
        }

        var response = await task;
        _log.LogResponse(messages, response, timer.Elapsed.TotalSeconds, indent);
        return response;
    }
}

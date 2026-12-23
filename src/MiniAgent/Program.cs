using Microsoft.Extensions.AI;
using MiniAgent;
using OllamaSharp;

const string Help = "Commands: /history  /clear  /compact  /model <name>  /exit";

var modelName = Environment.GetEnvironmentVariable("AGENT_MODEL") ?? "qwen3:4b-instruct";
var workDir = Path.GetFullPath(Environment.GetEnvironmentVariable("AGENT_DIR") ?? "demo");
if (!Directory.Exists(workDir))
{
    ConsoleUi.Print($"Project directory not found: {workDir}. Run scripts/reset-demo.sh from the repository root first.",
        ConsoleColor.Red);
    return 1;
}

var ollama = new OllamaApiClient(
    new HttpClient { BaseAddress = new Uri("http://localhost:11434"), Timeout = TimeSpan.FromMinutes(5) },
    modelName);
var log = new ChatLog(modelName);
var skills = new Skills(workDir);
var agent = new Agent(ollama, new Tools(workDir, skills), skills, new StopHook(workDir), log);

ConsoleUi.Print($"Mini agent · model: {modelName} · project: {workDir}", ConsoleColor.Cyan);
ConsoleUi.Print(Help, ConsoleColor.DarkGray);
ConsoleUi.Print($"Chat log (every request and response): {Path.GetRelativePath(Environment.CurrentDirectory, log.FilePath)}",
    ConsoleColor.DarkGray);

while (true)
{
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.Write("\n> ");
    Console.ResetColor();

    var input = Console.ReadLine()?.Trim();
    if (input is null || input == "/exit") break;
    if (input == "") continue;

    if (input.StartsWith('/'))
        await RunCommandAsync(input);
    else
        await agent.RunAsync(input);
}
return 0;

async Task RunCommandAsync(string input)
{
    var parts = input.Split(' ', 2);
    var command = parts[0];
    var argument = parts.ElementAtOrDefault(1)?.Trim();

    switch (command)
    {
        case "/history":
            PrintHistory();
            break;
        case "/clear":
            agent.Clear();
            ConsoleUi.Print("Memory cleared: only the system prompt is left.", ConsoleColor.Cyan);
            break;
        case "/compact":
            var before = agent.History.Count;
            try
            {
                var summary = await agent.CompactAsync();
                ConsoleUi.Print($"Compacted: {before} messages → {agent.History.Count}", ConsoleColor.Cyan);
                ConsoleUi.Say("", summary, ConsoleColor.White);
            }
            catch (Exception e)
            {
                ConsoleUi.Print($"Model error: {e.Message}", ConsoleColor.Red);
            }
            break;
        case "/model" when !string.IsNullOrEmpty(argument):
            ollama.SelectedModel = argument;
            ConsoleUi.Print($"Model: {argument}. The agent stays the same.", ConsoleColor.Cyan);
            break;
        default:
            ConsoleUi.Print(Help, ConsoleColor.DarkGray);
            break;
    }
}

void PrintHistory()
{
    var history = agent.History;
    ConsoleUi.Print($"Agent memory is a list of {history.Count} messages:", ConsoleColor.Cyan);
    for (var i = 0; i < history.Count; i++)
    {
        foreach (var content in history[i].Contents)
        {
            var line = content switch
            {
                TextContent text when text.Text.Trim() != "" => ConsoleUi.Short(text.Text),
                FunctionCallContent call => ConsoleUi.Short($"→ {call.Name}({string.Join(", ",
                    (call.Arguments ?? new Dictionary<string, object?>()).Select(arg => $"{arg.Key}: \"{arg.Value}\""))})"),
                FunctionResultContent result => $"← {ConsoleUi.Short(result.Result?.ToString() ?? "")}",
                _ => null,
            };
            if (line is null) continue;

            var role = history[i].Role.Value;
            var color = role switch
            {
                "system" => ConsoleColor.DarkGray,
                "user" => ConsoleColor.Cyan,
                "tool" => ConsoleColor.Gray,
                _ => ConsoleColor.Yellow,
            };
            ConsoleUi.Print($"[{i,2}] {role,-9} {line}", color);
        }
    }
}

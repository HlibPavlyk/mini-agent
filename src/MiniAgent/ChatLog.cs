using System.Text;
using Microsoft.Extensions.AI;

namespace MiniAgent;

// Writes every request to the model and every response, in full, to logs/chat-<time>.md.
sealed class ChatLog
{
    // How many messages of each list are already in the log, so a request only logs what is new.
    private readonly Dictionary<List<ChatMessage>, int> _logged = new();

    public ChatLog(string modelName)
    {
        FilePath = Path.GetFullPath(Path.Combine("logs", $"chat-{DateTime.Now:yyyyMMdd-HHmmss}.md"));
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, $"# Chat log · {modelName} · {DateTime.Now:yyyy-MM-dd HH:mm}\n");
    }

    public string FilePath { get; }

    public void Write(string text) => File.AppendAllText(FilePath, text);

    public void LogRequest(List<ChatMessage> messages, int step, string indent)
    {
        var from = Math.Min(_logged.GetValueOrDefault(messages), messages.Count);
        Write($"\n---\n## {Who(indent)}request #{step}: the whole list was sent, {messages.Count} messages\n" +
              "_New since the previous request:_\n" + ToMarkdown(messages.Skip(from), indent));
    }

    public void LogResponse(List<ChatMessage> messages, ChatResponse response, double seconds, string indent)
    {
        Write($"\n## {Who(indent)}model response ({seconds:0.0} s)\n" + ToMarkdown(response.Messages, indent));
        // The agent loop appends the response to the list right after this call.
        MarkLogged(messages, messages.Count + response.Messages.Count);
    }

    public void MarkLogged(List<ChatMessage> messages, int count) => _logged[messages] = count;

    private static string Who(string indent) => indent == "" ? "" : "subagent · ";

    private static string ToMarkdown(IEnumerable<ChatMessage> messages, string indent)
    {
        var markdown = new StringBuilder();
        foreach (var message in messages)
        {
            markdown.Append($"\n### {Who(indent)}{message.Role}\n");
            foreach (var content in message.Contents)
                markdown.Append(content switch
                {
                    TextContent text => text.Text + "\n",
                    FunctionCallContent call => $"→ call **{call.Name}**\n" + string.Concat(
                        (call.Arguments ?? new Dictionary<string, object?>())
                            .Select(arg => $"{arg.Key}:\n```\n{arg.Value}\n```\n")),
                    FunctionResultContent result => $"```\n{result.Result}\n```\n",
                    _ => "",
                });
        }
        return markdown.ToString();
    }
}

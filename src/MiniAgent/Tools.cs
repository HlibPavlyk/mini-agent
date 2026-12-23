using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.AI;

namespace MiniAgent;

sealed class Tools
{
    private const int MaxOutput = 2000;   // characters of command output the model gets to see
    private const string Denied = "The user denied this action. Do not repeat it; suggest another approach.";

    private readonly string _workDir;

    public Tools(string workDir, Skills skills)
    {
        _workDir = workDir;

        BashTool = AIFunctionFactory.Create(
            ([Description("Bash command")] string command) => RunBash(command),
            "bash", "Run a bash command in the project directory and return its output.");

        EditFileTool = AIFunctionFactory.Create(
            ([Description("File path")] string path,
             [Description("Exact fragment to replace")] string oldText,
             [Description("New fragment")] string newText) => EditFile(path, oldText, newText),
            "edit_file", "Replace an exact text fragment in a file with new text.");

        SkillTool = AIFunctionFactory.Create(
            ([Description("Skill name")] string name) => skills.Load(name),
            "skill", "Load the full instructions of a skill by name.");
    }

    public AIFunction BashTool { get; }
    public AIFunction EditFileTool { get; }
    public AIFunction SkillTool { get; }

    public bool AutoApprove { get; private set; }
    public string Indent { get; set; } = "";

    public string RunBash(string command)
    {
        if (!Allowed()) return Denied;

        var startInfo = new ProcessStartInfo("bash", ["-c", command])
        {
            WorkingDirectory = _workDir,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(startInfo)!;
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromSeconds(120)))
        {
            process.Kill(entireProcessTree: true);
            return "Command stopped: 120 s timeout.";
        }
        var output = (stdout.Result + stderr.Result).Trim();
        return Truncate(output) + $"\n[exit code: {process.ExitCode}]";
    }

    public string EditFile(string path, string oldText, string newText)
    {
        if (!Allowed()) return Denied;

        var fullPath = Path.GetFullPath(Path.Combine(_workDir, path));
        if (!File.Exists(fullPath)) return $"File {path} does not exist.";

        var text = File.ReadAllText(fullPath);
        var at = oldText == "" ? -1 : text.IndexOf(oldText, StringComparison.Ordinal);
        if (at >= 0)
        {
            if (text.IndexOf(oldText, at + 1, StringComparison.Ordinal) >= 0)
                return "The fragment occurs more than once; use a longer one.";
            File.WriteAllText(fullPath, text[..at] + newText + text[(at + oldText.Length)..]);
            return $"File {path} updated.";
        }

        // Small models often get the indentation wrong, so also match the same lines ignoring leading/trailing spaces.
        var lines = text.Split('\n').ToList();
        var wanted = oldText.Trim('\n').Split('\n');
        for (var i = 0; i + wanted.Length <= lines.Count; i++)
        {
            if (!wanted.Select((line, k) => lines[i + k].Trim() == line.Trim()).All(match => match)) continue;

            var realIndent = LeadingSpaces(lines[i]);
            var modelIndent = LeadingSpaces(wanted[0]);
            var replacement = newText.Trim('\n').Split('\n').Select(line =>
                line.Trim() == "" ? "" : realIndent + (line.StartsWith(modelIndent) ? line[modelIndent.Length..] : line.TrimStart()));
            lines.RemoveRange(i, wanted.Length);
            lines.InsertRange(i, replacement);
            File.WriteAllText(fullPath, string.Join('\n', lines));
            return $"File {path} updated.";
        }
        return "Fragment not found. Read the file (cat) and copy the fragment exactly.";
    }

    // The user decides what the agent may do: y (or Enter) = yes, n = no, a = yes to everything from now on.
    private bool Allowed()
    {
        if (AutoApprove) return true;

        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.Write($"{Indent}  Allow? [y/n/a] ");
        Console.ResetColor();
        var answer = Console.ReadLine()?.Trim().ToLowerInvariant();
        if (answer == "a") AutoApprove = true;
        return answer is "a" or "y" or "";
    }

    private static string LeadingSpaces(string line) => line[..(line.Length - line.TrimStart().Length)];

    private static string Truncate(string text) => text.Length <= MaxOutput
        ? text
        : text[..(MaxOutput / 2)] + $"\n…[{text.Length - MaxOutput} characters cut]…\n" + text[^(MaxOutput / 2)..];
}

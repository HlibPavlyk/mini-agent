using System.Text;

namespace MiniAgent;

record Skill(string Name, string Description, string Body);

// Skills live in .agent/skills/*/SKILL.md. Only their names and descriptions go into the system prompt;
// the model loads the full text with the skill tool when it needs it.
sealed class Skills(string workDir)
{
    private const string BasePrompt = """
        You are a coding agent working in a Linux project directory.
        - Act, don't describe: to find something out or change something, call a tool right away.
        - Never guess file contents: read them (cat). Change files ONLY with the edit_file tool.
        - Reply with text and no tool calls ONLY when the task is fully done and verified.
        - Final answer: 1-2 sentences on what was wrong and what you changed.
        """;

    public IReadOnlyList<Skill> All()
    {
        var dir = Path.Combine(workDir, ".agent", "skills");
        if (!Directory.Exists(dir)) return [];

        var skills = new List<Skill>();
        foreach (var file in Directory.GetFiles(dir, "SKILL.md", SearchOption.AllDirectories))
        {
            var parts = File.ReadAllText(file).Split("---", 3, StringSplitOptions.TrimEntries);
            if (parts.Length < 3) continue;
            skills.Add(new Skill(Field(parts[1], "name"), Field(parts[1], "description"), parts[2]));
        }
        return skills;
    }

    public string Load(string name) =>
        All().FirstOrDefault(s => s.Name == name)?.Body
        ?? $"Skill '{name}' not found. Available: {string.Join(", ", All().Select(s => s.Name))}";

    public string BuildSystemPrompt()
    {
        var prompt = new StringBuilder(BasePrompt);

        var agentMd = Path.Combine(workDir, "AGENT.md");
        if (File.Exists(agentMd))
            prompt.Append("\n\n# Project rules (AGENT.md)\n").Append(File.ReadAllText(agentMd));

        var skills = All();
        if (skills.Count > 0)
        {
            prompt.Append("\n\n# Skills (load them with the skill tool when needed)\n");
            foreach (var skill in skills)
                prompt.Append($"- {skill.Name}: {skill.Description}\n");
        }
        return prompt.ToString();
    }

    private static string Field(string header, string key) =>
        header.Split('\n').FirstOrDefault(line => line.StartsWith(key + ":"))?[(key.Length + 1)..].Trim() ?? "";
}

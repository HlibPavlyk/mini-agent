namespace MiniAgent;

static class ConsoleUi
{
    public static void Print(string text, ConsoleColor color)
    {
        Console.ForegroundColor = color;
        Console.WriteLine(text);
        Console.ResetColor();
    }

    public static void Say(string indent, string text, ConsoleColor color)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        foreach (var line in text.Trim().Split('\n'))
            Print(indent + line, color);
    }

    public static void Preview(string indent, string text)
    {
        var lines = text.Split('\n');
        foreach (var line in lines.Take(6))
            Print($"{indent}  {line}", ConsoleColor.DarkGray);
        if (lines.Length > 6)
            Print($"{indent}  … {lines.Length - 6} more lines", ConsoleColor.DarkGray);
    }

    public static string Short(string text)
    {
        text = text.Trim().Replace("\n", " ⏎ ");
        return text.Length <= 100 ? text : text[..100] + "…";
    }
}

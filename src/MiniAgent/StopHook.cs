using System.Diagnostics;

namespace MiniAgent;

// Runs .agent/hooks/stop.sh before the agent is allowed to finish (like the Stop hook in Claude Code).
// Exit code 0 means the task is done; otherwise the script output is sent back to the model.
sealed class StopHook(string workDir)
{
    public string? Check()
    {
        var script = Path.Combine(workDir, ".agent", "hooks", "stop.sh");
        if (!File.Exists(script)) return null;

        ConsoleUi.Print("⚑ Stop hook: checking whether the task is really done…", ConsoleColor.Magenta);
        var startInfo = new ProcessStartInfo("bash", [script])
        {
            WorkingDirectory = workDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(startInfo)!;
        var output = (process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd()).Trim();
        process.WaitForExit();
        if (process.ExitCode == 0) return null;

        ConsoleUi.Print("⚑ " + output.Split('\n')[0] + " → the agent keeps working", ConsoleColor.Red);
        return $"[Stop hook] The task is NOT done yet:\n{output}\nKeep working with tools until the check passes.";
    }
}

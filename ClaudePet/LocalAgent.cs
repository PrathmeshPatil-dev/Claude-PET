using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudePet;

// The local agent ("agent <task>"): agent.py in Settings.AgentFolder, a local Ollama model that
// drives the PC. The pet runs it once per task, hidden, and says its steps and its answer.
// Unlike every other command, the task is not limited to the pet's own actions: the agent runs
// PowerShell, the browser, the mouse and keyboard without asking.
public static class LocalAgent
{
    public const string Script = "agent.py";

    // `uv run agent.py -- <task>`: "--" keeps a task starting with "-" from being read as an option,
    // and the argument list needs no quoting. Unbuffered UTF-8 output, so each step arrives as it happens.
    public static ProcessStartInfo StartInfo(string folder, string task)
    {
        var info = new ProcessStartInfo("uv")
        {
            WorkingDirectory = folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in new[] { "run", "--quiet", Script, "--", task })
            info.ArgumentList.Add(a);
        info.Environment["PYTHONUNBUFFERED"] = "1";
        info.Environment["PYTHONIOENCODING"] = "utf-8";
        return info;
    }

    // One line of the agent's output, as agent.py prints it: a step ("  [3] shell {...}": Tool is
    // "shell"), the start of its answer ("agent> ..."), or anything else (an error message).
    public sealed record Line(string? Tool, string? Answer, string Text);

    private static readonly Regex Step = new(@"^\s*\[\d+\]\s+(?<tool>\w+)", RegexOptions.Compiled);
    private const string AnswerMark = "agent> ";

    public static Line Parse(string line)
    {
        var step = Step.Match(line);
        if (step.Success)
            return new(step.Groups["tool"].Value, null, line.Trim());
        return line.StartsWith(AnswerMark, StringComparison.Ordinal)
            ? new(null, line[AnswerMark.Length..], line)
            : new(null, null, line);
    }
}

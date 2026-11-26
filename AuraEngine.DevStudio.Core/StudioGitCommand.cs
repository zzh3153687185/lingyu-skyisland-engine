using System.Diagnostics;
using System.Text;

namespace AuraEngine.DevStudio.Core;

/// <summary>Bounded, separate Git output channels for worktree identity checks.</summary>
public static class StudioGitCommand
{
    private const int MaxChars = 1024 * 1024;

    public static async Task<string> RunAsync(string directory, string[] args)
    {
        using var process = new Process { StartInfo = new ProcessStartInfo("git") {
            WorkingDirectory = directory, UseShellExecute = false, RedirectStandardOutput = true,
            RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8, CreateNoWindow = true } };
        foreach (var arg in args) process.StartInfo.ArgumentList.Add(arg);
        process.Start();
        var output = ReadBoundedAsync(process.StandardOutput);
        var error = ReadBoundedAsync(process.StandardError);
        await Task.WhenAll(output, error, process.WaitForExitAsync());
        var stdout = await output;
        var stderr = await error;
        if (stdout.Overflow || stderr.Overflow) throw new InvalidDataException("Git 输出超过安全检查上限。");
        if (process.ExitCode != 0) throw new InvalidOperationException($"Git 退出码 {process.ExitCode}: {stderr.Text}");
        // Preserve NUL-delimited path records byte-for-character; warnings stay on stderr.
        return stdout.Text;
    }

    private static async Task<(string Text, bool Overflow)> ReadBoundedAsync(StreamReader reader)
    {
        var text = new StringBuilder();
        var buffer = new char[4096];
        var overflow = false;
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory())) > 0)
        {
            var retained = Math.Min(count, MaxChars - text.Length);
            if (retained > 0) text.Append(buffer, 0, retained);
            if (retained != count) overflow = true;
        }
        return (text.ToString(), overflow);
    }
}

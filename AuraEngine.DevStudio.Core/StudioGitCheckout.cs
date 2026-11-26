namespace AuraEngine.DevStudio.Core;

/// <summary>Fail closed before using a worktree generated from a Git ref.</summary>
public static class StudioGitCheckout
{
    public static async Task ValidateAsync(string repositoryRoot, string checkout, string expectedCommit,
        Func<string, string[], Task<string>> git)
    {
        if (expectedCommit.Length != 40 || !expectedCommit.All(char.IsAsciiHexDigit))
            throw new InvalidDataException("期望的 Git 提交无效。");
        try
        {
            var root = CanonicalDirectory(repositoryRoot);
            var target = CanonicalDirectory(checkout);
            // Git searches parent directories, so each queried directory must itself be a worktree root.
            var rootTop = CanonicalDirectory((await git(repositoryRoot, ["rev-parse", "--path-format=absolute", "--show-toplevel"])).Trim());
            var targetTop = CanonicalDirectory((await git(checkout, ["rev-parse", "--path-format=absolute", "--show-toplevel"])).Trim());
            if (!Same(root, rootTop) || !Same(target, targetTop))
                throw new InvalidDataException("目录不是工作树根目录。");
            var rootCommon = CanonicalDirectory((await git(repositoryRoot, ["rev-parse", "--path-format=absolute", "--git-common-dir"])).Trim());
            var targetCommon = CanonicalDirectory((await git(checkout, ["rev-parse", "--path-format=absolute", "--git-common-dir"])).Trim());
            if (!Same(rootCommon, targetCommon)) throw new InvalidDataException("工作树属于其他仓库。");

            // NUL-delimited paths avoid Git quoting, whitespace and newline ambiguities.
            var worktrees = await git(repositoryRoot, ["worktree", "list", "--porcelain", "-z"]);
            if (worktrees.Length >= 1024 * 1024) throw new InvalidDataException("工作树列表过长，无法安全核验。");
            var registered = worktrees.Split('\0').Where(s => s.StartsWith("worktree ", StringComparison.Ordinal))
                .Select(s => s["worktree ".Length..]);
            if (!registered.Any(path => Directory.Exists(path) && Same(target, CanonicalDirectory(path))))
                throw new InvalidDataException("目录未注册为此仓库的工作树。");

            var head = (await git(checkout, ["rev-parse", "--verify", "HEAD^{commit}"])).Trim();
            if (!string.Equals(head, expectedCommit, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("工作树的 HEAD 与所选提交不一致。");
            // Git status may hide edits to assume-unchanged/skip-worktree entries.
            var index = await git(checkout, ["ls-files", "-v", "-z"]);
            if (index.Length >= 1024 * 1024) throw new InvalidDataException("索引列表过长，无法安全核验。");
            if (index.Split('\0').Any(item => item.Length >= 2 && (char.IsLower(item[0]) || item[0] == 'S')))
                throw new InvalidDataException("工作树索引包含隐藏改动的标记，无法确认干净状态。");
            var status = await git(checkout, ["status", "--porcelain=v1", "--untracked-files=all", "--ignore-submodules=none"]);
            if (!string.IsNullOrWhiteSpace(status))
                throw new InvalidDataException("工作树有已跟踪或未跟踪的改动。");
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            throw new InvalidDataException($"自动检出的版本目录未通过身份或干净状态检查，已停止；请保留并检查目录：{checkout}。{error.Message}", error);
        }
    }

    private static bool Same(string left, string right) => string.Equals(left, right,
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    // Resolve each ancestor, including junctions; reject unresolved/cyclic links rather than guessing.
    private static string CanonicalDirectory(string path)
    {
        var full = Path.GetFullPath(path);
        for (var count = 0; count < 64; count++)
        {
            var root = Path.GetPathRoot(full) ?? throw new IOException("路径缺少根目录。");
            var parts = full[root.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
            var current = root;
            var restarted = false;
            for (var index = 0; index < parts.Length; index++)
            {
                current = Path.Combine(current, parts[index]);
                var item = new DirectoryInfo(current);
                if (!item.Exists) throw new DirectoryNotFoundException(current);
                if (item.LinkTarget is null) continue;
                var resolved = item.ResolveLinkTarget(true) ?? throw new IOException("无法解析目录链接。 ");
                var tail = parts.Skip(index + 1).ToArray();
                full = Path.GetFullPath(tail.Length == 0 ? resolved.FullName : Path.Combine([resolved.FullName, .. tail]));
                restarted = true;
                break;
            }
            if (!restarted) return Path.TrimEndingDirectorySeparator(current);
        }
        throw new IOException("目录链接层数过多或形成循环。");
    }
}

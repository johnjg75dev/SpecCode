using System.Text.RegularExpressions;

namespace SpecCode.Util.IO;

public sealed record GlobOptions(string? Cwd = null, bool Absolute = false, bool IncludeDirectories = false, bool Dot = false, bool FollowSymlinks = false, IReadOnlyList<string>? Ignore = null);

/// <summary>Small dependency-free glob engine for *, ?, and **. Brace/extglob parity and full npm glob semantics are not implemented.</summary>
public static class Glob
{
    public static Task<IReadOnlyList<string>> ScanAsync(string pattern, GlobOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new GlobOptions();
        var cwd = Path.GetFullPath(options.Cwd ?? Environment.CurrentDirectory);
        var regex = Compile(pattern);
        var ignored = (options.Ignore ?? []).Select(Compile).ToArray();
        var results = new List<string>();
        var pending = new Stack<string>();
        pending.Push(cwd);
        while (pending.TryPop(out var directory))
        {
            cancellationToken.ThrowIfCancellationRequested();
            IEnumerable<string> entries;
            try { entries = Directory.EnumerateFileSystemEntries(directory).ToArray(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            foreach (var entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var relative = Path.GetRelativePath(cwd, entry).Replace('\\', '/');
                var isDirectory = FileSystem.IsDirectory(entry);
                if ((!options.Dot && Path.GetFileName(entry).StartsWith(".", StringComparison.Ordinal)) || ignored.Any(x => x.IsMatch(relative)))
                    continue;
                if (regex.IsMatch(relative) && (options.IncludeDirectories || !isDirectory))
                    results.Add(options.Absolute ? Path.GetFullPath(entry) : relative);
                if (isDirectory && (options.FollowSymlinks || !IsLink(entry))) pending.Push(entry);
            }
        }
        results.Sort(StringComparer.Ordinal);
        return Task.FromResult<IReadOnlyList<string>>(results);
    }

    public static bool Match(string pattern, string path, bool dot = true) => Compile(pattern).IsMatch(path.Replace('\\', '/')) &&
        (dot || !path.Replace('\\', '/').Split('/').Any(segment => segment.StartsWith(".", StringComparison.Ordinal) && !pattern.Contains(".*", StringComparison.Ordinal)));

    private static Regex Compile(string pattern)
    {
        var p = pattern.Replace('\\', '/');
        var output = new System.Text.StringBuilder("^");
        for (var i = 0; i < p.Length; i++)
        {
            if (p[i] == '{')
            {
                var close = p.IndexOf('}', i + 1);
                if (close > i)
                {
                    var alternatives = p[(i + 1)..close].Split(',');
                    if (alternatives.Length > 1)
                    {
                        output.Append("(?:").Append(string.Join("|", alternatives.Select(CompileFragment))).Append(')');
                        i = close;
                        continue;
                    }
                }
            }
            AppendGlobToken(output, p, ref i);
        }
        output.Append('$');
        return new Regex(output.ToString(), RegexOptions.CultureInvariant | RegexOptions.Compiled);
    }

    private static string CompileFragment(string fragment)
    {
        var output = new System.Text.StringBuilder();
        for (var i = 0; i < fragment.Length; i++) AppendGlobToken(output, fragment, ref i);
        return output.ToString();
    }

    private static void AppendGlobToken(System.Text.StringBuilder output, string pattern, ref int index)
    {
        if (pattern[index] == '*' && index + 1 < pattern.Length && pattern[index + 1] == '*')
        {
            index++;
            if (index + 1 < pattern.Length && pattern[index + 1] == '/') { index++; output.Append("(?:.*/)?"); }
            else output.Append(".*");
        }
        else if (pattern[index] == '*') output.Append("[^/]*");
        else if (pattern[index] == '?') output.Append("[^/]");
        else output.Append(Regex.Escape(pattern[index].ToString()));
    }

    private static bool IsLink(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
}

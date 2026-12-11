using System.Text.Json;

namespace SpecCode.Util.IO;

public sealed class FileSystemOperationException(string method, Exception cause)
    : IOException($"Filesystem operation failed: {method}: {cause.Message}", cause)
{
    public string Method { get; } = method;
}

public sealed record FindUpOptions(IReadOnlyList<string> Targets, string Start, string? Stop = null, bool FirstOnly = false, FindUpType? Type = null);
public enum FindUpType { File, Directory }

/// <summary>Dependency-free subset of packages/util/src/fs-util.ts. Glob syntax is intentionally limited and documented by the Glob type.</summary>
public static class FileSystem
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    public static readonly IReadOnlyList<string> IgnoredDirectories = ["node_modules", ".git", ".venv", "venv", "__pycache__"];
    public static IReadOnlyList<string> IgnoreGlobs => [.. IgnoredDirectories, $"**/{{{string.Join(",", IgnoredDirectories)}}}/**"];

    public static bool IsAccessDenied(Exception error)
    {
        Exception? current = error;
        for (var depth = 0; current is not null && depth < 6; depth++, current = current.InnerException)
        {
            if (current is UnauthorizedAccessException) return true;
            if (current.Data["code"] is string code && (code.Equals("EPERM", StringComparison.OrdinalIgnoreCase) || code.Equals("EACCES", StringComparison.OrdinalIgnoreCase))) return true;
        }
        return false;
    }

    public static string MimeType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".txt" => "text/plain", ".html" or ".htm" => "text/html", ".css" => "text/css", ".csv" => "text/csv",
        ".js" or ".mjs" => "text/javascript", ".json" or ".map" => "application/json", ".pdf" => "application/pdf",
        ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".gif" => "image/gif", ".svg" => "image/svg+xml",
        ".webp" => "image/webp", ".ico" => "image/x-icon", ".wasm" => "application/wasm", ".xml" => "application/xml",
        ".zip" => "application/zip", ".gz" => "application/gzip", ".mp3" => "audio/mpeg", ".mp4" => "video/mp4",
        ".md" => "text/markdown", _ => "application/octet-stream"
    };

    public static string NormalizePath(string path)
    {
        if (!OperatingSystem.IsWindows()) return path;
        var full = Path.GetFullPath(WindowsPath(path));
        return ResolveExistingLink(full) ?? full;
    }

    public static string ResolvePath(string path)
    {
        var full = Path.GetFullPath(WindowsPath(path));
        return ResolveExistingLink(full) ?? full;
    }

    public static string WindowsPath(string path)
    {
        if (!OperatingSystem.IsWindows()) return path;
        var replacements = new (string Pattern, string Replacement)[]
        {
            ("^/([a-zA-Z]):(?:[\\\\/]|$)", "$1:/"), ("^/([a-zA-Z])(?:/|$)", "$1:/"),
            ("^/cygdrive/([a-zA-Z])(?:/|$)", "$1:/"), ("^/mnt/([a-zA-Z])(?:/|$)", "$1:/")
        };
        foreach (var (pattern, replacement) in replacements)
            if (System.Text.RegularExpressions.Regex.IsMatch(path, pattern)) return System.Text.RegularExpressions.Regex.Replace(path, pattern, replacement).Replace('\\', '/');
        return path;
    }

    public static bool Contains(string parent, string child)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(parent), Path.GetFullPath(child));
        return relative == "." || (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
    }

    public static bool Overlaps(string a, string b) => Contains(a, b) || Contains(b, a);

    public static Task<IReadOnlyList<string>> ScanAsync(string pattern, GlobOptions? options = null, CancellationToken cancellationToken = default) => Glob.ScanAsync(pattern, options, cancellationToken);
    public static bool GlobMatch(string pattern, string path, bool dot = true) => Glob.Match(pattern, path, dot);

    public static async Task<IReadOnlyList<string>> GlobUpAsync(string pattern, string start, string? stop = null, CancellationToken cancellationToken = default)
    {
        var output = new List<string>();
        var current = Path.GetFullPath(start);
        var stopPath = stop is null ? null : Path.GetFullPath(stop);
        while (true)
        {
            try { output.AddRange(await Glob.ScanAsync(pattern, new GlobOptions(Cwd: current, Absolute: true, Dot: true, IncludeDirectories: false), cancellationToken).ConfigureAwait(false)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            if (stopPath is not null && SamePath(stopPath, current)) break;
            var parent = Path.GetDirectoryName(current);
            if (parent is null || SamePath(parent, current)) break;
            current = parent;
        }
        return output;
    }

    private static string? ResolveExistingLink(string fullPath)
    {
        try
        {
            var root = Path.GetPathRoot(fullPath);
            if (string.IsNullOrEmpty(root)) return null;
            var current = root;
            var parts = fullPath[root.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
            for (var index = 0; index < parts.Length; index++)
            {
                current = Path.Combine(current, parts[index]);
                FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
                if (!info.Exists)
                {
                    var remaining = parts[(index + 1)..];
                    return remaining.Length == 0 ? Path.GetFullPath(current) : Path.GetFullPath(Path.Combine(current, Path.Combine(remaining)));
                }
                if ((info.Attributes & FileAttributes.ReparsePoint) == 0) continue;
                var target = info.ResolveLinkTarget(returnFinalTarget: true);
                if (target is not null) current = target.FullName;
            }
            return Path.GetFullPath(current);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException or ArgumentException) { return null; }
    }


    public static bool ExistsSafe(string path)
    {
        try { return File.Exists(path) || Directory.Exists(path); }
        catch (Exception ex) when (IsExpectedFileError(ex)) { return false; }
    }

    public static bool IsDirectory(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.Directory) != 0; }
        catch (Exception ex) when (IsExpectedFileError(ex)) { return false; }
    }

    public static bool IsFile(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.Directory) == 0; }
        catch (Exception ex) when (IsExpectedFileError(ex)) { return false; }
    }

    public static async Task<string?> ReadTextSafeAsync(string path, CancellationToken cancellationToken = default)
    {
        try { return await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    public static async Task<JsonDocument> ReadJsonAsync(string path, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, FileOptions.Asynchronous | FileOptions.SequentialScan);
            return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        { throw new FileSystemOperationException("readJson", ex); }
    }

    public static async Task WriteJsonAsync<T>(string path, T value, int? mode = null, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 8192, FileOptions.Asynchronous);
            await JsonSerializer.SerializeAsync(stream, value, JsonOptions, cancellationToken).ConfigureAwait(false);
            if (mode.HasValue && !OperatingSystem.IsWindows()) File.SetUnixFileMode(path, (UnixFileMode)mode.Value);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { throw new FileSystemOperationException("writeJson", ex); }
    }

    public static void EnsureDirectory(string path) => Directory.CreateDirectory(path);

    public static async Task WriteWithDirectoriesAsync(string path, ReadOnlyMemory<byte> content, int? mode = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var parent = Path.GetDirectoryName(Path.GetFullPath(path));
            if (parent is not null) Directory.CreateDirectory(parent);
            await File.WriteAllBytesAsync(path, content.ToArray(), cancellationToken).ConfigureAwait(false);
            if (mode.HasValue && !OperatingSystem.IsWindows()) File.SetUnixFileMode(path, (UnixFileMode)mode.Value);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { throw new FileSystemOperationException("writeWithDirs", ex); }
    }

    public static async Task WriteWithDirectoriesAsync(string path, string content, int? mode = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var parent = Path.GetDirectoryName(Path.GetFullPath(path));
            if (parent is not null) Directory.CreateDirectory(parent);
            await File.WriteAllTextAsync(path, content, cancellationToken).ConfigureAwait(false);
            if (mode.HasValue && !OperatingSystem.IsWindows()) File.SetUnixFileMode(path, (UnixFileMode)mode.Value);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { throw new FileSystemOperationException("writeWithDirs", ex); }
    }

    public static IReadOnlyList<string> Up(FindUpOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var results = new List<string>();
        var current = Path.GetFullPath(options.Start);
        var stop = options.Stop is null ? null : Path.GetFullPath(options.Stop);
        while (true)
        {
            foreach (var target in options.Targets)
            {
                var candidate = Path.Combine(current, target);
                var found = options.Type switch
                {
                    FindUpType.File => IsFile(candidate),
                    FindUpType.Directory => IsDirectory(candidate),
                    _ => ExistsSafe(candidate)
                };
                if (!found) continue;
                results.Add(candidate);
                if (options.FirstOnly) return results;
            }
            if (stop is not null && SamePath(stop, current)) break;
            var parent = Path.GetDirectoryName(current);
            if (parent is null || SamePath(parent, current)) break;
            current = parent;
        }
        return results;
    }

    public static IReadOnlyList<string> FindUp(string target, string start, string? stop = null) =>
        Up(new FindUpOptions([target], start, stop));

    private static bool SamePath(string a, string b) => string.Equals(Path.TrimEndingDirectorySeparator(a), Path.TrimEndingDirectorySeparator(b), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    private static bool IsExpectedFileError(Exception ex) => ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;
}

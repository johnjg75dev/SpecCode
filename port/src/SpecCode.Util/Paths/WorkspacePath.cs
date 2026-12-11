using System.Text;
using System.Text.RegularExpressions;

namespace SpecCode.Util.Paths;

public readonly record struct LineRange(int Start, int End);
public sealed record ParsedPathLine(string Path, LineRange? Selection);
public sealed record MachinePath(string Machine, string Path);

/// <summary>Cross-platform path string helpers ported from packages/util/src/path.ts.</summary>
public static partial class WorkspacePath
{
    private const int MaxLineNumber = 1_000_000;
    private static readonly Regex MachineName = new("^[a-z][a-z0-9-]{1,62}$", RegexOptions.CultureInvariant);
    private static readonly Regex WorkspaceId = new("^wrk_[A-Za-z0-9_-]+$", RegexOptions.CultureInvariant);
    private static readonly Regex LineHash = new("^#L(\\d+)(?:C\\d+)?(?:-L?(\\d+)(?:C\\d+)?)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex LineHashSuffix = new("^(.*?)#L(\\d+)(?:C\\d+)?(?:-L?(\\d+)(?:C\\d+)?)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex LineColonSuffix = new("^(.*?):(\\d+)(?::\\d+)?(?:-(\\d+)(?::\\d+)?)?:?$", RegexOptions.CultureInvariant);

    public static string Filename(string? path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        var trimmed = path.TrimEnd('/', '\\');
        var i = Math.Max(trimmed.LastIndexOf('/'), trimmed.LastIndexOf('\\'));
        return trimmed[(i + 1)..];
    }

    public static string Directory(string? path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        var trimmed = path.TrimEnd('/', '\\');
        var i = Math.Max(trimmed.LastIndexOf('/'), trimmed.LastIndexOf('\\'));
        return trimmed[..(i + 1)].Replace('\\', '/') + (i < 0 ? "/" : "");
    }

    public static string FilenameTruncated(string? path, int maxLength = 20)
    {
        var name = Filename(path);
        if (name.Length <= maxLength) return name;
        if (maxLength <= 0) return "";
        var dot = name.LastIndexOf('.');
        var ext = dot <= 0 ? "" : name[dot..];
        var available = maxLength - ext.Length - 1;
        return available <= 0 ? name[..Math.Max(0, maxLength - 1)] + "…" : name[..available] + "…" + ext;
    }

    public static string TruncateMiddle(string text, int maxLength = 20)
    {
        if (maxLength <= 0) return "";
        if (text.Length <= maxLength) return text;
        var available = maxLength - 1;
        var start = (available + 1) / 2;
        var end = available / 2;
        return text[..start] + "…" + (end <= 0 ? "" : text[^end..]);
    }

    public static string ComparablePath(string path)
    {
        var windows = path.Length > 1 && path[1] == ':' || path.StartsWith("\\\\", StringComparison.Ordinal);
        var value = windows ? path.Replace('\\', '/') : path;
        var trimmed = value.TrimEnd('/');
        if (trimmed.Length == 0 && value.StartsWith('/')) return "/";
        if (trimmed.Length == 2 && char.IsAsciiLetter(trimmed[0]) && trimmed[1] == ':') return trimmed + "/";
        return trimmed;
    }

    public static string ComparablePathKey(string path)
    {
        var key = ComparablePath(path);
        return Regex.IsMatch(key, "^[a-z]:/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) || key.StartsWith("//", StringComparison.Ordinal)
            ? key.ToLowerInvariant() : key;
    }

    public static bool ContainsDirectory(string parent, string child)
    {
        var root = ComparablePathKey(parent);
        var target = ComparablePathKey(child);
        return target == root || target.StartsWith(root.EndsWith('/') ? root : root + "/", StringComparison.Ordinal);
    }

    public static bool SameDirectory(string a, string b) => ContainsDirectory(a, b) && ContainsDirectory(b, a);

    public static MachinePath? ParseMachinePath(string text)
    {
        var colon = text.IndexOf(':');
        if (colon <= 1) return null;
        var machine = text[..colon];
        var path = text[(colon + 1)..];
        if (machine == "local" || Regex.IsMatch(path, "^[\\\\/]{2}")) return null;
        var valid = WorkspaceId.IsMatch(machine)
            ? Regex.IsMatch(path, "^(?:/|~(?:$|/))")
            : MachineName.IsMatch(machine) && Regex.IsMatch(path, "^(?:/|~(?:$|[\\\\/])|[A-Za-z]:[\\\\/])");
        return valid ? new MachinePath(machine, path) : null;
    }

    public static bool IsMachinePath(string text) => ParseMachinePath(text) is not null;

    public static string? MachineFileUrl(string server, string text, string action = "read")
    {
        var parsed = ParseMachinePath(text);
        if (parsed is null) return null;
        var path = Regex.IsMatch(parsed.Path, "^(?:[A-Za-z]:|~\\\\)") ? parsed.Path.Replace('\\', '/') : parsed.Path;
        var query = Uri.EscapeDataString(parsed.Machine + ":" + path)
            .Replace("%20", "+", StringComparison.Ordinal)
            .Replace("~", "%7E", StringComparison.Ordinal)
            .Replace("%2A", "*", StringComparison.OrdinalIgnoreCase);
        return server.TrimEnd('/') + "/api/experimental/machine/file/" + action + "?path=" + query;
    }

    public static string EncodeFilePath(string filepath)
    {
        var normalized = filepath.Replace('\\', '/');
        var rooted = Regex.IsMatch(normalized, "^[A-Za-z]:") ? "/" + normalized : normalized;
        var segments = rooted.Split('/');
        for (var i = 0; i < segments.Length; i++)
        {
            if (i == 1 && Regex.IsMatch(segments[i], "^[A-Za-z]:$")) continue;
            segments[i] = EncodeURIComponent(segments[i]);
        }
        return string.Join('/', segments);
    }

    public static bool IsLineRangeHash(string hash) => LineHash.IsMatch(hash);

    public static ParsedPathLine ParsePathLineSuffix(string input)
    {
        var match = LineHashSuffix.Match(input);
        if (match.Success) return new(match.Groups[1].Value, Range(match.Groups[2].Value, match.Groups[3].Value));
        match = LineColonSuffix.Match(input);
        if (match.Success && !Regex.IsMatch(match.Groups[1].Value, "^[a-z]:?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return new(match.Groups[1].Value, Range(match.Groups[2].Value, match.Groups[3].Value));
        return new(input, null);
    }

    private static LineRange? Range(string firstText, string secondText)
    {
        if (!int.TryParse(firstText, out var first) || first < 1 || first > MaxLineNumber) return null;
        var second = string.IsNullOrEmpty(secondText) ? first : int.TryParse(secondText, out var parsed) ? parsed : 0;
        if (second < 1 || second > MaxLineNumber) return null;
        return new(Math.Min(first, second), Math.Max(first, second));
    }

    private static string EncodeURIComponent(string value)
    {
        var encoded = Uri.EscapeDataString(value);
        return encoded.Replace("!", "%21").Replace("'", "%27").Replace("(", "%28").Replace(")", "%29").Replace("*", "%2A");
    }
}

namespace SpecCode.Core;

public enum ToolDecision { Allow, Deny, Ask }

public interface IToolAuthorizer
{
    ValueTask<ToolDecision> AuthorizeAsync(string toolName, IReadOnlyDictionary<string, string> input, CancellationToken cancellationToken = default);
}

/// <summary>Conservative policy: explicitly approved tools are allowed; all others require confirmation.</summary>
public sealed class ToolPermissionPolicy(IReadOnlySet<string> allowedTools) : IToolAuthorizer
{
    public ValueTask<ToolDecision> AuthorizeAsync(string toolName, IReadOnlyDictionary<string, string> input, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(allowedTools.Contains(toolName) ? ToolDecision.Allow : ToolDecision.Ask);
    }
}

public static class WorkspacePath
{
    /// <summary>Resolve a relative path lexically beneath a workspace; filesystem access must additionally account for symlinks.</summary>
    public static string Resolve(string workspace, string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspace);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        if (Path.IsPathRooted(relativePath)) throw new UnauthorizedAccessException("Absolute paths are not allowed.");

        var root = Path.GetFullPath(workspace);
        var candidate = Path.GetFullPath(Path.Combine(root, relativePath));
        var prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        if (!candidate.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
            && !string.Equals(candidate, root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new UnauthorizedAccessException("Path resolves outside the workspace.");
        return candidate;
    }
}

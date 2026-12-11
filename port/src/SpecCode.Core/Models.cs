namespace SpecCode.Core;

/// <summary>A conversation owned by the local SpecCode runtime.</summary>
public sealed record Conversation(string Id, DateTimeOffset CreatedAt, IReadOnlyList<ConversationMessage> Messages);

public sealed record ConversationMessage(string Role, string Content, DateTimeOffset CreatedAt);

public sealed record AgentDefinition(string Name, string Description, string Model, IReadOnlyList<string> Tools);

public sealed record ProviderModel(string ProviderId, string ModelId, string DisplayName, int? ContextWindow = null);

public sealed record ToolDefinition(string Name, string Description, IReadOnlyDictionary<string, string> InputSchema);

public sealed record ToolResult(bool IsError, string Content)
{
    public static ToolResult Success(string content) => new(false, content);
    public static ToolResult Failure(string message) => new(true, message);
}

namespace SpecCode.Core;

public interface IModelProvider
{
    string Id { get; }
    IAsyncEnumerable<ModelEvent> StreamAsync(ModelRequest request, CancellationToken cancellationToken = default);
}

public interface ITool
{
    ToolDefinition Definition { get; }
    ValueTask<ToolResult> ExecuteAsync(IReadOnlyDictionary<string, string> input, CancellationToken cancellationToken = default);
}

public interface IConversationStore
{
    ValueTask<Conversation?> GetAsync(string id, CancellationToken cancellationToken = default);
    ValueTask SaveAsync(Conversation conversation, CancellationToken cancellationToken = default);
}

public sealed record ModelRequest(string Model, string SystemPrompt, IReadOnlyList<ConversationMessage> Messages);

public abstract record ModelEvent
{
    private ModelEvent() { }
    public sealed record TextDelta(string Text) : ModelEvent;
    public sealed record ToolCall(string Id, string Name, IReadOnlyDictionary<string, string> Input) : ModelEvent;
    public sealed record Completed(string? StopReason) : ModelEvent;
}

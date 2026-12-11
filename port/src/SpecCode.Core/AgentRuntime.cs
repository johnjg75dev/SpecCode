namespace SpecCode.Core;

/// <summary>Coordinates a model turn and explicitly bounds tool execution.</summary>
public sealed class AgentRuntime(IModelProvider provider, IReadOnlyDictionary<string, ITool> tools, int maxToolRounds = 8)
{
    public async IAsyncEnumerable<ModelEvent> RunAsync(
        ModelRequest initialRequest,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(initialRequest);
        if (maxToolRounds < 1) throw new InvalidOperationException("Maximum tool rounds must be positive.");

        var messages = initialRequest.Messages.ToList();
        for (var round = 0; round < maxToolRounds; round++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var calls = new List<ModelEvent.ToolCall>();
            await foreach (var item in provider.StreamAsync(initialRequest with { Messages = messages }, cancellationToken).ConfigureAwait(false))
            {
                if (item is ModelEvent.ToolCall call) calls.Add(call);
                yield return item;
            }

            if (calls.Count == 0) yield break;
            foreach (var call in calls)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!tools.TryGetValue(call.Name, out var tool))
                {
                    messages.Add(new ConversationMessage("tool", $"Unknown tool: {call.Name}", DateTimeOffset.UtcNow));
                    continue;
                }

                ToolResult result;
                try { result = await tool.ExecuteAsync(call.Input, cancellationToken).ConfigureAwait(false); }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch (Exception ex) { result = ToolResult.Failure($"Tool failed: {ex.Message}"); }
                messages.Add(new ConversationMessage("tool", result.Content, DateTimeOffset.UtcNow));
            }
        }

        yield return new ModelEvent.Completed("tool_round_limit");
    }
}

using System.Collections.Concurrent;
using System.Text.Json;

namespace SpecCode.Core;

/// <summary>Small dependency-free local store. Writes are atomic so interrupted runs do not corrupt history.</summary>
public sealed class JsonConversationStore : IConversationStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string _directory;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);

    public JsonConversationStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = Path.GetFullPath(directory);
    }

    public async ValueTask<Conversation?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        ValidateId(id);
        var path = PathFor(id);
        if (!File.Exists(path)) return null;
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 16 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return await JsonSerializer.DeserializeAsync<Conversation>(stream, JsonOptions, cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask SaveAsync(Conversation conversation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(conversation);
        ValidateId(conversation.Id);
        Directory.CreateDirectory(_directory);
        var gate = _locks.GetOrAdd(conversation.Id, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        var temporary = Path.Combine(_directory, $".{conversation.Id}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 16 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, conversation, JsonOptions, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            File.Move(temporary, PathFor(conversation.Id), overwrite: true);
        }
        finally
        {
            gate.Release();
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (IOException) { /* Best-effort cleanup; a later maintenance pass can remove stale temp files. */ }
        }
    }

    private string PathFor(string id) => Path.Combine(_directory, $"{id}.json");

    private static void ValidateId(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (id.Length > 128 || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
            throw new ArgumentException("Conversation IDs may contain only ASCII letters, digits, hyphens, and underscores.", nameof(id));
    }
}

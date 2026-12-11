using System.Collections.Frozen;
using SpecCode.Schema.Identifiers;

namespace SpecCode.Schema.Events;

public enum EventDurability { Ephemeral, Durable }

public sealed record DurableEnvelope(string AggregateId, long Sequence, int Version)
{
    public void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(AggregateId);
        if (Sequence < 0) throw new ArgumentOutOfRangeException(nameof(Sequence));
        if (Version < 1) throw new ArgumentOutOfRangeException(nameof(Version));
    }
}

public sealed record EventDefinition<TData>(
    string Type,
    EventDurability Durability,
    Func<TData, bool> ValidateData,
    int? Version = null,
    string? Aggregate = null,
    string? Identifier = null)
{
    public EventDefinition<TData> Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Type);
        ArgumentNullException.ThrowIfNull(ValidateData);
        if (Durability == EventDurability.Durable)
        {
            if (Version is null or < 1) throw new ArgumentOutOfRangeException(nameof(Version), "Durable event versions must be positive.");
            ArgumentException.ThrowIfNullOrWhiteSpace(Aggregate);
        }
        else if (Version is not null || Aggregate is not null)
            throw new ArgumentException("Ephemeral event definitions cannot declare durable version or aggregate metadata.");
        return this;
    }

    public EventPayload<TData> Create(TData data, IReadOnlyDictionary<string, object?>? metadata = null, DurableEnvelope? durable = null, long? createdMilliseconds = null)
    {
        Validate();
        if (!ValidateData(data)) throw new ArgumentException($"Data does not satisfy event schema '{Identifier ?? Type}'.", nameof(data));
        if (Durability == EventDurability.Durable)
        {
            if (durable is null) throw new ArgumentNullException(nameof(durable), "Durable event payload requires its durable envelope.");
            durable.Validate();
            if (durable.Version != Version) throw new ArgumentException("Envelope version does not match event definition.", nameof(durable));
        }
        else if (durable is not null) throw new ArgumentException("Ephemeral events cannot have a durable envelope.", nameof(durable));
        var created = createdMilliseconds ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return new EventPayload<TData>("evt_" + IdentifierGenerator.Ascending(), Type, created, data,
            metadata?.ToFrozenDictionary(StringComparer.Ordinal), durable);
    }
}

public sealed record EventPayload<TData>(string Id, string Type, long Created, TData Data,
    IReadOnlyDictionary<string, object?>? Metadata = null, DurableEnvelope? Durable = null);

public static class EventDefinition
{
    public static EventDefinition<TData> Ephemeral<TData>(string type, Func<TData, bool> validateData, string? identifier = null) =>
        new EventDefinition<TData>(type, EventDurability.Ephemeral, validateData, Identifier: identifier).Validate();

    public static EventDefinition<TData> Durable<TData>(string type, int version, string aggregate, Func<TData, bool> validateData, string? identifier = null) =>
        new EventDefinition<TData>(type, EventDurability.Durable, validateData, version, aggregate, identifier).Validate();
}

public static class EventRegistry
{
    public static IReadOnlyDictionary<string, EventDefinition<T>> Latest<T>(IEnumerable<EventDefinition<T>> definitions)
    {
        var result = new Dictionary<string, EventDefinition<T>>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            definition.Validate();
            if (!result.TryGetValue(definition.Type, out var existing))
            {
                result.Add(definition.Type, definition);
                continue;
            }
            if (definition.Durability == EventDurability.Durable && existing.Durability == EventDurability.Durable && definition.Version != existing.Version)
            {
                if (definition.Version.GetValueOrDefault() > existing.Version.GetValueOrDefault()) result[definition.Type] = definition;
                continue;
            }
            if (!ReferenceEquals(definition, existing)) throw new InvalidOperationException($"Duplicate latest event definition for {definition.Type}.");
        }
        return result.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public static IReadOnlyDictionary<string, EventDefinition<T>> Durable<T>(IEnumerable<EventDefinition<T>> definitions)
    {
        var result = new Dictionary<string, EventDefinition<T>>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            definition.Validate();
            if (definition.Durability != EventDurability.Durable) continue;
            var key = $"{definition.Type}.{definition.Version}";
            if (!result.TryAdd(key, definition)) throw new InvalidOperationException($"Duplicate durable event definition for {key}.");
        }
        return result.ToFrozenDictionary(StringComparer.Ordinal);
    }
}

internal static class IdentifierGenerator
{
    public static string Ascending() => Identifier.Ascending();
}

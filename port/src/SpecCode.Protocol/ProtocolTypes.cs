using System.Text.Json.Serialization;

namespace SpecCode.Protocol;

/// <summary>Stable, transport-neutral envelope for local and remote API messages.</summary>
public sealed record ApiEnvelope<T>(string Id, string Type, T Payload, DateTimeOffset Timestamp);

public sealed record HealthResponse(string Status, string Version);

[JsonSerializable(typeof(ApiEnvelope<HealthResponse>))]
[JsonSerializable(typeof(HealthResponse))]
internal partial class ProtocolJsonContext : JsonSerializerContext { }

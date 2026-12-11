using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpecCode.Schema.LLM;

[JsonConverter(typeof(FinishReasonJsonConverter))]
public enum FinishReason
{
    Stop,
    Length,
    ToolCalls,
    ContentFilter,
    Error,
    Unknown
}

public sealed class FinishReasonJsonConverter : JsonConverter<FinishReason>
{
    public override FinishReason Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetString() switch
    {
        "stop" => FinishReason.Stop,
        "length" => FinishReason.Length,
        "tool-calls" => FinishReason.ToolCalls,
        "content-filter" => FinishReason.ContentFilter,
        "error" => FinishReason.Error,
        "unknown" => FinishReason.Unknown,
        var value => throw new JsonException($"Unsupported finish reason '{value}'.")
    };

    public override void Write(Utf8JsonWriter writer, FinishReason value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value switch
        {
            FinishReason.Stop => "stop",
            FinishReason.Length => "length",
            FinishReason.ToolCalls => "tool-calls",
            FinishReason.ContentFilter => "content-filter",
            FinishReason.Error => "error",
            FinishReason.Unknown => "unknown",
            _ => throw new JsonException($"Unsupported finish reason '{value}'.")
        });
}

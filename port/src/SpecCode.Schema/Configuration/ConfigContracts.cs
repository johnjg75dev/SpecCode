using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpecCode.Schema.Configuration;

/// <summary>Forward-compatible common subset of the public configuration document schema.</summary>
public sealed record ConfigInfo
{
    [JsonPropertyName("$schema")] public string? Schema { get; init; }
    public string? Shell { get; init; }
    public string? Model { get; init; }
    [JsonPropertyName("default_agent")] public string? DefaultAgent { get; init; }
    public string? Update { get; init; }
    public string? Share { get; init; }
    public string? Username { get; init; }
    public string? Timezone { get; init; }
    public bool? Automations { get; init; }
    public bool? Snapshots { get; init; }
    public string[]? Skills { get; init; }
    public string[]? Instructions { get; init; }
    public JsonElement? Permissions { get; init; }
    public Dictionary<string, JsonElement>? Providers { get; init; }
    public Dictionary<string, JsonElement>? Agents { get; init; }
    public Dictionary<string, JsonElement>? Commands { get; init; }
    public JsonElement? Experimental { get; init; }

    public void Validate()
    {
        if (Update is not null && Update is not ("disable" or "notify" or "auto"))
            throw new JsonException("update must be one of: disable, notify, auto.");
        if (Share is not null && Share is not ("manual" or "auto" or "disabled"))
            throw new JsonException("share must be one of: manual, auto, disabled.");
        ValidateNoNullOrWhiteSpace(Skills, "skills");
        ValidateNoNullOrWhiteSpace(Instructions, "instructions");
    }

    private static void ValidateNoNullOrWhiteSpace(IEnumerable<string>? values, string name)
    {
        if (values?.Any(string.IsNullOrWhiteSpace) == true) throw new JsonException($"{name} entries must not be empty.");
    }
}

public sealed record ConfigEntry(string Type, string? Path = null, ConfigInfo? Info = null)
{
    public void Validate()
    {
        switch (Type)
        {
            case "document":
                if (Info is null) throw new JsonException("A document entry requires info.");
                Info.Validate();
                break;
            case "directory":
                if (string.IsNullOrWhiteSpace(Path)) throw new JsonException("A directory entry requires an absolute path.");
                if (!System.IO.Path.IsPathFullyQualified(Path)) throw new JsonException("A directory entry path must be absolute.");
                if (Info is not null) throw new JsonException("A directory entry cannot contain document info.");
                break;
            default:
                throw new JsonException($"Unsupported config entry type '{Type}'.");
        }
    }
}

public static class ConfigSchema
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip
    };

    public static ConfigInfo ParseInfo(ReadOnlySpan<byte> json)
    {
        var value = JsonSerializer.Deserialize<ConfigInfo>(json, JsonOptions) ?? throw new JsonException("Config document was null.");
        value.Validate();
        return value;
    }

    public static ConfigEntry ParseEntry(ReadOnlySpan<byte> json)
    {
        var value = JsonSerializer.Deserialize<ConfigEntry>(json, JsonOptions) ?? throw new JsonException("Config entry was null.");
        value.Validate();
        return value;
    }
}

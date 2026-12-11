using System.Text.Json;

namespace SpecCode.Core;

public sealed record RuntimeOptions
{
    public string? DefaultProvider { get; init; }
    public string? DefaultModel { get; init; }
    public string? SystemPrompt { get; init; }
    public string DataDirectory { get; init; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".speccode", "conversations");
    public string ListenUrl { get; init; } = "http://127.0.0.1:4096";
    public bool RequireConfirmationForTools { get; init; } = true;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true
    };

    public static async Task<RuntimeOptions> LoadAsync(string? path = null, CancellationToken cancellationToken = default)
    {
        path ??= Environment.GetEnvironmentVariable("SPECCODE_CONFIG") ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".speccode", "config.json");
        RuntimeOptions options = new();
        if (File.Exists(path))
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, FileOptions.Asynchronous | FileOptions.SequentialScan);
            options = await JsonSerializer.DeserializeAsync<RuntimeOptions>(stream, JsonOptions, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidDataException($"Configuration file '{path}' contains JSON null.");
        }

        options = options with
        {
            DefaultProvider = Environment.GetEnvironmentVariable("SPECCODE_PROVIDER") ?? options.DefaultProvider,
            DefaultModel = Environment.GetEnvironmentVariable("SPECCODE_MODEL") ?? options.DefaultModel,
            DataDirectory = Environment.GetEnvironmentVariable("SPECCODE_DATA_DIR") ?? options.DataDirectory,
            ListenUrl = Environment.GetEnvironmentVariable("SPECCODE_LISTEN_URL") ?? options.ListenUrl
        };
        options.Validate();
        return options with { DataDirectory = Path.GetFullPath(options.DataDirectory) };
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(DataDirectory)) throw new InvalidDataException("dataDirectory must not be empty.");
        if (string.IsNullOrWhiteSpace(ListenUrl) || !Uri.TryCreate(ListenUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new InvalidDataException("listenUrl must be an absolute HTTP or HTTPS URL.");
        if (!uri.IsLoopback)
            throw new InvalidDataException("listenUrl must use a loopback address; public network binding is not supported by this local API.");
        if (string.IsNullOrWhiteSpace(DefaultProvider) && !string.IsNullOrWhiteSpace(DefaultModel))
            throw new InvalidDataException("defaultProvider must be configured when defaultModel is set.");
    }
}

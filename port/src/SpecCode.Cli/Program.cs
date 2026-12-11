using System.Text.Json;
using SpecCode.Core;
using SpecCode.Server;

namespace SpecCode.Cli;

internal static class Program
{
    private const string Version = "2.5.1-port-preview";
    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h" or "help")
        {
            PrintHelp();
            return 0;
        }

        if (args[0] is "--version" or "-v" or "version")
        {
            Console.WriteLine($"SpecCode {Version}");
            return 0;
        }

        try
        {
            var options = await RuntimeOptions.LoadAsync();
            var store = new JsonConversationStore(options.DataDirectory);
            switch (args[0])
            {
                case "serve":
                {
                    await using var server = await LocalApiServer.CreateAsync(args.Skip(1).ToArray());
                    Console.WriteLine("SpecCode local API listening on loopback. Press Ctrl+C to stop.");
                    await server.RunAsync();
                    return 0;
                }
                case "config":
                {
                    Console.WriteLine(JsonSerializer.Serialize(new
                    {
                        options.DefaultProvider,
                        options.DefaultModel,
                        options.DataDirectory,
                        options.ListenUrl,
                        options.RequireConfirmationForTools
                    }, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
                    return 0;
                }
                case "new":
                {
                    var id = $"ses_{DateTimeOffset.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}";
                    var conversation = new Conversation(id, DateTimeOffset.UtcNow, Array.Empty<ConversationMessage>());
                    await store.SaveAsync(conversation);
                    Console.WriteLine(id);
                    return 0;
                }
                case "show" when args.Length == 2:
                {
                    var conversation = await store.GetAsync(args[1]);
                    if (conversation is null)
                    {
                        Console.Error.WriteLine($"Conversation '{args[1]}' was not found.");
                        return 1;
                    }
                    Console.WriteLine(JsonSerializer.Serialize(conversation, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
                    return 0;
                }
                case "sessions":
                    Directory.CreateDirectory(options.DataDirectory);
                    foreach (var path in Directory.EnumerateFiles(options.DataDirectory, "ses_*.json").Order(StringComparer.Ordinal))
                    {
                        try
                        {
                            var conversation = await store.GetAsync(Path.GetFileNameWithoutExtension(path));
                            if (conversation is not null) Console.WriteLine($"{conversation.Id}\t{conversation.CreatedAt:O}\t{conversation.Messages.Count} messages");
                        }
                        catch (JsonException) { Console.Error.WriteLine($"Skipping invalid history file: {Path.GetFileName(path)}"); }
                    }
                    return 0;
                default:
                    Console.Error.WriteLine($"Unknown or incomplete command: {args[0]}");
                    PrintHelp();
                    return 2;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            Console.Error.WriteLine($"SpecCode: {ex.Message}");
            return 1;
        }
    }

    private static void PrintHelp()
    {
        Console.WriteLine($"""SpecCode {Version}
Native C# command-line foundation. Conversation data is stored locally under ~/.speccode.

Usage: speccode <command>

Commands:
  config           Print effective non-secret settings
  new              Create an empty local conversation and print its ID
  sessions         List locally stored conversations
  serve            Start the loopback-only JSON API (no UI)
  show <session>   Print a conversation as JSON
  version          Show the port version
  help             Show this help

Chat, provider integrations, tools and server commands are not implemented yet.
""");
    }
}

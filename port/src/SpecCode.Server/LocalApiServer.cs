using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using SpecCode.Core;

namespace SpecCode.Server;

/// <summary>Loopback-only JSON API host. It serves no HTML or browser application.</summary>
public static class LocalApiServer
{
    public static async Task<WebApplication> CreateAsync(string[] args, CancellationToken cancellationToken = default)
    {
        var options = await RuntimeOptions.LoadAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.UseUrls(options.ListenUrl);
        var storePath = options.DataDirectory;
        builder.Services.AddSingleton<IConversationStore>(_ => new JsonConversationStore(storePath));

        var app = builder.Build();
        app.MapGet("/health", () => Results.Ok(new { status = "ok", version = "2.5.1-port-preview" }));
        app.MapGet("/sessions", async (IConversationStore store, CancellationToken cancellationToken) =>
        {
            var result = new List<Conversation>();
            if (!Directory.Exists(storePath)) return Results.Ok(result);
            foreach (var file in Directory.EnumerateFiles(storePath, "ses_*.json"))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var conversation = await store.GetAsync(Path.GetFileNameWithoutExtension(file), cancellationToken);
                    if (conversation is not null) result.Add(conversation);
                }
                catch (System.Text.Json.JsonException) { /* Ignore corrupt individual history records. */ }
            }
            return Results.Ok(result.OrderByDescending(x => x.CreatedAt));
        });
        app.MapPost("/sessions", async (IConversationStore store, CancellationToken cancellationToken) =>
        {
            var now = DateTimeOffset.UtcNow;
            var session = new Conversation($"ses_{now:yyyyMMddHHmmss}_{Guid.NewGuid():N}", now, Array.Empty<ConversationMessage>());
            await store.SaveAsync(session, cancellationToken);
            return Results.Created($"/sessions/{session.Id}", session);
        });
        app.MapGet("/sessions/{id}", async (string id, IConversationStore store, CancellationToken cancellationToken) =>
        {
            try
            {
                var session = await store.GetAsync(id, cancellationToken);
                return session is null ? Results.NotFound() : Results.Ok(session);
            }
            catch (ArgumentException) { return Results.BadRequest(new { error = "Invalid session ID." }); }
        });
        return app;
    }
}

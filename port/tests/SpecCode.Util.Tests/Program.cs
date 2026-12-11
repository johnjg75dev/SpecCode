using SpecCode.Util.IO;
using SpecCode.Util.Net;
using SpecCode.Util.Paths;
using SpecCode.Util.Security;
using System.Text.Json;
using SpecCode.Schema.Identifiers;
using SpecCode.Schema.LLM;
using SpecCode.Schema.Events;
using SpecCode.Schema.Configuration;

var checks = 0;
void Equal<T>(T expected, T actual, string name)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"{name}: expected '{expected}', got '{actual}'");
    checks++;
}
void True(bool actual, string name)
{
    if (!actual) throw new Exception($"{name}: expected true");
    checks++;
}

Equal("notes.txt", WorkspacePath.Filename("C:\\work\\notes.txt"), "Windows filename");
Equal("/", WorkspacePath.Directory("README.md"), "bare filename directory");
Equal("a/", WorkspacePath.Directory("a\\b\\"), "directory separators");
Equal("ver….txt", WorkspacePath.FilenameTruncated("very-long-name.txt", 8), "truncate filename");
Equal("ab…ij", WorkspacePath.TruncateMiddle("abcdefghij", 5), "middle truncation");
True(WorkspacePath.ContainsDirectory("C:\\Work", "c:/work/src"), "case-insensitive drive containment");
True(!WorkspacePath.ContainsDirectory("/work/a", "/work/another"), "path segment boundary");
Equal(new MachinePath("gpu", "~/a.png"), WorkspacePath.ParseMachinePath("gpu:~/a.png"), "machine path parse");
Equal<MachinePath?>(null, WorkspacePath.ParseMachinePath("C:\\work\\a"), "drive path is not machine path");
Equal("file:///C:/a%20b", "file://" + WorkspacePath.EncodeFilePath("C:\\a b"), "file URL path encoding");
Equal(new LineRange(4, 7), WorkspacePath.ParsePathLineSuffix("src/app.cs#L7-L4").Selection, "hash line range order");
Equal(new LineRange(12, 12), WorkspacePath.ParsePathLineSuffix("src/app.cs:12:3").Selection, "colon line suffix");
Equal("C:\\src\\app.cs", WorkspacePath.ParsePathLineSuffix("C:\\src\\app.cs").Path, "drive colon not line suffix");
Equal("C:/repo/src/", WorkspacePath.Directory("C:\\repo/src\\file"), "mixed-separator directory");
Equal("//server/share/repo", WorkspacePath.ComparablePathKey("\\\\Server\\Share\\Repo\\"), "UNC comparable key");
Equal("/home/user/%E6%96%87%E6%A1%A3/a%23b%20c.txt", WorkspacePath.EncodeFilePath("/home/user/文档/a#b c.txt"), "Unicode file path encoding");
Equal(new ParsedPathLine("src/code.cs", new LineRange(3, 8)), WorkspacePath.ParsePathLineSuffix("src/code.cs#L8C2-L3C7"), "hash line and column range");
Equal(new ParsedPathLine("src/code.cs", new LineRange(3, 8)), WorkspacePath.ParsePathLineSuffix("src/code.cs:8:1-3:4"), "colon line and column range");
Equal<LineRange?>(null, WorkspacePath.ParsePathLineSuffix("src/code.cs#L1000001").Selection, "reject overlarge line number");

using (var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "machine-paths.json"))))
{
    foreach (var item in fixture.RootElement.GetProperty("cases").EnumerateArray())
    {
        var text = item.GetProperty("text").GetString()!;
        var parsed = WorkspacePath.ParseMachinePath(text);
        if (item.TryGetProperty("valid", out var valid) && !valid.GetBoolean())
        {
            Equal<MachinePath?>(null, parsed, $"fixture rejects {text}");
            Equal<string?>(null, WorkspacePath.MachineFileUrl("http://host", text), $"fixture URL rejects {text}");
            continue;
        }
        True(parsed is not null, $"fixture accepts {text}");
        Equal(item.GetProperty("machine").GetString(), parsed!.Machine, $"fixture machine {text}");
        Equal(item.GetProperty("path").GetString(), parsed.Path, $"fixture path {text}");
        var url = new Uri(WorkspacePath.MachineFileUrl("http://host", text)!);
        var encoded = url.Query["?path=".Length..].Replace("+", " ", StringComparison.Ordinal);
        Equal(item.GetProperty("url").GetString(), Uri.UnescapeDataString(encoded), $"fixture URL {text}");
    }
}
Equal("da39a3ee5e6b4b0d3255bfef95601890afd80709", Hashing.Fast(""), "SHA-1 known vector");
Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", Hashing.Sha256(""), "SHA-256 known vector");
var idA = Identifier.Ascending(123456789);
var idB = Identifier.Ascending(123456789);
True(idA.Length == 26 && idA.All(c => "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz".Contains(c)), "identifier format");
Equal(idA[..12], idB[..12], "identifier same-timestamp prefix");
True(string.CompareOrdinal(idA[..12], idB[..12]) < 0, "ascending identifier monotonic prefix");
var descA = Identifier.Descending(123456789);
var descB = Identifier.Descending(123456789);
True(descA.Length == 26 && string.CompareOrdinal(descA[..12], descB[..12]) > 0, "descending identifier monotonic prefix");
Equal(FinishReason.ToolCalls, JsonSerializer.Deserialize<FinishReason>("\"tool-calls\""), "finish reason decode");
Equal("\"content-filter\"", JsonSerializer.Serialize(FinishReason.ContentFilter), "finish reason encode");
var ephemeralDefinition = EventDefinition.Ephemeral("test.changed", (string value) => value.Length > 0);
var ephemeralPayload = ephemeralDefinition.Create("ok", createdMilliseconds: 123);
True(ephemeralPayload.Id.StartsWith("evt_", StringComparison.Ordinal), "event identifier prefix");
Equal(123L, ephemeralPayload.Created, "event timestamp");
var eventV1 = EventDefinition.Durable("record.changed", 1, "record", (string value) => value.Length > 0);
var eventV2 = EventDefinition.Durable("record.changed", 2, "record", (string value) => value.Length > 0);
Equal<int?>(2, EventRegistry.Latest(new[] { eventV1, eventV2 })["record.changed"].Version, "latest durable event version");
Equal<int?>(1, EventRegistry.Durable(new[] { eventV1, eventV2 })["record.changed.1"].Version, "durable version index");
var durablePayload = eventV2.Create("ok", durable: new DurableEnvelope("record_1", 0, 2));
Equal(0L, durablePayload.Durable!.Sequence, "durable event sequence zero valid");
try
{
    eventV2.Create("ok", durable: new DurableEnvelope("record_1", -1, 2));
    throw new Exception("Expected negative event sequence to fail.");
}
catch (ArgumentOutOfRangeException) { checks++; }
var config = ConfigSchema.ParseInfo(System.Text.Encoding.UTF8.GetBytes("""{"default_agent":"build","update":"notify","share":"manual","new_field":true}"""));
Equal("build", config.DefaultAgent, "configuration snake-case property");
Equal("notify", config.Update, "configuration enum value");
var documentEntry = ConfigSchema.ParseEntry(System.Text.Encoding.UTF8.GetBytes("""{"type":"document","info":{"update":"auto"}}"""));
Equal("document", documentEntry.Type, "config document entry discriminator");
try
{
    ConfigSchema.ParseInfo(System.Text.Encoding.UTF8.GetBytes("""{"update":"sometimes"}"""));
    throw new Exception("Expected invalid configuration to fail validation.");
}
catch (JsonException) { checks++; }

var attempts = 0;
var value = await RetryPolicy.ExecuteAsync<int>(_ =>
{
    attempts++;
    return attempts < 3 ? Task.FromException<int>(new IOException("network request failed")) : Task.FromResult(42);
}, new RetryOptions { Attempts = 3, Delay = TimeSpan.Zero });
Equal(42, value, "retry result");
Equal(3, attempts, "retry count");
var nonTransientAttempts = 0;
try
{
    await RetryPolicy.ExecuteAsync<int>(_ =>
    {
        nonTransientAttempts++;
        return Task.FromException<int>(new InvalidOperationException("invalid response"));
    }, new RetryOptions { Attempts = 4, Delay = TimeSpan.Zero });
    throw new Exception("Expected a non-transient failure.");
}
catch (InvalidOperationException ex) when (ex.Message == "invalid response") { }
Equal(1, nonTransientAttempts, "no retry for non-transient errors");

using (var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(20)))
{
    try
    {
        await RetryPolicy.ExecuteAsync<int>(_ => Task.FromException<int>(new IOException("network request failed")),
            new RetryOptions { Attempts = 3, Delay = TimeSpan.FromSeconds(5) }, cancellation.Token);
        throw new Exception("Expected retry delay cancellation.");
    }
    catch (OperationCanceledException) { checks++; }
}

var temp = Path.Combine(Path.GetTempPath(), "speccode-util-tests-" + Guid.NewGuid().ToString("N"));
try
{
    var nested = Path.Combine(temp, "a", "b");
    Directory.CreateDirectory(nested);
    await FileSystem.WriteWithDirectoriesAsync(Path.Combine(nested, "marker.txt"), "ok");
    await File.WriteAllTextAsync(Path.Combine(nested, "settings.json"), "{}");
    Equal("ok", await File.ReadAllTextAsync(Path.Combine(nested, "marker.txt")), "write with directory creation");
    Equal(Path.Combine(nested, "marker.txt"), FileSystem.FindUp("marker.txt", nested)[0], "find-up result path");
    True(FileSystem.IsFile(Path.Combine(nested, "marker.txt")), "is-file");
    True(FileSystem.IsDirectory(nested), "is-directory");
    Equal("text/plain", FileSystem.MimeType("notes.txt"), "mime type");
    True(FileSystem.Contains(temp, nested), "contains child path");
    True(!FileSystem.Contains(temp, Path.GetDirectoryName(temp)!), "reject parent path");
    var matches = await FileSystem.ScanAsync("**/*.txt", new GlobOptions(Cwd: temp, Absolute: false, Dot: true));
    Equal("a/b/marker.txt", matches.Single(), "recursive glob scan");
    var alternatives = await FileSystem.ScanAsync("**/*.{txt,json}", new GlobOptions(Cwd: temp, Absolute: false, Dot: true));
    Equal(2, alternatives.Count, "glob extension alternatives");
    True(FileSystem.GlobMatch("**/*.txt", "a/b/marker.txt"), "glob match");
    Equal(Path.GetFullPath(Path.Combine(nested, "marker.txt")), FileSystem.ResolvePath(Path.Combine(nested, "marker.txt")), "resolve ordinary full path");
    try
    {
        var alias = Path.Combine(temp, "alias");
        Directory.CreateSymbolicLink(alias, nested);
        if (Directory.Exists(alias))
            Equal(Path.GetFullPath(Path.Combine(nested, "marker.txt")), FileSystem.ResolvePath(Path.Combine(alias, "marker.txt")), "resolve intermediate directory symlink");
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
    {
        Console.WriteLine($"Symlink check skipped: {ex.GetType().Name}");
    }
}
finally
{
    if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true);
}

Console.WriteLine($"{checks} utility checks passed.");

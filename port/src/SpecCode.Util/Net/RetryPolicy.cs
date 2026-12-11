namespace SpecCode.Util.Net;

public sealed record RetryOptions
{
    public int Attempts { get; init; } = 3;
    public TimeSpan Delay { get; init; } = TimeSpan.FromMilliseconds(500);
    public double Factor { get; init; } = 2;
    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(10);
    public Func<Exception, bool>? RetryIf { get; init; }
}

public static class RetryPolicy
{
    private static readonly string[] TransientSignals =
    ["load failed", "network connection was lost", "network request failed", "failed to fetch", "econnreset", "econnrefused", "epipe", "etimedout", "socket hang up"];

    public static async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, RetryOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        options ??= new RetryOptions();
        if (options.Attempts < 1) throw new ArgumentOutOfRangeException(nameof(options), "Attempts must be at least one.");
        if (options.Delay < TimeSpan.Zero || options.MaxDelay < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(options), "Delays cannot be negative.");
        if (!double.IsFinite(options.Factor) || options.Factor < 0) throw new ArgumentOutOfRangeException(nameof(options), "Factor must be finite and non-negative.");

        for (var attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try { return await operation(cancellationToken).ConfigureAwait(false); }
            catch (Exception error) when (attempt + 1 < options.Attempts && (options.RetryIf ?? IsTransient)(error))
            {
                var scaled = options.Delay.TotalMilliseconds * Math.Pow(options.Factor, attempt);
                var wait = TimeSpan.FromMilliseconds(Math.Min(scaled, options.MaxDelay.TotalMilliseconds));
                await Task.Delay(wait, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public static Task<T> ExecuteAsync<T>(Func<Task<T>> operation, RetryOptions? options = null, CancellationToken cancellationToken = default) =>
        ExecuteAsync(_ => operation(), options, cancellationToken);

    public static bool IsTransient(Exception error, int depth = 0)
    {
        if (depth > 5) return false;
        var code = error.Data["code"] as string ?? (error as System.Net.Sockets.SocketException)?.SocketErrorCode.ToString() ?? "";
        var value = (error.Message + " " + code).ToLowerInvariant();
        if (TransientSignals.Any(value.Contains)) return true;
        return error.InnerException is not null && IsTransient(error.InnerException, depth + 1);
    }
}

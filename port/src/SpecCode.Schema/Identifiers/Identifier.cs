using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace SpecCode.Schema.Identifiers;

/// <summary>26-character time-prefixed identifiers matching packages/schema/src/identifier.ts.</summary>
public static class Identifier
{
    private const int Length = 26;
    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    private static readonly BigInteger Mask48 = (BigInteger.One << 48) - BigInteger.One;
    private static readonly object CounterLock = new();
    private static long _lastTimestamp = long.MinValue;
    private static long _counter;

    public static string Ascending(long? timestampMilliseconds = null) => Create(false, timestampMilliseconds);
    public static string Descending(long? timestampMilliseconds = null) => Create(true, timestampMilliseconds);

    public static string Create(bool descending, long? timestampMilliseconds = null)
    {
        var timestamp = timestampMilliseconds ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long counter;
        lock (CounterLock)
        {
            if (timestamp != _lastTimestamp)
            {
                _lastTimestamp = timestamp;
                _counter = 0;
            }
            counter = ++_counter;
        }

        var value = (new BigInteger(timestamp) * 0x1000 + counter) & Mask48;
        if (descending) value = (~value) & Mask48;
        var prefix = ((ulong)value).ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
        Span<byte> random = stackalloc byte[Length - 12];
        RandomNumberGenerator.Fill(random);
        var suffix = new StringBuilder(Length - 12);
        foreach (var item in random) suffix.Append(Alphabet[item % Alphabet.Length]);
        return prefix + suffix;
    }
}

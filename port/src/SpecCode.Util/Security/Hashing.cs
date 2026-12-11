using System.Security.Cryptography;
using System.Text;

namespace SpecCode.Util.Security;

/// <summary>Hash helpers equivalent to packages/util/src/hash.ts.</summary>
public static class Hashing
{
    public static string Fast(string input) => Fast(Encoding.UTF8.GetBytes(input));
    public static string Fast(ReadOnlySpan<byte> input) => Convert.ToHexStringLower(SHA1.HashData(input));
    public static string Sha256(string input) => Sha256(Encoding.UTF8.GetBytes(input));
    public static string Sha256(ReadOnlySpan<byte> input) => Convert.ToHexStringLower(SHA256.HashData(input));
}

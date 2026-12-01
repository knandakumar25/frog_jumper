using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Test-only stand-ins for .NET 5 to 7 helpers that Unity's runtime lacks. The Godot tests call
/// <c>Convert.ToHexString</c>, <c>Convert.ToHexStringLower</c>, <c>SHA256.HashData</c> and
/// <c>Stream.ReadExactly</c>; the Unity copies call these instead. Results are identical.
/// UNITY PORT HELPER (Phase 3, new file).
/// </summary>
public static class TestCompat
{
    /// <summary>Upper-case hexadecimal text of <paramref name="bytes"/> (same as <c>Convert.ToHexString</c>).</summary>
    public static string ToHexString(byte[] bytes)
    {
        var sb = new StringBuilder(bytes.Length * 2);
        foreach (byte b in bytes) sb.Append(b.ToString("X2"));
        return sb.ToString();
    }

    /// <summary>Lower-case hexadecimal text of <paramref name="bytes"/> (same as <c>Convert.ToHexStringLower</c>).</summary>
    public static string ToHexStringLower(byte[] bytes) => ToHexString(bytes).ToLowerInvariant();

    /// <summary>SHA-256 of <paramref name="data"/> in one call (same as <c>SHA256.HashData</c>).</summary>
    public static byte[] Sha256(byte[] data)
    {
        using var sha = SHA256.Create();
        return sha.ComputeHash(data);
    }

    /// <summary>Fills <paramref name="buffer"/> from the stream or throws <see cref="EndOfStreamException"/> (same as <c>Stream.ReadExactly</c>).</summary>
    public static void ReadExactly(Stream stream, byte[] buffer)
    {
        int read = 0;
        while (read < buffer.Length)
        {
            int n = stream.Read(buffer, read, buffer.Length - read);
            if (n <= 0) throw new EndOfStreamException();
            read += n;
        }
    }
}

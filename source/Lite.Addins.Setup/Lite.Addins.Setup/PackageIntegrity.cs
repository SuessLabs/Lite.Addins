using System;
using System.IO;
using System.Security.Cryptography;

namespace Lite.Addins.Setup;

/// <summary>Checks downloaded packages against SHA-256 values supplied by a trusted repository.</summary>
public static class PackageIntegrity
{
  /// <summary>Repository header property containing the SHA-256 of the complete package.</summary>
  public const string Sha256Property = "PackageSha256";

  /// <summary>Computes a package digest without buffering the archive in memory.</summary>
  /// <returns>The 64 hexadecimal digits of the SHA-256 digest.</returns>
  public static string ComputeSha256(string path)
  {
    using var input = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(input));
  }

  /// <summary>Checks a downloaded package before extraction, optionally requiring a digest for legacy feeds.</summary>
  /// <exception cref="InvalidDataException">The checksum is missing when required, invalid or mismatched.</exception>
  public static void Verify(string path, IAddinHeader header, bool requireChecksum = false)
  {
    string expected = null;

    // <summary>Reject duplicate or localized digests so every client checks the same bytes.</summary>
    foreach (var property in header.Properties)
    {
      if (property.Name != Sha256Property)
        continue;

      if (expected != null || !string.IsNullOrEmpty(property.Locale) || property.Value?.Length != SHA256.HashSizeInBytes * 2)
        throw new InvalidDataException($"Invalid SHA-256 metadata for {header.Id}.");

      expected = property.Value;
    }

    if (expected == null)
    {
      if (requireChecksum)
        throw new InvalidDataException($"Missing SHA-256 checksum for {header.Id}.");

      return;
    }

    if (!string.Equals(expected, ComputeSha256(path), StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException($"SHA-256 checksum mismatch for {header.Id}.");
  }
}

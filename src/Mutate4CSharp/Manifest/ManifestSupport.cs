namespace Microsoft.Mutate4CSharp.Manifest;

using Microsoft.Mutate4CSharp.Model;

/// <summary>
/// Strips legacy embedded differential manifest comments in memory during source analysis and
/// computes SHA-256 semantic hashes for scopes and forms. Source files are never modified.
/// </summary>
public sealed class ManifestSupport
{
    private readonly ManifestBoundary _boundary = new();
    private readonly ManifestHashing _hashing = new();

    /// <summary>
    /// Returns the source text with any legacy embedded manifest footer removed.
    /// </summary>
    /// <param name="rawSource">The raw source text.</param>
    /// <returns>The source text without the manifest footer.</returns>
    public string StripManifest(string rawSource)
    {
        ArgumentNullException.ThrowIfNull(rawSource);
        int start = _boundary.StartIndex(rawSource);
        if (start < 0)
        {
            return rawSource;
        }

        return rawSource[..start].TrimEnd() + "\n";
    }

    /// <summary>
    /// Hashes the given scopes into the aggregate module scope hash.
    /// </summary>
    /// <param name="scopes">The scopes to hash.</param>
    /// <returns>The lowercase SHA-256 hex digest of the aggregated scope lines.</returns>
    public string HashScopes(IReadOnlyList<MutationScope> scopes)
    {
        return _hashing.HashScopes(scopes);
    }

    /// <summary>
    /// Computes the lowercase SHA-256 hex digest of the given text.
    /// </summary>
    /// <param name="text">The text to hash.</param>
    /// <returns>The lowercase SHA-256 hex digest.</returns>
    public string Hash(string text)
    {
        return _hashing.Hash(text);
    }
}

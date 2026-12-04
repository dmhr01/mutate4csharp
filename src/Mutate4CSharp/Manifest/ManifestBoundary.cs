namespace Microsoft.Mutate4CSharp.Manifest;

/// <summary>
/// Detects a legacy embedded manifest footer comment so it can be stripped in memory before source
/// analysis without modifying files on disk.
/// </summary>
public sealed class ManifestBoundary
{
    /// <summary>The opening delimiter of an LF legacy embedded manifest footer comment.</summary>
    public const string Start = "/* mutate4csharp-manifest\n";

    /// <summary>The opening delimiter of a CRLF legacy embedded manifest footer comment.</summary>
    public const string CrlfStart = "/* mutate4csharp-manifest\r\n";

    /// <summary>The closing delimiter of the embedded manifest footer comment.</summary>
    public const string End = "*/";

    /// <summary>
    /// Returns the index of the last embedded manifest footer comment, or -1 when none is present
    /// or the trailing comment is not properly closed.
    /// </summary>
    /// <param name="raw">The raw source text.</param>
    /// <returns>The start index of the manifest footer, or -1.</returns>
    public int StartIndex(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        int lfStart = raw.LastIndexOf(Start, StringComparison.Ordinal);
        int crlfStart = raw.LastIndexOf(CrlfStart, StringComparison.Ordinal);
        int start = Math.Max(lfStart, crlfStart);
        if (start < 0)
        {
            return -1;
        }

        string tail = raw[start..];
        return tail.Trim().EndsWith(End, StringComparison.Ordinal) ? start : -1;
    }
}

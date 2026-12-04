namespace Microsoft.Mutate4CSharp.Tests;

using Microsoft.Mutate4CSharp.Manifest;

/// <summary>
/// Verifies legacy manifest stripping and confirms the embedded manifest writer has been removed
/// (DD7): <see cref="ManifestSupport"/> strips LF and CRLF legacy footer comments in memory while
/// leaving files without a manifest comment unmodified.
/// </summary>
public sealed class ManifestSupportTests : IDisposable
{
    private readonly ManifestSupport _manifestSupport = new();
    private readonly string _tempDir;

    /// <summary>
    /// Initializes a new instance of the <see cref="ManifestSupportTests"/> class, creating a
    /// per-test temporary directory.
    /// </summary>
    public ManifestSupportTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "m4cs-manifest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    /// <summary>
    /// Deletes the per-test temporary directory.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Legacy <c>/* mutate4csharp-manifest ... */</c> comments (LF or CRLF) are stripped in memory
    /// while non-manifest source text is returned unchanged.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void StripsLegacyManifestFooterAndLeavesPlainSourceUnchanged()
    {
        string plain =
            "namespace Demo;\n\npublic class Sample\n{\n    public bool Truthy()\n    {\n        return true;\n    }\n}\n";

        _manifestSupport.StripManifest(plain).Should().Be(plain);

        string withLfManifest = plain + "\n/* mutate4csharp-manifest\nversion=1\nmoduleHash=abc\n*/\n";
        _manifestSupport.StripManifest(withLfManifest).Should().Be(plain);

        string withCrlfManifest =
            plain.Replace("\n", "\r\n", StringComparison.Ordinal)
            + "\r\n/* mutate4csharp-manifest\r\nversion=1\r\nmoduleHash=abc\r\n*/\r\n";
        _manifestSupport.StripManifest(withCrlfManifest).Should().Be(
            plain.Replace("\n", "\r\n", StringComparison.Ordinal).TrimEnd() + "\n");
    }

    /// <summary>
    /// The embedded manifest writer API is removed so source files can never be stamped on disk.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void EmbeddedManifestWriterIsRemoved()
    {
        typeof(ManifestSupport).GetMethod("Write").Should().BeNull();
        typeof(ManifestSupport).GetMethod("Read").Should().BeNull();
    }
}

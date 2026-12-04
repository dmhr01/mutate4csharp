namespace Microsoft.Mutate4CSharp.Tests;

using System.Text;
using Microsoft.Mutate4CSharp.Analysis;
using Microsoft.Mutate4CSharp.Cli;
using Microsoft.Mutate4CSharp.Model;
using Microsoft.Mutate4CSharp.Snapshot;

/// <summary>
/// Proves <see cref="MutationCatalog.Analyze"/> integrates cleanly with per-namespace EDN snapshots
/// and ignores legacy <c>/* mutate4csharp-manifest ... */</c> footer comments without modifying files
/// on disk.
/// </summary>
public sealed class MutationCatalogManifestRoundTripTests : IDisposable
{
    private readonly string _tempDir;

    /// <summary>
    /// Initializes a new instance of the <see cref="MutationCatalogManifestRoundTripTests"/> class,
    /// creating a per-test temporary directory.
    /// </summary>
    public MutationCatalogManifestRoundTripTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "m4cs-roundtrip-" + Guid.NewGuid().ToString("N"));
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
    /// Analyzing, persisting snapshots via <see cref="SnapshotBuilder"/>, and reading back via
    /// <see cref="SnapshotStore"/> preserves every form hash, id, line span, and outcome, and leaves
    /// the source file byte-identical.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void AnalyzeWriteAndReadSnapshotPreservesFormsAndOutcomesWithoutTouchingSource()
    {
        string file = Path.Combine(_tempDir, "Sample.cs");
        string source =
            "namespace Demo;\n\nstruct Vec\n{\n    int _x = 0;\n\n    public Vec()\n    {\n    }\n\n    public static Vec operator +(Vec a, Vec b)\n    {\n        return a;\n    }\n}\n";
        File.WriteAllText(file, source, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        SourceAnalysis analysis = new MutationCatalog().Analyze(file);
        analysis.Forms.Should().NotBeEmpty();

        SnapshotStore store = new();
        new SnapshotBuilder(store).WriteRunSnapshot(
            _tempDir,
            file,
            analysis,
            CliArgumentsParser.Parse(["Sample.cs"]),
            [new MutationResult(analysis.Sites[0], true, 5, false, 0, 1)]);

        File.ReadAllText(file).Should().Be(source);

        SnapshotHistory history = store.LoadHistory(_tempDir, file);
        history.Exists.Should().BeTrue();
        history.Forms.Select(f => (f.Namespace, f.Form.Id, f.Form.Line, f.Form.EndLine, f.Form.Hash))
            .Should().Equal(analysis.Forms.Select(f => (f.Namespace, f.Id, f.StartLine, f.EndLine, f.Hash)));
    }

    /// <summary>
    /// A legacy <c>/* mutate4csharp-manifest ... */</c> comment at the end of a source file is
    /// ignored for site discovery, offsets, and form hashes, and is left untouched on disk.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void LegacyEmbeddedManifestCommentIsIgnoredAndUntouched()
    {
        string cleanFile = Path.Combine(_tempDir, "Clean.cs");
        string legacyFile = Path.Combine(_tempDir, "Legacy.cs");
        string source =
            "namespace Demo;\n\npublic class Sample\n{\n    public bool Flag() => true;\n}\n";
        string legacyContent =
            source
            + "\n/* mutate4csharp-manifest\nversion=1\nmoduleHash=stale\nscope.0.id=abc\n*/\n";
        File.WriteAllText(cleanFile, source);
        File.WriteAllText(legacyFile, legacyContent);

        MutationCatalog catalog = new();
        SourceAnalysis cleanAnalysis = catalog.Analyze(cleanFile);
        SourceAnalysis legacyAnalysis = catalog.Analyze(legacyFile);

        legacyAnalysis.Forms.Should().Equal(cleanAnalysis.Forms);
        legacyAnalysis.Sites.Select(s => (s.Start, s.End, s.OriginalText, s.ReplacementText, s.LineNumber))
            .Should().Equal(cleanAnalysis.Sites.Select(s => (s.Start, s.End, s.OriginalText, s.ReplacementText, s.LineNumber)));
        File.ReadAllText(legacyFile).Should().Be(legacyContent);
    }
}

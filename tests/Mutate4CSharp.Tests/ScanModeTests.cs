namespace Microsoft.Mutate4CSharp.Tests;

using Microsoft.Mutate4CSharp;
using Microsoft.Mutate4CSharp.Analysis;
using Microsoft.Mutate4CSharp.Cli;
using Microsoft.Mutate4CSharp.Model;
using Microsoft.Mutate4CSharp.Selection;
using Microsoft.Mutate4CSharp.Snapshot;

/// <summary>
/// Integration test for <see cref="ScanMode"/>: line-filters sites, marks forms differing from the
/// EDN snapshots with <c>* </c>, and writes neither snapshots nor source changes.
/// </summary>
public sealed class ScanModeTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _sourceFile;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScanModeTests"/> class.
    /// </summary>
    public ScanModeTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "m4cs-scanmode-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _sourceFile = Path.Combine(_tempDir, "Sample.cs");
    }

    /// <summary>
    /// Deletes the temporary directory.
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
    /// With <c>--lines 5</c> the scan renders only the line-5 site, marked <c>* </c> because its form
    /// differs from the snapshot, without modifying snapshots on disk.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void RendersLineFilteredScanWithChangedFormMarkerWithoutWritingSnapshots()
    {
        SnapshotStore store = new();
        File.WriteAllText(
            _sourceFile,
            "namespace Demo;\n\npublic class Sample\n{\n    public int First(int a) => a + 1;\n    public int Second(int a) => a == 0 ? 1 : 0;\n}\n");
        SourceAnalysis baseline = new MutationCatalog().Analyze(_sourceFile);
        new SnapshotBuilder(store).UpdateManifestSnapshots(_tempDir, _sourceFile, baseline);

        string snapshotPath = SnapshotPaths.SnapshotFilePath(_tempDir, "Demo.Sample");
        string beforeSnapshot = File.ReadAllText(snapshotPath);

        string modifiedSource =
            "namespace Demo;\n\npublic class Sample\n{\n    public int First(int a) => a - 1;\n    public int Second(int a) => a == 0 ? 1 : 0;\n}\n";
        File.WriteAllText(_sourceFile, modifiedSource);
        SourceAnalysis current = new MutationCatalog().Analyze(_sourceFile);

        ScanMode scanMode = new(
            new DifferentialSelector(_tempDir, store),
            new ScanReportFormatter(_tempDir),
            new LineFilter());
        CliArguments parsed = CliArgumentsParser.Parse(["Sample.cs"]) with { Lines = new HashSet<int> { 5 } };

        string report = scanMode.Render(parsed, _sourceFile, current);

        report.Should().Be(
            "Scan: 2 mutation sites in Sample.cs\n"
            + "* Sample.cs:5 replace - with +\n"
            + "* Sample.cs:5 replace 1 with 0\n"
            + "* indicates a scope that differs from the embedded manifest.\n");
        File.ReadAllText(snapshotPath).Should().Be(beforeSnapshot);
        File.ReadAllText(_sourceFile).Should().Be(modifiedSource);
    }
}

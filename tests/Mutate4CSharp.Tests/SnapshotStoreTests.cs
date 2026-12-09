namespace Microsoft.Mutate4CSharp.Tests;

using System.Text;
using Microsoft.Mutate4CSharp.Analysis;
using Microsoft.Mutate4CSharp.Cli;
using Microsoft.Mutate4CSharp.Model;
using Microsoft.Mutate4CSharp.Snapshot;

/// <summary>
/// Covers Tasks 4.3–4.5: stable <see cref="SiteIdentity"/> formatting, timeout-as-killed outcome
/// recording, EDN snapshot serialization and byte-for-byte parity with the shared contract fixture,
/// unsafe namespace rejection, partial-type merges, <c>--lines</c> preservation, and empty
/// snapshot deletion.
/// </summary>
public sealed class SnapshotStoreTests : IDisposable
{
    private readonly string _tempDir;

    /// <summary>
    /// Initializes a new instance of the <see cref="SnapshotStoreTests"/> class.
    /// </summary>
    public SnapshotStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "m4cs-snapshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    /// <summary>
    /// Deletes the temporary workspace directory.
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
    /// Site identity strings are unchanged across repeated analyses of unmodified source and encode
    /// operators and quotes without HTML escaping.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void SiteIdentitiesAreStableAcrossRuns()
    {
        string file = WriteFile(
            "src/Demo/Sample.cs",
            "namespace Demo;\n\npublic class Sample\n{\n    public bool Check(int n) => n < 10 && n != 0;\n    public string Label(int n) => n == 0 ? \"a\" : \"b\";\n}\n");

        MutationCatalog catalog = new();
        SourceAnalysis first = catalog.Analyze(file);
        SourceAnalysis second = catalog.Analyze(file);

        List<string> firstIds = [.. first.Sites.Select(s => SiteIdentity.Format(_tempDir, s))];
        List<string> secondIds = [.. second.Sites.Select(s => SiteIdentity.Format(_tempDir, s))];

        firstIds.Should().Equal(secondIds);
        firstIds.Should().Contain(id => id.Contains("\"<\",\"<=\"", StringComparison.Ordinal));
        firstIds.Should().Contain(id => id.Contains("\"&&\",\"||\"", StringComparison.Ordinal));
        firstIds.Should().Contain(id => id.Contains("\"null\"", StringComparison.Ordinal));
        firstIds.Should().NotContain(id => id.Contains("\\u003C", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Spec scenario "Counts": one form with 3 killed, 1 survived, and 1 uncovered site records
    /// <c>:killed 3 :survived 1 :uncovered 1 :sites 5</c> in the snapshot.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void FormCountsMatchKilledSurvivedAndUncoveredSites()
    {
        string file = WriteFile(
            "src/Demo/Sample.cs",
            "namespace Demo;\n\npublic class Sample\n{\n    public bool Both(int a) => a > 0 && a == 1;\n}\n");
        SourceAnalysis analysis = new MutationCatalog().Analyze(file);
        AnalyzedForm form = analysis.Forms.Should().ContainSingle(f => f.Id == "defn/Both").Subject;
        List<MutationSite> formSites = [.. analysis.Sites.Where(s => s.FormKey == form.Key)];
        formSites.Should().HaveCount(5);

        List<MutationResult> results =
        [
            new(formSites[0], Killed: true, DurationMillis: 5, TimedOut: false, Order: 0, TotalJobs: 4),
            new(formSites[1], Killed: true, DurationMillis: 5, TimedOut: false, Order: 1, TotalJobs: 4),
            new(formSites[2], Killed: true, DurationMillis: 5, TimedOut: false, Order: 2, TotalJobs: 4),
            new(formSites[3], Killed: false, DurationMillis: 5, TimedOut: false, Order: 3, TotalJobs: 4),
        ];

        SnapshotStore store = new(new FixedTimeProvider(new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero)));
        new SnapshotBuilder(store).WriteRunSnapshot(
            _tempDir,
            file,
            analysis,
            CliArgumentsParser.Parse(["src/Demo/Sample.cs"]),
            results);

        NamespaceSnapshot snapshot =
            EdnSnapshotCodec.TryDeserialize(File.ReadAllText(SnapshotPaths.SnapshotFilePath(_tempDir, "Demo.Sample")))!;
        SnapshotForm recorded = snapshot.Forms.Should().ContainSingle(f => f.Id == "defn/Both").Subject;
        recorded.Killed.Should().Be(3);
        recorded.Survived.Should().Be(1);
        recorded.Uncovered.Should().Be(1);
        recorded.Sites.Should().Be(5);
    }

    /// <summary>
    /// Timed-out mutants are recorded as <c>:killed</c> in <c>:outcomes</c> and form counts.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void TimeoutCountsAsKilledInSnapshotOutcomes()
    {
        string file = WriteFile(
            "src/Demo/Loop.cs",
            "namespace Demo;\n\npublic class Loop\n{\n    public bool Spin(bool done) => !done;\n}\n");
        SourceAnalysis analysis = new MutationCatalog().Analyze(file);
        MutationSite site = analysis.Sites.Should().ContainSingle().Subject;

        SnapshotStore store = new(new FixedTimeProvider(new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero)));
        SnapshotBuilder builder = new(store);
        builder.WriteRunSnapshot(
            _tempDir,
            file,
            analysis,
            CliArgumentsParser.Parse(["src/Demo/Loop.cs"]),
            [new MutationResult(site, Killed: false, DurationMillis: 1000, TimedOut: true, Order: 0, TotalJobs: 1)]);

        string edn = File.ReadAllText(SnapshotPaths.SnapshotFilePath(_tempDir, "Demo.Loop"));
        NamespaceSnapshot parsed = EdnSnapshotCodec.TryDeserialize(edn)!;
        string siteId = SiteIdentity.Format(_tempDir, site);
        parsed.Outcomes[siteId].Should().Be("killed");
        parsed.Forms.Should().ContainSingle().Which.Killed.Should().Be(1);
    }

    /// <summary>
    /// Analyzing the copied LF contract fixture <c>Order.cs</c> and recording its expected outcomes
    /// produces <c>Demo.Models.Order.edn</c> and <c>Demo.Models.Order.Line.edn</c> matching the
    /// reference snapshots byte-for-byte (with normalized <c>:tested-at</c>).
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void ProducesExactReferenceFixtureSnapshotsByteForByte()
    {
        string fixtureRoot = LocateFixtureRoot();
        string orderRelative = "src/Sample/Models/Order.cs";
        string orderSourcePath = Path.Combine(fixtureRoot, "src", "Sample", "Models", "Order.cs");
        string tempOrderPath = Path.Combine(_tempDir, "src", "Sample", "Models", "Order.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(tempOrderPath)!);
        File.Copy(orderSourcePath, tempOrderPath);
        File.Copy(
            Path.Combine(fixtureRoot, "src", "Sample", "Sample.csproj"),
            Path.Combine(_tempDir, "src", "Sample", "Sample.csproj"));

        SourceAnalysis analysis = new MutationCatalog().Analyze(tempOrderPath);

        // Classify Order.cs sites identically to the fixture test suite (Order.Add(2), get_Total,
        // Line.Describe all killed; IsLarge first two killed and last two survived; Unused uncovered).
        List<MutationResult> results = [];
        int orderIndex = 0;
        foreach (MutationSite site in analysis.Sites)
        {
            AnalyzedForm owner = analysis.Forms.Single(f => f.Key == site.FormKey);
            if (owner.Name == "Unused")
            {
                continue;
            }

            bool killed = owner.Name != "IsLarge" || site.Start is 712 or 720;
            results.Add(new MutationResult(site, killed, 10, false, orderIndex++, analysis.Sites.Count));
        }

        SnapshotStore store = new(new FixedTimeProvider(new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero)));
        new SnapshotBuilder(store).WriteRunSnapshot(
            _tempDir,
            tempOrderPath,
            analysis,
            CliArgumentsParser.Parse([orderRelative]),
            results);

        byte[] actualOrder = File.ReadAllBytes(SnapshotPaths.SnapshotFilePath(_tempDir, "Demo.Models.Order"));
        byte[] expectedOrder = File.ReadAllBytes(
            Path.Combine(fixtureRoot, "expected", "mutate", "Demo.Models.Order.edn"));
        actualOrder.Should().Equal(expectedOrder);

        byte[] actualLine = File.ReadAllBytes(SnapshotPaths.SnapshotFilePath(_tempDir, "Demo.Models.Order.Line"));
        byte[] expectedLine = File.ReadAllBytes(
            Path.Combine(fixtureRoot, "expected", "mutate", "Demo.Models.Order.Line.edn"));
        actualLine.Should().Equal(expectedLine);
    }

    /// <summary>
    /// Unsafe snapshot namespace strings are rejected before touching the filesystem.
    /// </summary>
    [Theory]
    [Trait("type", "UnitTests")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("Demo/Order")]
    [InlineData("Demo\\Order")]
    [InlineData("Demo:Order")]
    [InlineData(".Demo")]
    [InlineData("Demo.")]
    [InlineData("Demo..Order")]
    [InlineData("../Outside")]
    public void RejectsUnsafeSnapshotNamespaces(string unsafeNamespace)
    {
        Action act = () => SnapshotPaths.SnapshotFilePath(_tempDir, unsafeNamespace);

        act.Should().Throw<ArgumentException>();
    }

    /// <summary>
    /// Snapshot access rejects linked output ancestors and snapshot files without changing their targets.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void RejectsLinkedSnapshotPathsWithoutChangingTheirTargets()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        string file = WriteFile(
            "src/Demo/Sample.cs",
            "namespace Demo;\n\npublic class Sample\n{\n    public bool Check(int value) => value > 0;\n}\n");
        string external = Path.Combine(Path.GetTempPath(), "m4cs-linked-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(external);
        try
        {
            string sentinel = Path.Combine(external, "sentinel.edn");
            File.WriteAllText(sentinel, "preserve");
            string metricsDirectory = Path.Combine(_tempDir, ".metrics");
            Directory.CreateSymbolicLink(metricsDirectory, external);

            try
            {
                Action ancestorLink = () => new SnapshotStore().LoadHistory(_tempDir, file);

                ancestorLink.Should().Throw<IOException>().WithMessage("*Unsafe mutation snapshot path*");
                File.ReadAllText(sentinel).Should().Be("preserve");
            }
            finally
            {
                Directory.Delete(metricsDirectory);
            }

            string mutateDirectory = SnapshotPaths.MutateDirectory(_tempDir);
            Directory.CreateDirectory(mutateDirectory);
            string linkedSnapshot = Path.Combine(mutateDirectory, "Demo.Sample.edn");
            File.CreateSymbolicLink(linkedSnapshot, sentinel);

            try
            {
                Action snapshotLink = () => new SnapshotStore().LoadHistory(_tempDir, file);

                snapshotLink.Should().Throw<IOException>().WithMessage("*Unsafe mutation snapshot path*");
                File.ReadAllText(sentinel).Should().Be("preserve");
            }
            finally
            {
                File.Delete(linkedSnapshot);
            }
        }
        finally
        {
            if (Directory.Exists(Path.Combine(_tempDir, ".metrics")))
            {
                Directory.Delete(Path.Combine(_tempDir, ".metrics"), recursive: true);
            }

            Directory.Delete(external, recursive: true);
        }
    }

    /// <summary>
    /// Running two partial-type files sharing a namespace preserves forms and outcomes from both files
    /// and replaces only the re-analyzed file's entries on a subsequent run.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void MergesPartialTypesAcrossFilesWithoutLosingSiblingFileData()
    {
        string fileA = WriteFile(
            "src/Services/Big.A.cs",
            "namespace Demo.Services;\n\npublic partial class Big\n{\n    public int First(int v) => v + 1;\n}\n");
        string fileB = WriteFile(
            "src/Services/Big.B.cs",
            "namespace Demo.Services;\n\npublic partial class Big\n{\n    public int Second(int v) => v + 2;\n}\n");

        MutationCatalog catalog = new();
        SnapshotStore store = new();
        SnapshotBuilder builder = new(store);

        SourceAnalysis analysisA = catalog.Analyze(fileA);
        builder.WriteRunSnapshot(
            _tempDir,
            fileA,
            analysisA,
            CliArgumentsParser.Parse(["src/Services/Big.A.cs"]),
            [.. analysisA.Sites.Select((s, i) => new MutationResult(s, true, 5, false, i, analysisA.Sites.Count))]);

        SourceAnalysis analysisB = catalog.Analyze(fileB);
        builder.WriteRunSnapshot(
            _tempDir,
            fileB,
            analysisB,
            CliArgumentsParser.Parse(["src/Services/Big.B.cs"]),
            [.. analysisB.Sites.Select((s, i) => new MutationResult(s, false, 5, false, i, analysisB.Sites.Count))]);

        // Re-run file A with an edit; file B's form and survived outcome must remain intact.
        WriteFile(
            "src/Services/Big.A.cs",
            "namespace Demo.Services;\n\npublic partial class Big\n{\n    public int First(int v) => v - 1;\n}\n");
        SourceAnalysis updatedA = catalog.Analyze(fileA);
        builder.WriteRunSnapshot(
            _tempDir,
            fileA,
            updatedA,
            CliArgumentsParser.Parse(["src/Services/Big.A.cs"]),
            [.. updatedA.Sites.Select((s, i) => new MutationResult(s, true, 5, false, i, updatedA.Sites.Count))]);

        NamespaceSnapshot merged = EdnSnapshotCodec.TryDeserialize(
            File.ReadAllText(SnapshotPaths.SnapshotFilePath(_tempDir, "Demo.Services.Big")))!;

        merged.Forms.Select(f => (f.File, f.Id)).Should().Equal(
        [
            ("src/Services/Big.A.cs", "defn/First"),
            ("src/Services/Big.B.cs", "defn/Second"),
        ]);
        merged.Outcomes.Values.Should().Contain("killed").And.Contain("survived");
        merged.Outcomes.Keys.Should().NotContain(k => k.Contains("\"+\",\"-\"", StringComparison.Ordinal) && k.Contains("Big.A.cs", StringComparison.Ordinal));
    }

    /// <summary>
    /// Running with <c>--lines</c> preserves prior forms and outcomes outside the selected lines.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void PreservesFormsAndOutcomesOutsideSelectedLines()
    {
        string file = WriteFile(
            "src/Demo/Two.cs",
            "namespace Demo;\n\npublic class Two\n{\n    public int First(int v)\n    {\n        return v + 1;\n    }\n\n    public int Second(int v)\n    {\n        return v + 2;\n    }\n}\n");

        MutationCatalog catalog = new();
        SnapshotStore store = new();
        SnapshotBuilder builder = new(store);
        SourceAnalysis initial = catalog.Analyze(file);

        builder.WriteRunSnapshot(
            _tempDir,
            file,
            initial,
            CliArgumentsParser.Parse(["src/Demo/Two.cs"]),
            [.. initial.Sites.Select((s, i) => new MutationResult(s, true, 5, false, i, initial.Sites.Count))]);

        // Re-run only line 7 (First) with a surviving outcome; Second (lines 10-13) must stay killed.
        CliArguments lineArgs = CliArgumentsParser.Parse(["src/Demo/Two.cs", "--lines", "7"]);
        List<MutationSite> lineSevenSites = [.. initial.Sites.Where(s => s.LineNumber == 7)];
        builder.WriteRunSnapshot(
            _tempDir,
            file,
            initial,
            lineArgs,
            [.. lineSevenSites.Select((s, i) => new MutationResult(s, false, 5, false, i, lineSevenSites.Count))]);

        NamespaceSnapshot snapshot = EdnSnapshotCodec.TryDeserialize(
            File.ReadAllText(SnapshotPaths.SnapshotFilePath(_tempDir, "Demo.Two")))!;

        snapshot.Forms.Should().HaveCount(2);
        snapshot.Forms.Single(f => f.Id == "defn/First").Survived.Should().BeGreaterThan(0);
        snapshot.Forms.Single(f => f.Id == "defn/Second").Killed.Should().BeGreaterThan(0);
        snapshot.Forms.Single(f => f.Id == "defn/Second").Survived.Should().Be(0);
    }

    /// <summary>
    /// A scoped run after line shifts replaces the selected form once and preserves the other form.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void PreservesUnselectedFormWhenSourceLinesShift()
    {
        string file = WriteFile(
            "src/Demo/Two.cs",
            "namespace Demo;\n\npublic class Two\n{\n    public int First(int v) => v + 1;\n    public int Second(int v) => v + 2;\n}\n");

        MutationCatalog catalog = new();
        SnapshotBuilder builder = new(new SnapshotStore());
        SourceAnalysis initial = catalog.Analyze(file);

        builder.WriteRunSnapshot(
            _tempDir,
            file,
            initial,
            CliArgumentsParser.Parse(["src/Demo/Two.cs"]),
            [.. initial.Sites.Select((site, index) => new MutationResult(site, true, 5, false, index, initial.Sites.Count))]);

        string shiftedSource = "// inserted line 1\n// inserted line 2\n// inserted line 3\n// inserted line 4\n// inserted line 5\n"
            + File.ReadAllText(file);
        WriteFile("src/Demo/Two.cs", shiftedSource);
        SourceAnalysis shifted = catalog.Analyze(file);
        AnalyzedForm first = shifted.Forms.Should().ContainSingle(form => form.Id == "defn/First").Subject;
        List<MutationSite> firstSites = [.. shifted.Sites.Where(site => site.FormKey == first.Key)];
        string firstLine = first.StartLine.ToString(System.Globalization.CultureInfo.InvariantCulture);

        builder.WriteRunSnapshot(
            _tempDir,
            file,
            shifted,
            CliArgumentsParser.Parse(["src/Demo/Two.cs", "--lines", firstLine]),
            [.. firstSites.Select((site, index) => new MutationResult(site, false, 5, false, index, firstSites.Count))]);

        NamespaceSnapshot snapshot = EdnSnapshotCodec.TryDeserialize(
            File.ReadAllText(SnapshotPaths.SnapshotFilePath(_tempDir, "Demo.Two")))!;

        snapshot.Forms.Should().HaveCount(2);
        snapshot.Forms.Select(form => form.Id).Should().BeEquivalentTo("defn/First", "defn/Second");
        snapshot.Forms.Single(form => form.Id == "defn/First").Survived.Should().BeGreaterThan(0);
        snapshot.Forms.Single(form => form.Id == "defn/Second").Killed.Should().BeGreaterThan(0);
        string[] oldFirstSiteIds = [.. initial.Sites
            .Where(site => site.FormId == "defn/First")
            .Select(site => SiteIdentity.Format(_tempDir, site))];
        string[] oldSecondSiteIds = [.. initial.Sites
            .Where(site => site.FormId == "defn/Second")
            .Select(site => SiteIdentity.Format(_tempDir, site))];
        snapshot.Outcomes.Keys.Should().Contain(oldSecondSiteIds);
        snapshot.Outcomes.Keys.Should().NotContain(oldFirstSiteIds);
        snapshot.Outcomes.Values.Should().Contain("survived").And.Contain("killed");
    }

    /// <summary>
    /// Scoped updates distinguish overloaded forms by their hashes when their display ids match.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void ReconcilesUnchangedOverloadsByHash()
    {
        string file = WriteFile(
            "src/Demo/Overloads.cs",
            "namespace Demo;\n\npublic class Overloads\n{\n    public int Calculate(int value) => value + 1;\n    public int Calculate(int value, int offset) => value + offset;\n}\n");

        MutationCatalog catalog = new();
        SnapshotBuilder builder = new(new SnapshotStore());
        SourceAnalysis initial = catalog.Analyze(file);
        builder.WriteRunSnapshot(
            _tempDir,
            file,
            initial,
            CliArgumentsParser.Parse(["src/Demo/Overloads.cs"]),
            [.. initial.Sites.Select((site, index) => new MutationResult(site, true, 5, false, index, initial.Sites.Count))]);

        AnalyzedForm selected = initial.Forms.Should().ContainSingle(form => form.StartLine == 6).Subject;
        List<MutationSite> selectedSites = [.. initial.Sites.Where(site => site.FormKey == selected.Key)];
        builder.WriteRunSnapshot(
            _tempDir,
            file,
            initial,
            CliArgumentsParser.Parse(["src/Demo/Overloads.cs", "--lines", selected.StartLine.ToString(System.Globalization.CultureInfo.InvariantCulture)]),
            [.. selectedSites.Select((site, index) => new MutationResult(site, false, 5, false, index, selectedSites.Count))]);

        NamespaceSnapshot snapshot = EdnSnapshotCodec.TryDeserialize(
            File.ReadAllText(SnapshotPaths.SnapshotFilePath(_tempDir, "Demo.Overloads")))!;

        snapshot.Forms.Should().HaveCount(2);
        snapshot.Forms.Should().ContainSingle(form => form.Id == selected.Id && form.Line == selected.StartLine && form.Survived > 0);
        snapshot.Forms.Should().ContainSingle(form => form.Id == selected.Id && form.Line == 5 && form.Killed > 0);
    }

    /// <summary>
    /// Scoped updates fail visibly when changed overloads cannot be matched safely.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void RejectsAmbiguousChangedOverloads()
    {
        string file = WriteFile(
            "src/Demo/Overloads.cs",
            "namespace Demo;\n\npublic class Overloads\n{\n    public int Calculate(int value) => value + 1;\n    public int Calculate(int value, int offset) => value + offset;\n}\n");

        MutationCatalog catalog = new();
        SnapshotBuilder builder = new(new SnapshotStore());
        SourceAnalysis initial = catalog.Analyze(file);
        builder.WriteRunSnapshot(
            _tempDir,
            file,
            initial,
            CliArgumentsParser.Parse(["src/Demo/Overloads.cs"]),
            [.. initial.Sites.Select((site, index) => new MutationResult(site, true, 5, false, index, initial.Sites.Count))]);

        WriteFile(
            "src/Demo/Overloads.cs",
            "namespace Demo;\n\npublic class Overloads\n{\n    public int Calculate(int value) => value - 1;\n    public int Calculate(int value, int offset) => value - offset;\n}\n");
        SourceAnalysis changed = catalog.Analyze(file);
        AnalyzedForm selected = changed.Forms.Should().ContainSingle(form => form.StartLine == 5).Subject;
        List<MutationSite> selectedSites = [.. changed.Sites.Where(site => site.FormKey == selected.Key)];

        Action update = () => builder.WriteRunSnapshot(
            _tempDir,
            file,
            changed,
            CliArgumentsParser.Parse(["src/Demo/Overloads.cs", "--lines", selected.StartLine.ToString(System.Globalization.CultureInfo.InvariantCulture)]),
            [.. selectedSites.Select((site, index) => new MutationResult(site, false, 5, false, index, selectedSites.Count))]);

        update.Should().Throw<InvalidOperationException>().WithMessage("*Calculate*ambiguous*");
    }

    /// <summary>
    /// Removing all forms for a namespace from its source file deletes the now-empty snapshot file.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void DeletesEmptySnapshotWhenNamespaceHasNoFormsOrOutcomes()
    {
        string file = WriteFile(
            "src/Demo/Temp.cs",
            "namespace Demo;\n\npublic class Temp\n{\n    public int Go() => 1;\n}\n");

        MutationCatalog catalog = new();
        SnapshotStore store = new();
        SnapshotBuilder builder = new(store);

        SourceAnalysis initial = catalog.Analyze(file);
        builder.WriteRunSnapshot(
            _tempDir,
            file,
            initial,
            CliArgumentsParser.Parse(["src/Demo/Temp.cs"]),
            [new MutationResult(initial.Sites[0], true, 5, false, 0, 1)]);

        string snapshotPath = SnapshotPaths.SnapshotFilePath(_tempDir, "Demo.Temp");
        File.Exists(snapshotPath).Should().BeTrue();

        // Replace file contents with another namespace so Demo.Temp has zero forms and zero outcomes.
        WriteFile(
            "src/Demo/Temp.cs",
            "namespace Demo;\n\npublic class Other\n{\n    public int Stay() => 0;\n}\n");
        SourceAnalysis moved = catalog.Analyze(file);
        builder.WriteRunSnapshot(
            _tempDir,
            file,
            moved,
            CliArgumentsParser.Parse(["src/Demo/Temp.cs"]),
            [new MutationResult(moved.Sites[0], true, 5, false, 0, 1)]);

        File.Exists(snapshotPath).Should().BeFalse();
        File.Exists(SnapshotPaths.SnapshotFilePath(_tempDir, "Demo.Other")).Should().BeTrue();
    }

    private static string LocateFixtureRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "Fixtures", "csharp-sample");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate Fixtures/csharp-sample.");
    }

    private string WriteFile(string relativePath, string content)
    {
        string path = Path.Combine(_tempDir, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}

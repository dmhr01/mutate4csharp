namespace Microsoft.Mutate4CSharp.Tests;

using Microsoft.Mutate4CSharp;
using Microsoft.Mutate4CSharp.Analysis;
using Microsoft.Mutate4CSharp.Cli;
using Microsoft.Mutate4CSharp.Model;
using Microsoft.Mutate4CSharp.Selection;
using Microsoft.Mutate4CSharp.Snapshot;

/// <summary>
/// Exercises snapshot-based per-site differential selection (<see cref="DifferentialSelector"/>)
/// across all specified states: no snapshot, unchanged killed sites skipped, previously survived
/// sites retried, changed/new forms rerun, <c>--since-last-run</c>, <c>--mutate-all</c>,
/// <c>--lines</c>, overloaded methods, and <see cref="DifferentialSelector.ChangedScopeIds"/>.
/// </summary>
public sealed class DifferentialSelectorTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _sourceFile;
    private readonly SnapshotStore _store = new();
    private readonly DifferentialSelector _selector;

    /// <summary>
    /// Initializes a new instance of the <see cref="DifferentialSelectorTests"/> class.
    /// </summary>
    public DifferentialSelectorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "m4cs-diffsel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _sourceFile = Path.Combine(_tempDir, "Sample.cs");
        _selector = new DifferentialSelector(_tempDir, _store);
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

    /// <summary>No prior snapshot selects every site and reports non-differential.</summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void NoSnapshotSelectsAllSites()
    {
        SourceAnalysis analysis = WriteAndAnalyze(
            """
            namespace Demo;

            public class Sample
            {
                public bool Truthy() => true;
                public bool Same(int a, int b) => a == b;
            }
            """);

        DifferentialSelection selection = _selector.Select(_sourceFile, Args(), analysis);

        selection.Selected.Should().Equal(analysis.Sites);
        selection.UnchangedModule.Should().BeFalse();
        selection.ManifestExists.Should().BeFalse();
        selection.ModuleHashChanged.Should().BeFalse();
        selection.TotalMutationSites.Should().Be(2);
    }

    /// <summary>Unchanged forms whose sites were all killed skip every site.</summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void UnchangedKilledSitesAreSkipped()
    {
        SourceAnalysis analysis = WriteAndAnalyze(
            """
            namespace Demo;

            public class Sample
            {
                public bool Truthy() => true;
                public bool Same(int a, int b) => a == b;
            }
            """);
        SaveRun(analysis, CliArgumentsParser.Parse(["Sample.cs"]), killedPredicate: _ => true);

        DifferentialSelection selection = _selector.Select(_sourceFile, Args(), analysis);

        selection.Selected.Should().BeEmpty();
        selection.UnchangedModule.Should().BeTrue();
        selection.ManifestExists.Should().BeTrue();
        selection.ModuleHashChanged.Should().BeFalse();
    }

    /// <summary>
    /// In an unchanged form with one killed site and one previously surviving site, only the
    /// survivor is re-selected while the killed site is skipped.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void UnchangedFormRetriesPreviousSurvivorAndSkipsKilledSite()
    {
        SourceAnalysis analysis = WriteAndAnalyze(
            """
            namespace Demo;

            public class Sample
            {
                public bool Both(int a) => a > 0 && a == 1;
            }
            """);
        SaveRun(
            analysis,
            CliArgumentsParser.Parse(["Sample.cs"]),
            killedPredicate: site => site.OriginalText == ">");

        DifferentialSelection selection = _selector.Select(_sourceFile, Args(), analysis);

        selection.UnchangedModule.Should().BeFalse();
        selection.ManifestExists.Should().BeTrue();
        selection.ModuleHashChanged.Should().BeFalse();
        selection.Selected.Select(s => s.OriginalText).Should().Equal(["&&", "0", "==", "1"]);
    }

    /// <summary>
    /// Changed and new forms select all their sites while unchanged killed forms remain skipped.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void ChangedAndNewFormsAreSelectedWhileUnchangedKilledFormIsSkipped()
    {
        SourceAnalysis baseline = WriteAndAnalyze(
            """
            namespace Demo;

            public class Sample
            {
                public bool Same(int a, int b) => a == b;
                public bool Truthy() => true;
            }
            """);
        SaveRun(baseline, CliArgumentsParser.Parse(["Sample.cs"]), killedPredicate: _ => true);

        SourceAnalysis updated = WriteAndAnalyze(
            """
            namespace Demo;

            public class Sample
            {
                public bool Same(int a, int b) => a == b;
                public bool Truthy() => false;
                public bool BrandNew() => true;
            }
            """);

        DifferentialSelection selection = _selector.Select(_sourceFile, Args(), updated);

        selection.Selected.Select(s => s.FormId).Should().Equal(["defn/Truthy", "defn/BrandNew"]);
        selection.UnchangedModule.Should().BeFalse();
        selection.ManifestExists.Should().BeTrue();
        selection.ModuleHashChanged.Should().BeTrue();
        selection.TotalMutationSites.Should().Be(3);
        selection.ChangedMutationSites.Should().Be(2);
        selection.DifferentialSurfaceArea.Should().Be(1);
        selection.ManifestViolatingSurfaceArea.Should().Be(1);
    }

    /// <summary>
    /// <c>--lines</c> without <c>--since-last-run</c> bypasses differential filtering.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void LinesWithoutSinceLastRunSelectsAllSites()
    {
        SourceAnalysis analysis = WriteAndAnalyze(
            """
            namespace Demo;

            public class Sample
            {
                public bool Truthy() => true;
            }
            """);
        SaveRun(analysis, CliArgumentsParser.Parse(["Sample.cs"]), killedPredicate: _ => true);

        DifferentialSelection selection =
            _selector.Select(_sourceFile, Args(lines: new HashSet<int> { 5 }), analysis);

        selection.Selected.Should().Equal(analysis.Sites);
        selection.ManifestExists.Should().BeFalse();
    }

    /// <summary>
    /// <c>--since-last-run</c> with <c>--lines</c> applies snapshot differential selection.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void SinceLastRunWithLinesAppliesSnapshotSelection()
    {
        SourceAnalysis baseline = WriteAndAnalyze(
            """
            namespace Demo;

            public class Sample
            {
                public bool Same(int a, int b) => a == b;
                public bool Truthy() => true;
            }
            """);
        SaveRun(baseline, CliArgumentsParser.Parse(["Sample.cs"]), killedPredicate: _ => true);

        SourceAnalysis updated = WriteAndAnalyze(
            """
            namespace Demo;

            public class Sample
            {
                public bool Same(int a, int b) => a == b;
                public bool Truthy() => false;
            }
            """);

        DifferentialSelection selection = _selector.Select(
            _sourceFile, Args(sinceLastRun: true, lines: new HashSet<int> { 6 }), updated);

        selection.Selected.Should().ContainSingle().Which.FormId.Should().Be("defn/Truthy");
        selection.ManifestExists.Should().BeTrue();
    }

    /// <summary>
    /// <c>--mutate-all</c> ignores snapshots and selects every site.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void MutateAllIgnoresSnapshots()
    {
        SourceAnalysis analysis = WriteAndAnalyze(
            """
            namespace Demo;

            public class Sample
            {
                public bool Truthy() => true;
            }
            """);
        SaveRun(analysis, CliArgumentsParser.Parse(["Sample.cs"]), killedPredicate: _ => true);

        DifferentialSelection selection = _selector.Select(_sourceFile, Args(mutateAll: true), analysis);

        selection.Selected.Should().Equal(analysis.Sites);
        selection.ManifestExists.Should().BeFalse();
        selection.UnchangedModule.Should().BeFalse();
    }

    /// <summary>
    /// Overloaded methods sharing <c>defn/Add</c> keep independent hash matching: modifying one
    /// overload leaves the unchanged killed overload skipped.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void OverloadedMethodsMatchByIndependentHashes()
    {
        SourceAnalysis baseline = WriteAndAnalyze(
            """
            namespace Demo;

            public class Calc
            {
                public int Add(int a) => a + 1;
                public int Add(int a, int b) => a + b;
            }
            """);
        SaveRun(baseline, CliArgumentsParser.Parse(["Sample.cs"]), killedPredicate: _ => true);

        SourceAnalysis updated = WriteAndAnalyze(
            """
            namespace Demo;

            public class Calc
            {
                public int Add(int a) => a + 1;
                public int Add(int a, int b) => a - b;
            }
            """);

        DifferentialSelection selection = _selector.Select(_sourceFile, Args(), updated);

        selection.Selected.Should().ContainSingle().Which.OriginalText.Should().Be("-");
    }

    /// <summary>
    /// Adding a new overload of an existing member name classifies the new form as new (not
    /// modified) while the unchanged prior overload stays skipped.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void NewlyAddedOverloadCountsAsNewNotModified()
    {
        SourceAnalysis baseline = WriteAndAnalyze(
            """
            namespace Demo;

            public class Calc
            {
                public int Add(int a) => a + 1;
            }
            """);
        SaveRun(baseline, CliArgumentsParser.Parse(["Sample.cs"]), killedPredicate: _ => true);

        SourceAnalysis updated = WriteAndAnalyze(
            """
            namespace Demo;

            public class Calc
            {
                public int Add(int a) => a + 1;
                public int Add(int a, int b) => a + b;
            }
            """);

        DifferentialSelection selection = _selector.Select(_sourceFile, Args(), updated);

        selection.Selected.Should().ContainSingle().Which.OriginalText.Should().Be("+");
        selection.Selected.Should().ContainSingle().Which.FormId.Should().Be("defn/Add");
        selection.DifferentialSurfaceArea.Should().Be(1);
        selection.ManifestViolatingSurfaceArea.Should().Be(0);
        selection.ChangedMutationSites.Should().Be(1);
        selection.ModuleHashChanged.Should().BeTrue();
        selection.UnchangedModule.Should().BeFalse();
    }

    /// <summary>
    /// <see cref="DifferentialSelector.ChangedScopeIds"/> returns scope ids belonging to new or
    /// changed forms for <c>--scan</c>.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void ChangedScopeIdsMarksSitesInChangedAndNewForms()
    {
        SourceAnalysis baseline = WriteAndAnalyze(
            """
            namespace Demo;

            public class Sample
            {
                public bool Truthy() => true;
                public bool Same(int a, int b) => a == b;
            }
            """);
        SaveRun(baseline, CliArgumentsParser.Parse(["Sample.cs"]), killedPredicate: _ => true);

        SourceAnalysis updated = WriteAndAnalyze(
            """
            namespace Demo;

            public class Sample
            {
                public bool Truthy() => false;
                public bool Same(int a, int b) => a == b;
                public bool Added() => true;
            }
            """);

        IReadOnlySet<string> changed = _selector.ChangedScopeIds(_sourceFile, updated);

        changed.Should().BeEquivalentTo(
        [
            updated.Sites[0].ScopeId,
            updated.Sites[2].ScopeId,
        ]);
    }

    private static CliArguments Args(
        bool mutateAll = false,
        bool sinceLastRun = false,
        IReadOnlySet<int>? lines = null)
    {
        return CliArgumentsParser.Parse(["Sample.cs"]) with
        {
            MutateAll = mutateAll,
            SinceLastRun = sinceLastRun,
            Lines = lines ?? new HashSet<int>(),
        };
    }

    private SourceAnalysis WriteAndAnalyze(string source)
    {
        File.WriteAllText(_sourceFile, source);
        return new MutationCatalog().Analyze(_sourceFile);
    }

    private void SaveRun(
        SourceAnalysis analysis,
        CliArguments parsed,
        Func<MutationSite, bool> killedPredicate)
    {
        List<MutationResult> results =
        [
            .. analysis.Sites.Select((site, index) =>
                new MutationResult(site, killedPredicate(site), 5, false, index, analysis.Sites.Count)),
        ];
        new SnapshotBuilder(_store).WriteRunSnapshot(_tempDir, _sourceFile, analysis, parsed, results);
    }
}

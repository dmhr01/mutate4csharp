namespace Microsoft.Mutate4CSharp.Tests;

using Microsoft.Mutate4CSharp.Coverage;
using Microsoft.Mutate4CSharp.Exec;
using Microsoft.Mutate4CSharp.Model;
using Microsoft.Mutate4CSharp.Project;

/// <summary>
/// Counterpart of mutate4java's <c>CoverageRunnerTest</c>, re-expressed as a fast unit test: where
/// mutate4java drove a real Maven+JaCoCo run through a live <c>ProcessCommandExecutor</c>, the port
/// injects a stub <see cref="ICommandExecutor"/> that writes coverlet-shaped fixtures (a
/// <c>coverage.cobertura.xml</c> under a GUID subdirectory and a <c>.trx</c>) instead of spawning
/// <c>dotnet test</c>. It asserts the same behaviors — fresh refresh, reuse, and missing-reuse — plus
/// the C#/coverlet adaptations: the <c>--collect</c> command shape, the DD3 working directory and
/// explicit test-project target, the deterministic-source-paths control, run-local results and
/// project-scoped reuse, and the DD2(b) executed-test count. The real-coverlet reconciliation is the
/// T16 integration test.
/// </summary>
public sealed class CoverageRunnerTests : IDisposable
{
    private static readonly DateTime OlderWriteTimeUtc = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly string _workspaceRoot;
    private readonly string _testProjectDirectory;
    private readonly string _testProjectFile;
    private readonly string _legacyResultsDirectory;
    private readonly ModuleResolution _module;

    /// <summary>
    /// Initializes a new instance of the <see cref="CoverageRunnerTests"/> class, creating a
    /// per-test temporary test-project directory that backs the resolved module and doubles as the
    /// coverage report's <c>&lt;source&gt;</c> base.
    /// </summary>
    public CoverageRunnerTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "m4cs-coverage-runner-" + Guid.NewGuid().ToString("N"));
        _testProjectDirectory = Path.Combine(_workspaceRoot, "tests", "Demo.Tests");
        Directory.CreateDirectory(_testProjectDirectory);
        _testProjectFile = Path.Combine(_testProjectDirectory, "Demo.Tests.csproj");
        _legacyResultsDirectory = Path.Combine(_testProjectDirectory, "TestResults");
        _module = ModuleResolution.Resolved(
            "Demo", Path.Combine(_testProjectDirectory, "Demo.csproj"), _testProjectFile);
    }

    /// <summary>
    /// Deletes the per-test temporary directory.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(_workspaceRoot))
        {
            Directory.Delete(_workspaceRoot, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// The fresh run invokes <c>dotnet test</c> with the <c>--collect</c> coverage collector, the
    /// explicit test-project target, the DD3 working directory (the test project's own directory), the
    /// deterministic-source-paths control, the TRX logger, and the coverage timeout; it captures the
    /// baseline, parses the produced report, and reads the executed-test count.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void RefreshInvokesCollectRunWithDd3WorkingDirectoryAndParsesReport()
    {
        RecordingCommandExecutor executor = new(exitCode: 0, onRun: results =>
        {
            Directory.Exists(results).Should().BeTrue();
            WriteCoberturaReport(results, coveredLine: 5, hits: 3);
            WriteTrx(results, executed: 3);
        });

        CoverageRun run = new CoverageRunner(_workspaceRoot, executor).GenerateCoverage(_module);

        executor.Invocations.Should().Be(1);
        executor.LastWorkingDirectory.Should().Be(_testProjectDirectory);
        executor.LastTimeoutMillis.Should().Be(300_000L);
        executor.LastCommand.Should().ContainInOrder("dotnet", "test", _testProjectFile);
        executor.LastCommand.Should().Contain("--collect:XPlat Code Coverage");
        executor.LastCommand.Should().Contain("-p:DeterministicSourcePaths=false");
        Directory.GetParent(executor.LastResultsDirectory)!.Parent!.FullName
            .Should().Be(Path.Combine(_workspaceRoot, ".metrics", "mutate-coverage"));
        executor.LastCommand.Should().ContainInOrder("--logger", "trx");
        executor.LastCommand.Should().ContainInOrder("--filter", "type!=IntegrationTests&Category!=no-mutate");

        run.Reused.Should().BeFalse();
        run.ReportAvailable.Should().BeTrue();
        run.Baseline.Should().NotBeNull();
        run.Baseline!.ExitCode.Should().Be(0);
        run.Report.Covers(Key("Sample.cs"), 5).Should().BeTrue();
        run.ExecutedTestCount.Should().Be(3);
    }

    /// <summary>
    /// When the current run writes several reports and TRX files, the newest of each is parsed.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void RefreshParsesTheNewestCoberturaReportAndTrxWithinTheRun()
    {
        RecordingCommandExecutor executor = new(exitCode: 0, onRun: results =>
        {
            WriteCoberturaReport(results, coveredLine: 5, hits: 3, writeTimeUtc: OlderWriteTimeUtc);
            WriteCoberturaReport(results, coveredLine: 5, hits: 0, writeTimeUtc: OlderWriteTimeUtc.AddMinutes(5));
            WriteTrx(Path.Combine(results, "old"), executed: 3, writeTimeUtc: OlderWriteTimeUtc);
            WriteTrx(Path.Combine(results, "new"), executed: 7, writeTimeUtc: OlderWriteTimeUtc.AddMinutes(5));
        });

        CoverageRun run = new CoverageRunner(_workspaceRoot, executor).GenerateCoverage(_module);

        run.ReportAvailable.Should().BeTrue();
        run.Report.Covers(Key("Sample.cs"), 5).Should().BeFalse();
        run.ExecutedTestCount.Should().Be(7);
    }

    /// <summary>
    /// Neither legacy nor earlier tool-owned results may supply XML or TRX to this run, even if
    /// newer by timestamp or linked into the current run. Both sets of files remain intact.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("type", "UnitTests")]
    public void RefreshIgnoresAndPreservesExistingResults(bool writesCurrentResults)
    {
        DateTime later = OlderWriteTimeUtc.AddMinutes(5);
        string legacyReport = WriteCoberturaReport(_legacyResultsDirectory, coveredLine: 11, hits: 1, writeTimeUtc: later);
        string legacyTrx = WriteTrx(_legacyResultsDirectory, executed: 17, writeTimeUtc: later);
        byte[] legacyReportBytes = File.ReadAllBytes(legacyReport);
        byte[] legacyTrxBytes = File.ReadAllBytes(legacyTrx);

        RecordingCommandExecutor previous = new(exitCode: 0, onRun: results =>
        {
            WriteCoberturaReport(results, coveredLine: 9, hits: 1, writeTimeUtc: later);
            WriteTrx(results, executed: 23, writeTimeUtc: later);
        });
        new CoverageRunner(_workspaceRoot, previous).GenerateCoverage(_module);
        string previousReport = Directory.EnumerateFiles(
            previous.LastResultsDirectory, "coverage.cobertura.xml", SearchOption.AllDirectories).Single();
        string previousTrx = Path.Combine(previous.LastResultsDirectory, "run.trx");
        byte[] previousReportBytes = File.ReadAllBytes(previousReport);
        byte[] previousTrxBytes = File.ReadAllBytes(previousTrx);

        RecordingCommandExecutor executor = new(exitCode: 0, onRun: results =>
        {
            if (!OperatingSystem.IsWindows())
            {
                Directory.CreateSymbolicLink(Path.Combine(results, "linked-results"), _legacyResultsDirectory);
                File.CreateSymbolicLink(Path.Combine(results, "linked.trx"), previousTrx);
            }

            if (writesCurrentResults)
            {
                WriteCoberturaReport(results, coveredLine: 5, hits: 1, writeTimeUtc: OlderWriteTimeUtc);
                WriteTrx(results, executed: 3, writeTimeUtc: OlderWriteTimeUtc);
            }
        });

        CoverageRun run = new CoverageRunner(_workspaceRoot, executor).GenerateCoverage(_module);

        executor.LastResultsDirectory.Should().NotBe(previous.LastResultsDirectory);
        Path.GetDirectoryName(executor.LastResultsDirectory).Should().Be(Path.GetDirectoryName(previous.LastResultsDirectory));
        run.ReportAvailable.Should().Be(writesCurrentResults);
        run.Report.Covers(Key("Sample.cs"), 5).Should().Be(writesCurrentResults);
        run.Report.Covers(Key("Sample.cs"), 9).Should().BeFalse();
        run.Report.Covers(Key("Sample.cs"), 11).Should().BeFalse();
        run.ExecutedTestCount.Should().Be(writesCurrentResults ? 3 : 0);
        File.ReadAllBytes(legacyReport).Should().Equal(legacyReportBytes);
        File.ReadAllBytes(legacyTrx).Should().Equal(legacyTrxBytes);
        File.ReadAllBytes(previousReport).Should().Equal(previousReportBytes);
        File.ReadAllBytes(previousTrx).Should().Equal(previousTrxBytes);
    }

    /// <summary>
    /// The DD2(b) executed-test count is read from the produced TRX, including the fail-fast case of
    /// zero executed tests.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void RefreshReadsZeroExecutedTestCountFromTrx()
    {
        RecordingCommandExecutor executor = new(exitCode: 0, onRun: results =>
        {
            WriteCoberturaReport(results, coveredLine: 5, hits: 1);
            WriteTrx(results, executed: 0);
        });

        CoverageRun run = new CoverageRunner(_workspaceRoot, executor).GenerateCoverage(_module);

        run.ExecutedTestCount.Should().Be(0);
    }

    /// <summary>
    /// A fresh run that produces no TRX fails closed to a zero executed-test count (which escalates to
    /// DD2(b) downstream) rather than throwing.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void RefreshWithoutTrxFailsClosedToZeroExecutedTestCount()
    {
        RecordingCommandExecutor executor = new(exitCode: 0, onRun: results =>
            WriteCoberturaReport(results, coveredLine: 5, hits: 1));

        CoverageRun run = new CoverageRunner(_workspaceRoot, executor).GenerateCoverage(_module);

        run.ExecutedTestCount.Should().Be(0);
    }

    /// <summary>
    /// A failing coverage command yields the baseline exit code, no available report, and an empty
    /// report — faithful to mutate4java parsing coverage only when the run succeeds.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void RefreshWithFailingRunReportsEmptyCoverageAndBaselineExitCode()
    {
        RecordingCommandExecutor executor = new(exitCode: 1, onRun: results =>
            WriteCoberturaReport(results, coveredLine: 5, hits: 3));

        CoverageRun run = new CoverageRunner(_workspaceRoot, executor).GenerateCoverage(_module);

        run.Baseline.Should().NotBeNull();
        run.Baseline!.ExitCode.Should().Be(1);
        run.ReportAvailable.Should().BeFalse();
        run.Report.Covers(Key("Sample.cs"), 5).Should().BeFalse();
    }

    /// <summary>
    /// Reuse selects the newest report for the selected project before consulting legacy results,
    /// even when a legacy report is newer.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void ReusePrefersNewestReportForTheSelectedTestProject()
    {
        WriteCoberturaReport(_legacyResultsDirectory, coveredLine: 11, hits: 1, writeTimeUtc: OlderWriteTimeUtc.AddDays(1));
        RecordingCommandExecutor earlier = new(exitCode: 0, onRun: results =>
            WriteCoberturaReport(results, coveredLine: 5, hits: 1, writeTimeUtc: OlderWriteTimeUtc));
        RecordingCommandExecutor latest = new(exitCode: 0, onRun: results =>
            WriteCoberturaReport(results, coveredLine: 9, hits: 1, writeTimeUtc: OlderWriteTimeUtc.AddHours(1)));
        new CoverageRunner(_workspaceRoot, latest).GenerateCoverage(_module);
        new CoverageRunner(_workspaceRoot, earlier).GenerateCoverage(_module);
        string newestReport = Directory.EnumerateFiles(
            latest.LastResultsDirectory, "coverage.cobertura.xml", SearchOption.AllDirectories).Single();
        byte[] before = File.ReadAllBytes(newestReport);
        DateTime writeTime = File.GetLastWriteTimeUtc(newestReport);

        ModuleResolution selected = OperatingSystem.IsWindows()
            ? ModuleResolution.Resolved(_module.ProjectName!, _module.ProjectFile!, _testProjectFile.ToUpperInvariant())
            : _module;
        CoverageRun run = ReuseCoverage(selected);

        run.Baseline.Should().BeNull();
        run.Reused.Should().BeTrue();
        run.ReportAvailable.Should().BeTrue();
        run.ExecutedTestCount.Should().Be(0);
        run.Report.Covers(Key("Sample.cs"), 5).Should().BeFalse();
        run.Report.Covers(Key("Sample.cs"), 9).Should().BeTrue();
        run.Report.Covers(Key("Sample.cs"), 11).Should().BeFalse();
        File.ReadAllBytes(newestReport).Should().Equal(before);
        File.GetLastWriteTimeUtc(newestReport).Should().Be(writeTime);
    }

    /// <summary>Legacy results are a read-only fallback when there is no tool-owned report.</summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void ReuseFallsBackToLegacyReportWithoutRewritingIt()
    {
        string report = WriteCoberturaReport(_legacyResultsDirectory, coveredLine: 5, hits: 3);
        byte[] before = File.ReadAllBytes(report);
        DateTime writeTime = File.GetLastWriteTimeUtc(report);

        CoverageRun run = ReuseCoverage(_module);

        run.Baseline.Should().BeNull();
        run.Reused.Should().BeTrue();
        run.ReportAvailable.Should().BeTrue();
        run.ExecutedTestCount.Should().Be(0);
        run.Report.Covers(Key("Sample.cs"), 5).Should().BeTrue();
        File.ReadAllBytes(report).Should().Equal(before);
        File.GetLastWriteTimeUtc(report).Should().Be(writeTime);
        Directory.Exists(Path.Combine(_workspaceRoot, ".metrics")).Should().BeFalse();
    }

    /// <summary>
    /// A report under a different test project with the same file name cannot provide coverage.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void ReuseWithOnlyAnotherProjectsReportTreatsSitesAsUncovered()
    {
        ModuleResolution other = ModuleResolution.Resolved(
            _module.ProjectName!, _module.ProjectFile!, Path.Combine(_workspaceRoot, "other", "Demo.Tests.csproj"));
        RecordingCommandExecutor executor = new(exitCode: 0, onRun: results =>
            WriteCoberturaReport(results, coveredLine: 5, hits: 1));
        new CoverageRunner(_workspaceRoot, executor).GenerateCoverage(other);

        CoverageRun run = ReuseCoverage(_module);

        run.Baseline.Should().BeNull();
        run.Reused.Should().BeTrue();
        run.ReportAvailable.Should().BeFalse();
        run.Report.Covers(Key("Sample.cs"), 5).Should().BeFalse();
    }

    private CoverageRun ReuseCoverage(ModuleResolution module)
    {
        RecordingCommandExecutor executor = new(exitCode: 0, onRun: _ =>
            throw new InvalidOperationException("Executor must not run on the reuse path."));

        CoverageRun run = new CoverageRunner(_workspaceRoot, executor).GenerateCoverage(module, reuseCoverage: true);

        executor.Invocations.Should().Be(0);
        return run;
    }

    private string Key(string relativePath)
    {
        return CoberturaLineCoverageParser.NormalizeSourcePath(Path.Combine(_testProjectDirectory, relativePath));
    }

    private string WriteCoberturaReport(string resultsDirectory, int coveredLine, int hits, DateTime? writeTimeUtc = null)
    {
        string reportDirectory = Path.Combine(resultsDirectory, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(reportDirectory);
        string reportFile = Path.Combine(reportDirectory, "coverage.cobertura.xml");
        File.WriteAllText(reportFile, CoberturaXml(_testProjectDirectory, coveredLine, hits));
        if (writeTimeUtc is not null)
        {
            File.SetLastWriteTimeUtc(reportFile, writeTimeUtc.Value);
        }

        return reportFile;
    }

    private static string WriteTrx(string resultsDirectory, int executed, DateTime? writeTimeUtc = null)
    {
        Directory.CreateDirectory(resultsDirectory);
        string trxFile = Path.Combine(resultsDirectory, "run.trx");
        File.WriteAllText(trxFile, TrxXml(executed));
        if (writeTimeUtc is not null)
        {
            File.SetLastWriteTimeUtc(trxFile, writeTimeUtc.Value);
        }

        return trxFile;
    }

    private static string CoberturaXml(string sourceBase, int line, int hits)
    {
        string xml =
            $"""
             <?xml version="1.0" encoding="utf-8"?>
             <coverage version="1.9">
               <sources>
                 <source>{sourceBase}</source>
               </sources>
               <packages>
                 <package name="Demo">
                   <classes>
                     <class name="Demo.Sample" filename="Sample.cs">
                       <lines>
                         <line number="{line}" hits="{hits}" branch="False" />
                       </lines>
                     </class>
                   </classes>
                 </package>
               </packages>
             </coverage>
             """;
        return xml;
    }

    private static string TrxXml(int executed)
    {
        string xml =
            $"""
             <?xml version="1.0" encoding="UTF-8"?>
             <TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
               <ResultSummary outcome="Completed">
                 <Counters total="{executed}" executed="{executed}" passed="{executed}" failed="0" />
               </ResultSummary>
             </TestRun>
             """;
        return xml;
    }

    private sealed class RecordingCommandExecutor : ICommandExecutor
    {
        private readonly int _exitCode;
        private readonly Action<string> _onRun;

        public RecordingCommandExecutor(int exitCode, Action<string> onRun)
        {
            _exitCode = exitCode;
            _onRun = onRun;
        }

        public int Invocations { get; private set; }

        public IReadOnlyList<string> LastCommand { get; private set; } = [];

        public string LastWorkingDirectory { get; private set; } = string.Empty;

        public long LastTimeoutMillis { get; private set; }

        public string LastResultsDirectory { get; private set; } = string.Empty;

        public CommandResult Run(IReadOnlyList<string> command, string workingDirectory)
        {
            return Run(command, workingDirectory, 0L);
        }

        public CommandResult Run(IReadOnlyList<string> command, string workingDirectory, long timeoutMillis)
        {
            Invocations++;
            LastCommand = command;
            LastWorkingDirectory = workingDirectory;
            LastTimeoutMillis = timeoutMillis;
            LastResultsDirectory = ResultsDirectoryOf(command);
            _onRun(LastResultsDirectory);
            return new CommandResult(_exitCode, "baseline output", 4321, false);
        }

        private static string ResultsDirectoryOf(IReadOnlyList<string> command)
        {
            for (int index = 0; index < command.Count - 1; index++)
            {
                if (string.Equals(command[index], "--results-directory", StringComparison.Ordinal))
                {
                    return command[index + 1];
                }
            }

            throw new InvalidOperationException("Coverage command is missing --results-directory.");
        }
    }
}

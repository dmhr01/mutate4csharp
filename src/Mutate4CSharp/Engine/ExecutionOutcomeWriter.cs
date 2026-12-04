namespace Microsoft.Mutate4CSharp.Engine;

using Microsoft.Mutate4CSharp.Model;
using Microsoft.Mutate4CSharp.Report;
using Microsoft.Mutate4CSharp.Snapshot;

/// <summary>
/// Writes the final outcome: persists per-namespace <c>.metrics/mutate/*.edn</c> snapshots (on
/// both exit <c>0</c> and exit <c>3</c>), prints the formatted report, and returns the exit code.
/// </summary>
public sealed class ExecutionOutcomeWriter
{
    private readonly string _workspaceRoot;
    private readonly TextWriter _out;
    private readonly ReportFormatter _formatter;
    private readonly SnapshotBuilder _snapshotBuilder;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecutionOutcomeWriter"/> class.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root used for snapshots and relative report paths.</param>
    /// <param name="output">The writer the report is printed to.</param>
    /// <param name="formatter">The report formatter.</param>
    /// <param name="snapshotBuilder">The snapshot builder used to persist run outcomes.</param>
    public ExecutionOutcomeWriter(
        string workspaceRoot, TextWriter output, ReportFormatter formatter, SnapshotBuilder snapshotBuilder)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(formatter);
        ArgumentNullException.ThrowIfNull(snapshotBuilder);
        _workspaceRoot = workspaceRoot;
        _out = output;
        _formatter = formatter;
        _snapshotBuilder = snapshotBuilder;
    }

    /// <summary>
    /// Persists the run's mutation snapshots, formats the report, and returns the exit code.
    /// </summary>
    /// <param name="summary">The mutation run summary.</param>
    /// <param name="analysis">The source analysis whose forms and outcomes are persisted.</param>
    /// <param name="parsed">The CLI arguments (for <c>--mutate-all</c> and <c>--lines</c>).</param>
    /// <returns>
    /// Exit code <c>0</c> when nothing survived (or nothing ran), or <c>3</c> when a mutant survived.
    /// </returns>
    public int Write(MutantResultSummary summary, SourceAnalysis analysis, CliArguments parsed)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(parsed);

        _snapshotBuilder.WriteRunSnapshot(
            _workspaceRoot, summary.SourceFile, analysis, parsed, summary.Results);

        if (summary.Results.Count == 0)
        {
            _out.Write(_formatter.Format(
                _workspaceRoot, summary.Baseline, summary.Extra, summary.Uncovered, []));
            return 0;
        }

        int exit = summary.Results.Any(result => !result.Killed && !result.TimedOut) ? 3 : 0;
        _out.Write(_formatter.Format(
            _workspaceRoot, summary.Baseline, summary.Extra, summary.Uncovered, summary.Results));
        return exit;
    }
}

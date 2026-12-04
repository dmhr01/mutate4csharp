namespace Microsoft.Mutate4CSharp.Engine;

using Microsoft.Mutate4CSharp.Analysis;
using Microsoft.Mutate4CSharp.Coverage;
using Microsoft.Mutate4CSharp.Exec;
using Microsoft.Mutate4CSharp.Project;
using Microsoft.Mutate4CSharp.Report;
using Microsoft.Mutate4CSharp.Selection;
using Microsoft.Mutate4CSharp.Snapshot;

/// <summary>
/// Assembles a <see cref="CliExecution"/> from the application-level seams (executor, coverage runner,
/// workspace manager, progress reporter) plus a shared <see cref="SnapshotStore"/>.
/// </summary>
public sealed class CliExecutionFactory
{
    /// <summary>
    /// Creates the fully wired <see cref="CliExecution"/>.
    /// </summary>
    /// <param name="workspaceRoot">The repo/workspace root.</param>
    /// <param name="output">The standard-output writer.</param>
    /// <param name="error">The standard-error writer.</param>
    /// <param name="executor">The base test executor.</param>
    /// <param name="coverageRunner">The coverage runner seam.</param>
    /// <param name="workspaceManager">The worker-workspace manager.</param>
    /// <param name="verboseProgressReporter">The reporter used when <c>--verbose</c> is set.</param>
    /// <param name="layout">The project layout.</param>
    /// <returns>The assembled execution.</returns>
    public CliExecution Create(
        string workspaceRoot,
        TextWriter output,
        TextWriter error,
        ITestCommandExecutor executor,
        ICoverageRunner coverageRunner,
        IWorkspaceManager workspaceManager,
        IProgressReporter verboseProgressReporter,
        ProjectLayout layout)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        ArgumentNullException.ThrowIfNull(workspaceManager);
        SnapshotStore snapshotStore = new();
        return new CliExecution(
            workspaceRoot,
            output,
            error,
            executor,
            coverageRunner,
            verboseProgressReporter,
            new MutationCatalog(),
            new ReportFormatter(),
            snapshotStore,
            layout,
            new DifferentialSelector(workspaceRoot, snapshotStore),
            new MutationCoverageFilter(),
            new MutationExecution(workspaceManager),
            new ScanReportFormatter(workspaceRoot));
    }
}

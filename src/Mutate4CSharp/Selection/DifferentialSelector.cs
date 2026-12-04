namespace Microsoft.Mutate4CSharp.Selection;

using Microsoft.Mutate4CSharp.Model;
using Microsoft.Mutate4CSharp.Snapshot;

/// <summary>
/// Snapshot-based per-site differential mutation selection: skips sites in unchanged-hash forms
/// whose recorded outcome in <c>.metrics/mutate/*.edn</c> is <c>:killed</c>, while re-running sites
/// in new or changed forms, previously <c>:survived</c> sites, and previously uncovered or
/// unclassified sites.
/// </summary>
public sealed class DifferentialSelector
{
    private readonly string _workspaceRoot;
    private readonly SnapshotStore _snapshotStore;

    /// <summary>
    /// Initializes a new instance of the <see cref="DifferentialSelector"/> class.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root containing <c>.metrics/mutate</c>.</param>
    /// <param name="snapshotStore">The snapshot store used to load prior outcomes and hashes.</param>
    public DifferentialSelector(string workspaceRoot, SnapshotStore snapshotStore)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        ArgumentNullException.ThrowIfNull(snapshotStore);
        _workspaceRoot = workspaceRoot;
        _snapshotStore = snapshotStore;
    }

    /// <summary>
    /// Selects the mutation sites that need testing for the given target file, CLI flags, and
    /// analysis, together with the diagnostic counts that explain the selection.
    /// </summary>
    /// <param name="sourceFile">The target source file.</param>
    /// <param name="parsed">The parsed CLI arguments.</param>
    /// <param name="analysis">The current source analysis.</param>
    /// <returns>The differential selection.</returns>
    public DifferentialSelection Select(string sourceFile, CliArguments parsed, SourceAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(sourceFile);
        ArgumentNullException.ThrowIfNull(parsed);
        ArgumentNullException.ThrowIfNull(analysis);

        if (parsed.MutateAll)
        {
            return NotDifferential(analysis);
        }

        if (!parsed.SinceLastRun && parsed.Lines.Count > 0)
        {
            return NotDifferential(analysis);
        }

        SnapshotHistory history = _snapshotStore.LoadHistory(_workspaceRoot, sourceFile);
        if (!history.Exists)
        {
            return NotDifferential(analysis);
        }

        FormChangeSets changes = history.ClassifyForms(analysis.Forms);
        IReadOnlySet<string> unchangedFormKeys = changes.UnchangedFormKeys;
        IReadOnlySet<string> modifiedFormKeys = changes.ModifiedFormKeys;
        IReadOnlySet<string> newFormKeys = changes.NewFormKeys;

        string fileKey = SnapshotPaths.NormalizeRelativePath(_workspaceRoot, sourceFile);
        List<MutationSite> selected = [];
        int differentialSurfaceArea = 0;
        int manifestViolatingSurfaceArea = 0;

        foreach (MutationSite site in analysis.Sites)
        {
            if (unchangedFormKeys.Contains(site.FormKey))
            {
                string siteId = SiteIdentity.Format(
                    fileKey,
                    site.FormNamespace,
                    site.FormId,
                    site.Start,
                    site.End,
                    site.OriginalText,
                    site.ReplacementText);
                if (!string.Equals(history.OutcomeOf(siteId), "killed", StringComparison.Ordinal))
                {
                    selected.Add(site);
                }

                continue;
            }

            if (modifiedFormKeys.Contains(site.FormKey))
            {
                manifestViolatingSurfaceArea++;
                selected.Add(site);
                continue;
            }

            if (newFormKeys.Contains(site.FormKey))
            {
                differentialSurfaceArea++;
                selected.Add(site);
                continue;
            }

            // Conservative fallback when a caller supplied synthetic sites without AnalyzedForms.
            selected.Add(site);
        }

        int changedMutationSites = differentialSurfaceArea + manifestViolatingSurfaceArea;
        bool moduleHashChanged = newFormKeys.Count > 0
            || modifiedFormKeys.Count > 0
            || history.HasRemovedFormRelativeTo(analysis.Forms);
        bool unchangedModule = !moduleHashChanged && selected.Count == 0;

        return new DifferentialSelection(
            selected,
            unchangedModule,
            ManifestExists: true,
            moduleHashChanged,
            analysis.Sites.Count,
            changedMutationSites,
            differentialSurfaceArea,
            manifestViolatingSurfaceArea);
    }

    /// <summary>
    /// Returns the scope ids belonging to forms that are new or changed relative to the snapshots —
    /// used to render <c>*</c> markers in <c>--scan</c> mode.
    /// </summary>
    /// <param name="sourceFile">The target source file.</param>
    /// <param name="analysis">The current source analysis.</param>
    /// <returns>The set of changed scope ids.</returns>
    public IReadOnlySet<string> ChangedScopeIds(string sourceFile, SourceAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(sourceFile);
        ArgumentNullException.ThrowIfNull(analysis);

        SnapshotHistory history = _snapshotStore.LoadHistory(_workspaceRoot, sourceFile);
        if (!history.Exists)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        HashSet<string> changedFormKeys = new(StringComparer.Ordinal);
        foreach (AnalyzedForm form in analysis.Forms)
        {
            if (!history.IsUnchangedForm(form.Namespace, form.Id, form.Hash))
            {
                changedFormKeys.Add(form.Key);
            }
        }

        HashSet<string> scopeIds = new(StringComparer.Ordinal);
        foreach (MutationSite site in analysis.Sites)
        {
            if (changedFormKeys.Contains(site.FormKey))
            {
                scopeIds.Add(site.ScopeId);
            }
        }

        return scopeIds;
    }

    private static DifferentialSelection NotDifferential(SourceAnalysis analysis)
    {
        return new DifferentialSelection(
            analysis.Sites,
            UnchangedModule: false,
            ManifestExists: false,
            ModuleHashChanged: false,
            analysis.Sites.Count,
            ChangedMutationSites: 0,
            DifferentialSurfaceArea: 0,
            ManifestViolatingSurfaceArea: 0);
    }
}

namespace Microsoft.Mutate4CSharp.Snapshot;

using Microsoft.Mutate4CSharp.Model;

/// <summary>
/// Builds per-namespace <see cref="SnapshotForm"/> records and <c>:outcomes</c> maps from
/// source analysis, coverage, mutant results, and prior snapshot history.
/// </summary>
public sealed class SnapshotBuilder
{
    private readonly SnapshotStore _store;

    /// <summary>
    /// Initializes a new instance of the <see cref="SnapshotBuilder"/> class.
    /// </summary>
    /// <param name="store">The snapshot store used for loading and persisting EDN snapshots.</param>
    public SnapshotBuilder(SnapshotStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <summary>
    /// Builds and writes the updated snapshots after a mutation run completes (exit <c>0</c> or
    /// <c>3</c>).
    /// </summary>
    /// <param name="workspaceRoot">The workspace root.</param>
    /// <param name="sourceFile">The analyzed source file.</param>
    /// <param name="analysis">The source analysis.</param>
    /// <param name="parsed">The CLI arguments (for <c>--mutate-all</c> and <c>--lines</c>).</param>
    /// <param name="results">The executed mutant results (empty when nothing covered ran).</param>
    public void WriteRunSnapshot(
        string workspaceRoot,
        string sourceFile,
        SourceAnalysis analysis,
        CliArguments parsed,
        IReadOnlyList<MutationResult> results)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        ArgumentNullException.ThrowIfNull(sourceFile);
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(parsed);
        ArgumentNullException.ThrowIfNull(results);

        string fileKey = SnapshotPaths.NormalizeRelativePath(workspaceRoot, sourceFile);
        SnapshotHistory prior = _store.LoadHistory(workspaceRoot, sourceFile);
        bool lineScoped = parsed.Lines.Count > 0;
        IReadOnlySet<int>? selectedLines = lineScoped ? parsed.Lines : null;

        Dictionary<string, string> executedBySiteId = new(StringComparer.Ordinal);
        foreach (MutationResult result in results)
        {
            string siteId = SiteIdentity.Format(
                fileKey,
                result.Site.FormNamespace,
                result.Site.FormId,
                result.Site.Start,
                result.Site.End,
                result.Site.OriginalText,
                result.Site.ReplacementText);
            bool killed = result.Killed || result.TimedOut;
            executedBySiteId[siteId] = killed ? "killed" : "survived";
        }

        Dictionary<string, List<MutationSite>> sitesByFormKey = GroupSitesByForm(analysis.Sites);
        Dictionary<string, string> outcomes = new(StringComparer.Ordinal);
        Dictionary<string, List<SnapshotForm>> formsByNs = new(StringComparer.Ordinal);

        foreach (AnalyzedForm form in analysis.Forms)
        {
            if (lineScoped && !IntersectsLines(form.StartLine, form.EndLine, parsed.Lines))
            {
                continue;
            }

            List<MutationSite> formSites = sitesByFormKey.GetValueOrDefault(form.Key) ?? [];
            bool unchanged = prior.IsUnchangedForm(form.Namespace, form.Id, form.Hash);
            int killed = 0;
            int survived = 0;
            int uncovered = 0;

            foreach (MutationSite site in formSites)
            {
                string siteId = SiteIdentity.Format(
                    fileKey,
                    form.Namespace,
                    form.Id,
                    site.Start,
                    site.End,
                    site.OriginalText,
                    site.ReplacementText);

                if (executedBySiteId.TryGetValue(siteId, out string? executedStatus))
                {
                    outcomes[siteId] = executedStatus;
                    if (string.Equals(executedStatus, "killed", StringComparison.Ordinal))
                    {
                        killed++;
                    }
                    else
                    {
                        survived++;
                    }
                }
                else if (lineScoped && !parsed.Lines.Contains(site.LineNumber))
                {
                    string? priorStatus = prior.OutcomeOf(siteId);
                    if (priorStatus is not null)
                    {
                        outcomes[siteId] = priorStatus;
                        if (string.Equals(priorStatus, "killed", StringComparison.Ordinal))
                        {
                            killed++;
                        }
                        else
                        {
                            survived++;
                        }
                    }
                    else
                    {
                        uncovered++;
                    }
                }
                else if (!parsed.MutateAll && unchanged && string.Equals(prior.OutcomeOf(siteId), "killed", StringComparison.Ordinal))
                {
                    outcomes[siteId] = "killed";
                    killed++;
                }
                else
                {
                    uncovered++;
                }
            }

            if (!formsByNs.TryGetValue(form.Namespace, out List<SnapshotForm>? nsForms))
            {
                nsForms = [];
                formsByNs[form.Namespace] = nsForms;
            }

            nsForms.Add(new SnapshotForm(
                form.Id,
                form.Kind,
                fileKey,
                form.StartLine,
                form.EndLine,
                form.Hash,
                killed,
                survived,
                uncovered,
                formSites.Count));
        }

        Dictionary<string, IReadOnlyList<SnapshotForm>> readonlyForms = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, List<SnapshotForm>> entry in formsByNs)
        {
            readonlyForms[entry.Key] = entry.Value;
        }

        _store.WriteResults(
            workspaceRoot,
            sourceFile,
            readonlyForms,
            outcomes,
            selectedLines,
            lineScoped ? BuildOutsideLinesPredicate(analysis, parsed.Lines, prior) : null);
    }

    /// <summary>
    /// Refreshes form records and hashes in snapshots for <c>--update-manifest</c> without running
    /// tests, carrying forward outcomes only for forms whose hash is unchanged.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root.</param>
    /// <param name="sourceFile">The analyzed source file.</param>
    /// <param name="analysis">The current source analysis.</param>
    public void UpdateManifestSnapshots(
        string workspaceRoot,
        string sourceFile,
        SourceAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        ArgumentNullException.ThrowIfNull(sourceFile);
        ArgumentNullException.ThrowIfNull(analysis);

        string fileKey = SnapshotPaths.NormalizeRelativePath(workspaceRoot, sourceFile);
        SnapshotHistory prior = _store.LoadHistory(workspaceRoot, sourceFile);
        Dictionary<string, List<MutationSite>> sitesByFormKey = GroupSitesByForm(analysis.Sites);
        Dictionary<string, string> outcomes = new(StringComparer.Ordinal);
        Dictionary<string, List<SnapshotForm>> formsByNs = new(StringComparer.Ordinal);

        foreach (AnalyzedForm form in analysis.Forms)
        {
            List<MutationSite> formSites = sitesByFormKey.GetValueOrDefault(form.Key) ?? [];
            bool unchanged = prior.IsUnchangedForm(form.Namespace, form.Id, form.Hash);
            int killed = 0;
            int survived = 0;
            int uncovered = 0;

            foreach (MutationSite site in formSites)
            {
                string siteId = SiteIdentity.Format(
                    fileKey,
                    form.Namespace,
                    form.Id,
                    site.Start,
                    site.End,
                    site.OriginalText,
                    site.ReplacementText);
                string? priorStatus = unchanged ? prior.OutcomeOf(siteId) : null;
                if (string.Equals(priorStatus, "killed", StringComparison.Ordinal))
                {
                    outcomes[siteId] = "killed";
                    killed++;
                }
                else if (string.Equals(priorStatus, "survived", StringComparison.Ordinal))
                {
                    outcomes[siteId] = "survived";
                    survived++;
                }
                else
                {
                    uncovered++;
                }
            }

            if (!formsByNs.TryGetValue(form.Namespace, out List<SnapshotForm>? nsForms))
            {
                nsForms = [];
                formsByNs[form.Namespace] = nsForms;
            }

            nsForms.Add(new SnapshotForm(
                form.Id,
                form.Kind,
                fileKey,
                form.StartLine,
                form.EndLine,
                form.Hash,
                killed,
                survived,
                uncovered,
                formSites.Count));
        }

        Dictionary<string, IReadOnlyList<SnapshotForm>> readonlyForms = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, List<SnapshotForm>> entry in formsByNs)
        {
            readonlyForms[entry.Key] = entry.Value;
        }

        _store.WriteResults(workspaceRoot, sourceFile, readonlyForms, outcomes);
    }

    private static Dictionary<string, List<MutationSite>> GroupSitesByForm(IReadOnlyList<MutationSite> sites)
    {
        Dictionary<string, List<MutationSite>> result = new(StringComparer.Ordinal);
        foreach (MutationSite site in sites)
        {
            if (!result.TryGetValue(site.FormKey, out List<MutationSite>? list))
            {
                list = [];
                result[site.FormKey] = list;
            }

            list.Add(site);
        }

        return result;
    }

    private static bool IntersectsLines(int startLine, int endLine, IReadOnlySet<int> selectedLines)
    {
        foreach (int line in selectedLines)
        {
            if (line >= startLine && line <= endLine)
            {
                return true;
            }
        }

        return false;
    }

    private static Func<string, bool> BuildOutsideLinesPredicate(
        SourceAnalysis analysis,
        IReadOnlySet<int> selectedLines,
        SnapshotHistory prior)
    {
        int[] lineStarts = ComputeLineStartOffsets(analysis.SourceWithoutManifest);
        return siteId =>
        {
            if (!SiteIdentity.TryParseFields(siteId, out _, out string ns, out int offset))
            {
                return true;
            }

            if (offset >= 0 && offset <= analysis.SourceWithoutManifest.Length)
            {
                int currentLine = OffsetToLine(lineStarts, offset);
                return !selectedLines.Contains(currentLine);
            }

            PriorSnapshotForm? owningPrior = prior.Forms.FirstOrDefault(f =>
                string.Equals(f.Namespace, ns, StringComparison.Ordinal));
            return owningPrior is null
                || !IntersectsLines(owningPrior.Form.Line, owningPrior.Form.EndLine, selectedLines);
        };
    }

    private static int[] ComputeLineStartOffsets(string text)
    {
        List<int> starts = [0];
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                starts.Add(i + 1);
            }
        }

        return [.. starts];
    }

    private static int OffsetToLine(int[] lineStarts, int offset)
    {
        int idx = Array.BinarySearch(lineStarts, offset);
        return idx >= 0 ? idx + 1 : ~idx;
    }
}

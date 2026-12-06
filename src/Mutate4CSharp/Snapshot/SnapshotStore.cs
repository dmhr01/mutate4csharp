namespace Microsoft.Mutate4CSharp.Snapshot;

using System.Globalization;
using System.Text;
using Microsoft.Mutate4CSharp.Model;

/// <summary>
/// Reads and writes per-namespace <c>.metrics/mutate/&lt;namespace&gt;.edn</c> snapshots while
/// preserving entries belonging to other files (for example partial types) and lines outside a
/// <c>--lines</c> filter, and deleting empty snapshots.
/// </summary>
public sealed class SnapshotStore
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="SnapshotStore"/> class.
    /// </summary>
    /// <param name="timeProvider">Optional clock used for <c>:tested-at</c> timestamps.</param>
    public SnapshotStore(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Loads the prior snapshot forms and outcomes belonging to <paramref name="sourceFile"/> across
    /// all <c>.metrics/mutate/*.edn</c> snapshots under <paramref name="workspaceRoot"/>.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root.</param>
    /// <param name="sourceFile">The analyzed source file.</param>
    /// <returns>The loaded <see cref="SnapshotHistory"/> for the file.</returns>
    public SnapshotHistory LoadHistory(string workspaceRoot, string sourceFile)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        ArgumentNullException.ThrowIfNull(sourceFile);
        string fileKey = SnapshotPaths.NormalizeRelativePath(workspaceRoot, sourceFile);
        List<PriorSnapshotForm> forms = [];
        Dictionary<string, string> outcomes = new(StringComparer.Ordinal);

        foreach (string path in SnapshotPaths.EnumerateSnapshotFiles(workspaceRoot))
        {
            NamespaceSnapshot? data = ReadSnapshot(path);
            if (data is null)
            {
                continue;
            }

            foreach (SnapshotForm form in data.Forms)
            {
                if (string.Equals(FormFile(form, data), fileKey, StringComparison.Ordinal))
                {
                    forms.Add(new PriorSnapshotForm(data.Namespace, form));
                }
            }

            foreach (KeyValuePair<string, string> entry in data.Outcomes)
            {
                if (SiteIdentity.TryParseFields(entry.Key, out string outcomeFile, out _, out _)
                    && string.Equals(outcomeFile, fileKey, StringComparison.Ordinal))
                {
                    outcomes[entry.Key] = entry.Value;
                }
            }
        }

        return forms.Count == 0 && outcomes.Count == 0
            ? SnapshotHistory.Empty
            : new SnapshotHistory(forms, outcomes);
    }

    /// <summary>
    /// Merges the new forms and outcomes for <paramref name="sourceFile"/> into
    /// <c>.metrics/mutate/&lt;namespace&gt;.edn</c>, preserving data for other files and (when
    /// <paramref name="selectedLines"/> is non-empty) lines outside the selected range, and
    /// removing empty snapshot files.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root.</param>
    /// <param name="sourceFile">The analyzed source file.</param>
    /// <param name="forms">The new/updated form summaries keyed by dotted type namespace.</param>
    /// <param name="outcomes">The new/updated outcome entries for <paramref name="sourceFile"/>.</param>
    /// <param name="selectedLines">Optional <c>--lines</c> filter limiting which lines are replaced.</param>
    /// <param name="isOutcomeOutsideSelectedLines">
    /// Optional predicate identifying whether a prior outcome key for <paramref name="sourceFile"/>
    /// lies outside <paramref name="selectedLines"/> and should be preserved.
    /// </param>
    /// <param name="currentForms">
    /// All forms in the current analysis, used to reconcile scoped updates after line shifts.
    /// </param>
    /// <param name="currentSites">
    /// All mutation sites in the current analysis, used to disambiguate overloaded form outcomes.
    /// </param>
    /// <returns>The list of snapshot paths written during this update.</returns>
    public IReadOnlyList<string> WriteResults(
        string workspaceRoot,
        string sourceFile,
        IReadOnlyDictionary<string, IReadOnlyList<SnapshotForm>> forms,
        IReadOnlyDictionary<string, string> outcomes,
        IReadOnlySet<int>? selectedLines = null,
        Func<string, bool>? isOutcomeOutsideSelectedLines = null,
        IReadOnlyList<AnalyzedForm>? currentForms = null,
        IReadOnlyList<MutationSite>? currentSites = null)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        ArgumentNullException.ThrowIfNull(sourceFile);
        ArgumentNullException.ThrowIfNull(forms);
        ArgumentNullException.ThrowIfNull(outcomes);

        string fileKey = SnapshotPaths.NormalizeRelativePath(workspaceRoot, sourceFile);
        bool lineScoped = selectedLines is { Count: > 0 };

        List<(string Path, NamespaceSnapshot Data)> existing = LoadAllSnapshots(workspaceRoot);
        Dictionary<FormIdentity, string> priorFormMatches = lineScoped && currentForms is not null
            ? MatchPriorForms(existing, fileKey, currentForms)
            : [];
        HashSet<string> selectedFormKeys = lineScoped && currentForms is not null
            ? GetSelectedFormKeys(forms, currentForms, fileKey)
            : new HashSet<string>(StringComparer.Ordinal);
        Dictionary<(string Namespace, string Id), List<AnalyzedForm>> currentFormsById =
            currentForms?.GroupBy(form => (form.Namespace, form.Id))
                .ToDictionary(group => group.Key, group => group.ToList())
            ?? [];
        Dictionary<string, string> currentSiteFormKeys = currentSites?.ToDictionary(
            site => SiteIdentity.Format(
                fileKey,
                site.FormNamespace,
                site.FormId,
                site.Start,
                site.End,
                site.OriginalText,
                site.ReplacementText),
            site => site.FormKey,
            StringComparer.Ordinal) ?? [];
        Dictionary<string, List<SnapshotForm>> retainedFormsByNs = new(StringComparer.Ordinal);
        Dictionary<string, Dictionary<string, string>> retainedOutcomesByNs = new(StringComparer.Ordinal);
        HashSet<string> previousNamespaces = new(StringComparer.Ordinal);

        foreach ((string _, NamespaceSnapshot data) in existing)
        {
            string ns = data.Namespace;
            if (SnapshotMentionsFile(data, fileKey))
            {
                previousNamespaces.Add(ns);
            }

            List<SnapshotForm> keptForms = retainedFormsByNs.GetValueOrDefault(ns) ?? [];
            foreach (SnapshotForm form in data.Forms)
            {
                string formFile = FormFile(form, data);
                if (!string.Equals(formFile, fileKey, StringComparison.Ordinal))
                {
                    keptForms.Add(form with { File = formFile });
                }
                else if (lineScoped && currentForms is not null)
                {
                    FormIdentity identity = new(ns, form.Id, form.Hash);
                    if (!priorFormMatches.TryGetValue(identity, out string? currentKey)
                        || !selectedFormKeys.Contains(currentKey))
                    {
                        keptForms.Add(form with { File = formFile });
                    }
                }
                else if (selectedLines is not null
                    && selectedLines.Count > 0
                    && !IntersectsLines(form.Line, form.EndLine, selectedLines))
                {
                    keptForms.Add(form with { File = formFile });
                }
            }

            if (keptForms.Count > 0)
            {
                retainedFormsByNs[ns] = keptForms;
            }

            Dictionary<string, string> keptOutcomes =
                retainedOutcomesByNs.GetValueOrDefault(ns) ?? new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> entry in data.Outcomes)
            {
                if (!SiteIdentity.TryParseFields(
                        entry.Key,
                        out string outcomeFile,
                        out string outcomeNamespace,
                        out string formId,
                        out _))
                {
                    keptOutcomes[entry.Key] = entry.Value;
                    continue;
                }

                if (!string.Equals(outcomeFile, fileKey, StringComparison.Ordinal))
                {
                    keptOutcomes[entry.Key] = entry.Value;
                }
                else if (lineScoped && currentForms is not null
                    && IsOutcomeOutsideSelectedForms(
                        entry.Key,
                        outcomeNamespace,
                        formId,
                        fileKey,
                        currentSiteFormKeys,
                        currentFormsById,
                        selectedFormKeys,
                        outcomes))
                {
                    keptOutcomes[entry.Key] = entry.Value;
                }
                else if (lineScoped && currentForms is null
                    && isOutcomeOutsideSelectedLines is not null
                    && isOutcomeOutsideSelectedLines(entry.Key))
                {
                    keptOutcomes[entry.Key] = entry.Value;
                }
            }

            if (keptOutcomes.Count > 0)
            {
                retainedOutcomesByNs[ns] = keptOutcomes;
            }
        }

        Dictionary<string, Dictionary<string, string>> incomingOutcomesByNs = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> entry in outcomes)
        {
            if (SiteIdentity.TryParseFields(entry.Key, out string outcomeFile, out string outcomeNs, out _)
                && string.Equals(outcomeFile, fileKey, StringComparison.Ordinal))
            {
                if (!incomingOutcomesByNs.TryGetValue(outcomeNs, out Dictionary<string, string>? nsOutcomes))
                {
                    nsOutcomes = new Dictionary<string, string>(StringComparer.Ordinal);
                    incomingOutcomesByNs[outcomeNs] = nsOutcomes;
                }

                nsOutcomes[entry.Key] = entry.Value;
            }
        }

        HashSet<string> touchedNamespaces = new(StringComparer.Ordinal);
        foreach (string ns in forms.Keys)
        {
            touchedNamespaces.Add(ns);
        }

        foreach (string ns in incomingOutcomesByNs.Keys)
        {
            touchedNamespaces.Add(ns);
        }

        foreach (string ns in previousNamespaces)
        {
            touchedNamespaces.Add(ns);
        }

        foreach (string ns in retainedFormsByNs.Keys)
        {
            touchedNamespaces.Add(ns);
        }

        foreach (string ns in retainedOutcomesByNs.Keys)
        {
            touchedNamespaces.Add(ns);
        }

        HashSet<string> canonicalPaths = new(
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (string ns in touchedNamespaces)
        {
            canonicalPaths.Add(SnapshotPaths.SnapshotFilePath(workspaceRoot, ns));
        }

        string testedAt = _timeProvider.GetUtcNow().ToString("yyyy-MM-ddTHH:mm:ss+00:00", CultureInfo.InvariantCulture);
        List<string> written = [];

        foreach (string ns in touchedNamespaces.OrderBy(item => item, StringComparer.Ordinal))
        {
            string targetPath = SnapshotPaths.SnapshotFilePath(workspaceRoot, ns);
            List<SnapshotForm> mergedForms = MergeForms(
                retainedFormsByNs.GetValueOrDefault(ns),
                forms.GetValueOrDefault(ns),
                fileKey);

            Dictionary<string, string> mergedOutcomes = new(StringComparer.Ordinal);
            if (retainedOutcomesByNs.TryGetValue(ns, out Dictionary<string, string>? retainedOutcomes))
            {
                foreach (KeyValuePair<string, string> entry in retainedOutcomes)
                {
                    mergedOutcomes[entry.Key] = entry.Value;
                }
            }

            if (incomingOutcomesByNs.TryGetValue(ns, out Dictionary<string, string>? newOutcomes))
            {
                foreach (KeyValuePair<string, string> entry in newOutcomes)
                {
                    mergedOutcomes[entry.Key] = entry.Value;
                }
            }

            if (mergedForms.Count == 0 && mergedOutcomes.Count == 0)
            {
                if (File.Exists(targetPath))
                {
                    File.Delete(targetPath);
                }

                continue;
            }

            string topSource = mergedForms.Count > 0 ? mergedForms[0].File : fileKey;
            NamespaceSnapshot snapshot = new(1, testedAt, topSource, ns, mergedOutcomes, mergedForms);
            string serialized = EdnSnapshotCodec.Serialize(snapshot);
            Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
            File.WriteAllText(targetPath, serialized, Utf8NoBom);
            written.Add(targetPath);
        }

        DropStaleFiles(existing, canonicalPaths, touchedNamespaces, fileKey);
        RemoveEmptySubdirectories(SnapshotPaths.MutateDirectory(workspaceRoot));
        return written;
    }

    private static Dictionary<FormIdentity, string> MatchPriorForms(
        IReadOnlyList<(string Path, NamespaceSnapshot Data)> existing,
        string fileKey,
        IReadOnlyList<AnalyzedForm> currentForms)
    {
        List<PriorSnapshotForm> priorForms = [];
        foreach ((string _, NamespaceSnapshot data) in existing)
        {
            foreach (SnapshotForm form in data.Forms)
            {
                if (string.Equals(FormFile(form, data), fileKey, StringComparison.Ordinal))
                {
                    priorForms.Add(new PriorSnapshotForm(data.Namespace, form));
                }
            }
        }

        Dictionary<FormIdentity, string> matches = [];
        foreach (IGrouping<(string Namespace, string Id), PriorSnapshotForm> group in
                 priorForms.GroupBy(form => (form.Namespace, form.Form.Id)))
        {
            List<PriorSnapshotForm> unmatchedPrior = [.. group];
            List<AnalyzedForm> unmatchedCurrent = [.. currentForms.Where(form =>
                string.Equals(form.Namespace, group.Key.Namespace, StringComparison.Ordinal)
                && string.Equals(form.Id, group.Key.Id, StringComparison.Ordinal))];

            EnsureUniqueFormIdentities(unmatchedPrior, unmatchedCurrent, fileKey, group.Key.Id);

            foreach (PriorSnapshotForm prior in unmatchedPrior.ToArray())
            {
                AnalyzedForm? current = unmatchedCurrent.SingleOrDefault(form =>
                    string.Equals(form.Hash, prior.Form.Hash, StringComparison.Ordinal));
                if (current is null)
                {
                    continue;
                }

                matches.Add(new FormIdentity(prior.Namespace, prior.Form.Id, prior.Form.Hash), current.Key);
                unmatchedPrior.Remove(prior);
                unmatchedCurrent.Remove(current);
            }

            if (unmatchedPrior.Count == 1 && unmatchedCurrent.Count == 1)
            {
                PriorSnapshotForm prior = unmatchedPrior[0];
                matches.Add(new FormIdentity(prior.Namespace, prior.Form.Id, prior.Form.Hash), unmatchedCurrent[0].Key);
            }
            else if (unmatchedPrior.Count > 0 && unmatchedCurrent.Count > 0)
            {
                throw AmbiguousFormMatch(fileKey, group.Key.Namespace, group.Key.Id);
            }
        }

        return matches;
    }

    private static void EnsureUniqueFormIdentities(
        List<PriorSnapshotForm> priorForms,
        List<AnalyzedForm> currentForms,
        string fileKey,
        string formId)
    {
        bool duplicatePrior = priorForms
            .GroupBy(form => new FormIdentity(form.Namespace, form.Form.Id, form.Form.Hash))
            .Any(group => group.Count() > 1);
        bool duplicateCurrent = currentForms
            .GroupBy(form => new FormIdentity(form.Namespace, form.Id, form.Hash))
            .Any(group => group.Count() > 1);

        if (duplicatePrior || duplicateCurrent)
        {
            string @namespace = priorForms.Count > 0
                ? priorForms[0].Namespace
                : currentForms.Count > 0 ? currentForms[0].Namespace : string.Empty;
            throw AmbiguousFormMatch(fileKey, @namespace, formId);
        }
    }

    private static HashSet<string> GetSelectedFormKeys(
        IReadOnlyDictionary<string, IReadOnlyList<SnapshotForm>> selectedForms,
        IReadOnlyList<AnalyzedForm> currentForms,
        string fileKey)
    {
        HashSet<string> selectedKeys = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, IReadOnlyList<SnapshotForm>> entry in selectedForms)
        {
            foreach (SnapshotForm selected in entry.Value)
            {
                AnalyzedForm[] matches = [.. currentForms.Where(form =>
                    string.Equals(form.Namespace, entry.Key, StringComparison.Ordinal)
                    && string.Equals(form.Id, selected.Id, StringComparison.Ordinal)
                    && string.Equals(form.Hash, selected.Hash, StringComparison.Ordinal))];
                if (matches.Length != 1)
                {
                    throw AmbiguousFormMatch(fileKey, entry.Key, selected.Id);
                }

                selectedKeys.Add(matches[0].Key);
            }
        }

        return selectedKeys;
    }

    private static bool IsOutcomeOutsideSelectedForms(
        string siteId,
        string @namespace,
        string formId,
        string fileKey,
        Dictionary<string, string> currentSiteFormKeys,
        Dictionary<(string Namespace, string Id), List<AnalyzedForm>> currentFormsById,
        HashSet<string> selectedFormKeys,
        IReadOnlyDictionary<string, string> incomingOutcomes)
    {
        if (currentSiteFormKeys.TryGetValue(siteId, out string? currentFormKey))
        {
            return !selectedFormKeys.Contains(currentFormKey);
        }

        if (!currentFormsById.TryGetValue((@namespace, formId), out List<AnalyzedForm>? current))
        {
            return true;
        }

        int selectedCount = current.Count(form => selectedFormKeys.Contains(form.Key));
        if (selectedCount == 0)
        {
            return true;
        }

        if (selectedCount == current.Count || incomingOutcomes.ContainsKey(siteId))
        {
            return false;
        }

        throw AmbiguousFormMatch(fileKey, @namespace, formId);
    }

    private static InvalidOperationException AmbiguousFormMatch(string fileKey, string @namespace, string formId) =>
        new($"Cannot safely reconcile scoped snapshot history for '{fileKey}': form '{@namespace}/{formId}' is ambiguous. Run an unscoped mutation update to rebuild its history.");

    private sealed record FormIdentity(string Namespace, string Id, string Hash);

    private static List<(string Path, NamespaceSnapshot Data)> LoadAllSnapshots(string workspaceRoot)
    {
        List<(string Path, NamespaceSnapshot Data)> result = [];
        foreach (string path in SnapshotPaths.EnumerateSnapshotFiles(workspaceRoot))
        {
            NamespaceSnapshot? data = ReadSnapshot(path);
            if (data is not null)
            {
                result.Add((path, data));
            }
        }

        return result;
    }

    private static NamespaceSnapshot? ReadSnapshot(string path)
    {
        try
        {
            string text = File.ReadAllText(path, Utf8NoBom);
            return EdnSnapshotCodec.TryDeserialize(text);
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static string FormFile(SnapshotForm form, NamespaceSnapshot parent) =>
        (string.IsNullOrEmpty(form.File) ? parent.Source : form.File).Replace('\\', '/');

    private static bool SnapshotMentionsFile(NamespaceSnapshot data, string fileKey)
    {
        if (data.Forms.Any(form => string.Equals(FormFile(form, data), fileKey, StringComparison.Ordinal)))
        {
            return true;
        }

        if (data.Outcomes.Keys.Any(key =>
                SiteIdentity.TryParseFields(key, out string outcomeFile, out _, out _)
                && string.Equals(outcomeFile, fileKey, StringComparison.Ordinal)))
        {
            return true;
        }

        return data.Forms.Count == 0 && string.Equals(data.Source, fileKey, StringComparison.Ordinal);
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

    private static List<SnapshotForm> MergeForms(
        IReadOnlyList<SnapshotForm>? kept,
        IReadOnlyList<SnapshotForm>? incoming,
        string fileKey)
    {
        Dictionary<(string File, string Id, int Line, int EndLine, string Hash), SnapshotForm> deduped = [];
        if (kept is not null)
        {
            foreach (SnapshotForm form in kept)
            {
                string file = string.IsNullOrEmpty(form.File) ? fileKey : form.File.Replace('\\', '/');
                SnapshotForm normalized = form with { File = file };
                deduped[(file, normalized.Id, normalized.Line, normalized.EndLine, normalized.Hash)] = normalized;
            }
        }

        if (incoming is not null)
        {
            foreach (SnapshotForm form in incoming)
            {
                string file = string.IsNullOrEmpty(form.File) ? fileKey : form.File.Replace('\\', '/');
                SnapshotForm normalized = form with { File = file };
                deduped[(file, normalized.Id, normalized.Line, normalized.EndLine, normalized.Hash)] = normalized;
            }
        }

        return
        [
            .. deduped.Values
                .OrderBy(form => form.File, StringComparer.Ordinal)
                .ThenBy(form => form.Line)
                .ThenBy(form => form.Id, StringComparer.Ordinal),
        ];
    }

    private static void DropStaleFiles(
        IReadOnlyList<(string Path, NamespaceSnapshot Data)> existing,
        HashSet<string> canonicalPaths,
        HashSet<string> touchedNamespaces,
        string fileKey)
    {
        foreach ((string path, NamespaceSnapshot data) in existing)
        {
            string fullPath = Path.GetFullPath(path);
            if (canonicalPaths.Contains(fullPath) || !File.Exists(fullPath))
            {
                continue;
            }

            if (touchedNamespaces.Contains(data.Namespace))
            {
                File.Delete(fullPath);
                continue;
            }

            bool onlyThisFile = data.Forms.Count > 0
                && data.Forms.All(form => string.Equals(FormFile(form, data), fileKey, StringComparison.Ordinal));
            if (onlyThisFile)
            {
                File.Delete(fullPath);
            }
        }
    }

    private static void RemoveEmptySubdirectories(string mutateDir)
    {
        if (!Directory.Exists(mutateDir))
        {
            return;
        }

        foreach (string subDir in Directory.EnumerateDirectories(mutateDir, "*", SearchOption.AllDirectories)
                     .OrderByDescending(path => path.Length))
        {
            if (!Directory.EnumerateFileSystemEntries(subDir).Any())
            {
                Directory.Delete(subDir);
            }
        }
    }
}

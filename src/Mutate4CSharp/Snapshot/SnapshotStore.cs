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
    /// <returns>The list of snapshot paths written during this update.</returns>
    public IReadOnlyList<string> WriteResults(
        string workspaceRoot,
        string sourceFile,
        IReadOnlyDictionary<string, IReadOnlyList<SnapshotForm>> forms,
        IReadOnlyDictionary<string, string> outcomes,
        IReadOnlySet<int>? selectedLines = null,
        Func<string, bool>? isOutcomeOutsideSelectedLines = null)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        ArgumentNullException.ThrowIfNull(sourceFile);
        ArgumentNullException.ThrowIfNull(forms);
        ArgumentNullException.ThrowIfNull(outcomes);

        string fileKey = SnapshotPaths.NormalizeRelativePath(workspaceRoot, sourceFile);
        bool lineScoped = selectedLines is { Count: > 0 };

        List<(string Path, NamespaceSnapshot Data)> existing = LoadAllSnapshots(workspaceRoot);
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
                if (!SiteIdentity.TryParseFields(entry.Key, out string outcomeFile, out _, out _))
                {
                    keptOutcomes[entry.Key] = entry.Value;
                    continue;
                }

                if (!string.Equals(outcomeFile, fileKey, StringComparison.Ordinal))
                {
                    keptOutcomes[entry.Key] = entry.Value;
                }
                else if (lineScoped && isOutcomeOutsideSelectedLines is not null && isOutcomeOutsideSelectedLines(entry.Key))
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

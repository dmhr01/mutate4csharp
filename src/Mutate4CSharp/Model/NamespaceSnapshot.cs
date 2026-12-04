namespace Microsoft.Mutate4CSharp.Model;

/// <summary>
/// Represents the contents of a single <c>.metrics/mutate/&lt;namespace&gt;.edn</c> snapshot file.
/// </summary>
/// <param name="Version">The snapshot schema version (currently <c>1</c>).</param>
/// <param name="TestedAt">The ISO-8601 timestamp when the snapshot was written.</param>
/// <param name="Source">The workspace-relative source path recorded at top level.</param>
/// <param name="Namespace">The dotted enclosing type namespace for this snapshot.</param>
/// <param name="Outcomes">Site identity strings mapped to <c>killed</c> or <c>survived</c>.</param>
/// <param name="Forms">The form summaries belonging to this namespace.</param>
public sealed record NamespaceSnapshot(
    int Version,
    string TestedAt,
    string Source,
    string Namespace,
    IReadOnlyDictionary<string, string> Outcomes,
    IReadOnlyList<SnapshotForm> Forms);

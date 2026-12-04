namespace Microsoft.Mutate4CSharp.Model;

/// <summary>
/// A form summary entry stored inside a per-namespace EDN snapshot.
/// </summary>
/// <param name="Id">The EDN form identifier (<c>defn/&lt;Name&gt;</c> or <c>defn-/&lt;Name&gt;</c>).</param>
/// <param name="Kind">The EDN form kind (<c>defn</c> or <c>defn-</c>).</param>
/// <param name="File">The workspace-relative <c>/</c>-separated source file path.</param>
/// <param name="Line">The 1-based start line of the form.</param>
/// <param name="EndLine">The 1-based end line of the form.</param>
/// <param name="Hash">The SHA-256 semantic hash of the form.</param>
/// <param name="Killed">The number of killed sites (including timeouts) in the form.</param>
/// <param name="Survived">The number of survived sites in the form.</param>
/// <param name="Uncovered">The number of uncovered sites in the form.</param>
/// <param name="Sites">The total number of mutation sites in the form.</param>
public sealed record SnapshotForm(
    string Id,
    string Kind,
    string File,
    int Line,
    int EndLine,
    string Hash,
    int Killed,
    int Survived,
    int Uncovered,
    int Sites);

namespace Microsoft.Mutate4CSharp.Model;

/// <summary>
/// A form declaration discovered during source analysis that carries CLR-style naming, visibility
/// kind (<c>defn</c> or <c>defn-</c>), enclosing dotted type namespace, source line span, and
/// semantic hash.
/// </summary>
/// <param name="Key">A unique per-declaration identifier within the source file.</param>
/// <param name="Namespace">The enclosing dotted type namespace without generic arity.</param>
/// <param name="Id">The EDN form identifier (<c>defn/&lt;Name&gt;</c> or <c>defn-/&lt;Name&gt;</c>).</param>
/// <param name="Kind">The EDN form kind (<c>defn</c> or <c>defn-</c>).</param>
/// <param name="Name">The CLR-style member name.</param>
/// <param name="StartLine">The 1-based start line of the form declaration.</param>
/// <param name="EndLine">The 1-based end line of the form declaration.</param>
/// <param name="Hash">The SHA-256 semantic hash of the declaration node.</param>
public sealed record AnalyzedForm(
    string Key,
    string Namespace,
    string Id,
    string Kind,
    string Name,
    int StartLine,
    int EndLine,
    string Hash);

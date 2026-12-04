namespace Microsoft.Mutate4CSharp.Model;

/// <summary>
/// The result of analyzing a source file: the source with any legacy manifest stripped, the
/// discovered mutation sites, scopes, forms, and module hash.
/// </summary>
/// <param name="SourceWithoutManifest">The source text with any legacy manifest removed.</param>
/// <param name="Sites">The discovered mutation sites.</param>
/// <param name="Scopes">The discovered mutation scopes.</param>
/// <param name="ModuleHash">The module hash.</param>
/// <param name="Forms">The discovered EDN form declarations.</param>
public sealed record SourceAnalysis(
    string SourceWithoutManifest,
    IReadOnlyList<MutationSite> Sites,
    IReadOnlyList<MutationScope> Scopes,
    string ModuleHash,
    IReadOnlyList<AnalyzedForm> Forms)
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SourceAnalysis"/> class with an empty form list.
    /// </summary>
    /// <param name="sourceWithoutManifest">The source text with any legacy manifest removed.</param>
    /// <param name="sites">The discovered mutation sites.</param>
    /// <param name="scopes">The discovered mutation scopes.</param>
    /// <param name="moduleHash">The module hash.</param>
    public SourceAnalysis(
        string sourceWithoutManifest,
        IReadOnlyList<MutationSite> sites,
        IReadOnlyList<MutationScope> scopes,
        string moduleHash)
        : this(sourceWithoutManifest, sites, scopes, moduleHash, [])
    {
    }
}

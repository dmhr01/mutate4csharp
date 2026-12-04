namespace Microsoft.Mutate4CSharp.Snapshot;

/// <summary>
/// Resolves workspace-relative source paths and validates flat <c>.metrics/mutate/&lt;namespace&gt;.edn</c>
/// snapshot file paths against traversal and unsafe names.
/// </summary>
public static class SnapshotPaths
{
    private static readonly char[] InvalidFileNameCharacters = Path.GetInvalidFileNameChars();

    /// <summary>
    /// Computes the workspace-root-relative path using <c>/</c> separators.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root path.</param>
    /// <param name="filePath">The source file path.</param>
    /// <returns>The normalized relative path.</returns>
    public static string NormalizeRelativePath(string workspaceRoot, string filePath)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        ArgumentNullException.ThrowIfNull(filePath);
        string fullRoot = Path.GetFullPath(workspaceRoot);
        string fullFile = Path.GetFullPath(filePath);
        return Path.GetRelativePath(fullRoot, fullFile).Replace('\\', '/');
    }

    /// <summary>
    /// Returns the <c>.metrics/mutate</c> directory path under the workspace root.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root path.</param>
    /// <returns>The absolute path to <c>.metrics/mutate</c>.</returns>
    public static string MutateDirectory(string workspaceRoot)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        return Path.GetFullPath(Path.Combine(workspaceRoot, ".metrics", "mutate"));
    }

    /// <summary>
    /// Validates that <paramref name="namespace"/> is a safe flat dotted identifier (rejecting empty
    /// values, slashes, colons, <c>..</c>, empty dot segments, and invalid filename characters).
    /// </summary>
    /// <param name="namespace">The namespace string to validate.</param>
    public static void ValidateNamespace(string @namespace)
    {
        if (string.IsNullOrWhiteSpace(@namespace)
            || @namespace is "." or ".."
            || @namespace.Contains('/', StringComparison.Ordinal)
            || @namespace.Contains('\\', StringComparison.Ordinal)
            || @namespace.Contains(':', StringComparison.Ordinal)
            || @namespace.Contains("..", StringComparison.Ordinal)
            || @namespace.StartsWith('.')
            || @namespace.EndsWith('.')
            || @namespace.IndexOfAny(InvalidFileNameCharacters) >= 0)
        {
            throw new ArgumentException($"Unsafe snapshot namespace: '{@namespace}'.", nameof(@namespace));
        }

        foreach (string segment in @namespace.Split('.'))
        {
            if (string.IsNullOrWhiteSpace(segment))
            {
                throw new ArgumentException($"Unsafe snapshot namespace: '{@namespace}'.", nameof(@namespace));
            }
        }
    }

    /// <summary>
    /// Resolves and validates the flat snapshot file path <c>.metrics/mutate/&lt;namespace&gt;.edn</c>.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root path.</param>
    /// <param name="namespace">The dotted enclosing type namespace.</param>
    /// <returns>The verified full path to the EDN snapshot file.</returns>
    public static string SnapshotFilePath(string workspaceRoot, string @namespace)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        ValidateNamespace(@namespace);

        string mutateDir = MutateDirectory(workspaceRoot);
        string candidate = Path.GetFullPath(Path.Combine(mutateDir, @namespace + ".edn"));
        string expectedPrefix = mutateDir + Path.DirectorySeparatorChar;
        StringComparison comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (!candidate.StartsWith(expectedPrefix, comparison)
            || !string.Equals(Path.GetDirectoryName(candidate), mutateDir, comparison))
        {
            throw new ArgumentException(
                $"Snapshot path escapes metrics directory for namespace '{@namespace}'.", nameof(@namespace));
        }

        return candidate;
    }

    /// <summary>
    /// Enumerates all <c>*.edn</c> snapshot files under <c>.metrics/mutate</c> in ordinal order.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root path.</param>
    /// <returns>The existing snapshot file paths.</returns>
    public static IReadOnlyList<string> EnumerateSnapshotFiles(string workspaceRoot)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        string mutateDir = MutateDirectory(workspaceRoot);
        if (!Directory.Exists(mutateDir))
        {
            return [];
        }

        return
        [
            .. Directory.EnumerateFiles(mutateDir, "*.edn", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal),
        ];
    }
}

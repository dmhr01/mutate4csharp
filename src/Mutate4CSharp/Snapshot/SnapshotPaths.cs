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
        string metricsDirectory = Path.Combine(Path.GetFullPath(workspaceRoot), ".metrics");
        EnsureSafeDirectory(metricsDirectory);
        string mutateDirectory = Path.Combine(metricsDirectory, "mutate");
        EnsureSafeDirectory(mutateDirectory);
        return mutateDirectory;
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

        EnsureSafeEntry(candidate);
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
        return EnumerateSafeTree(mutateDir).Files;
    }

    /// <summary>
    /// Enumerates snapshot subdirectories without following links.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root.</param>
    /// <returns>Existing subdirectories in descending path-length order.</returns>
    internal static IReadOnlyList<string> EnumerateSnapshotDirectories(string workspaceRoot)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        string mutateDir = MutateDirectory(workspaceRoot);
        return [.. EnumerateSafeTree(mutateDir).Directories.OrderByDescending(path => path.Length)];
    }

    private static (IReadOnlyList<string> Files, IReadOnlyList<string> Directories) EnumerateSafeTree(string root)
    {
        FileAttributes? rootAttributes = ReadAttributes(root);
        if (rootAttributes is null)
        {
            return (Array.Empty<string>(), Array.Empty<string>());
        }

        if ((rootAttributes.Value & FileAttributes.Directory) == 0)
        {
            throw new IOException($"Mutation snapshot path '{root}' is not a directory.");
        }

        List<string> files = [];
        List<string> directories = [];
        Stack<string> pending = new();
        pending.Push(root);

        while (pending.TryPop(out string? directory))
        {
            foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
            {
                FileAttributes? attributes = ReadAttributes(entry);
                if (attributes is null)
                {
                    continue;
                }

                if ((attributes.Value & FileAttributes.ReparsePoint) != 0)
                {
                    throw UnsafeSnapshotPath(entry);
                }

                if ((attributes.Value & FileAttributes.Directory) != 0)
                {
                    directories.Add(entry);
                    pending.Push(entry);
                }
                else if (string.Equals(Path.GetExtension(entry), ".edn", StringComparison.Ordinal))
                {
                    files.Add(entry);
                }
            }
        }

        return ([.. files.OrderBy(path => path, StringComparer.Ordinal)], directories);
    }

    private static void EnsureSafeDirectory(string path)
    {
        FileAttributes? attributes = ReadAttributes(path);
        if (attributes is null)
        {
            return;
        }

        if ((attributes.Value & FileAttributes.ReparsePoint) != 0)
        {
            throw UnsafeSnapshotPath(path);
        }

        if ((attributes.Value & FileAttributes.Directory) == 0)
        {
            throw new IOException($"Mutation snapshot path '{path}' is not a directory.");
        }
    }

    private static void EnsureSafeEntry(string path)
    {
        FileAttributes? attributes = ReadAttributes(path);
        if (attributes is not null && (attributes.Value & FileAttributes.ReparsePoint) != 0)
        {
            throw UnsafeSnapshotPath(path);
        }
    }

    private static FileAttributes? ReadAttributes(string path)
    {
        try
        {
            return File.GetAttributes(path);
        }
        catch (IOException ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static SnapshotOutputPathException UnsafeSnapshotPath(string path) =>
        new($"Unsafe mutation snapshot path '{path}': symbolic links and reparse points are not supported.");
}

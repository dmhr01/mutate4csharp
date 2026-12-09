namespace Microsoft.Mutate4CSharp.Coverage;

using System.Security.Cryptography;
using System.Text;

/// <summary>Locates and validates run-local coverage results beneath the selected workspace.</summary>
public static class CoverageResults
{
    /// <summary>Returns the root of tool-owned coverage history.</summary>
    /// <param name="workspaceRoot">The selected workspace root.</param>
    /// <returns>The tool-owned coverage directory path.</returns>
    public static string OutputRoot(string workspaceRoot)
    {
        return Path.Combine(workspaceRoot, ".metrics", "mutate-coverage");
    }

    /// <summary>Returns the selected test project's tool-owned directory without creating it.</summary>
    /// <param name="workspaceRoot">The selected workspace root.</param>
    /// <param name="testProjectFile">The resolved test project file.</param>
    /// <returns>The checked project coverage directory path.</returns>
    public static string ProjectDirectory(string workspaceRoot, string testProjectFile)
    {
        string relativePath = Path.GetRelativePath(workspaceRoot, testProjectFile);
        if (OperatingSystem.IsWindows())
        {
            relativePath = relativePath.Replace('\\', '/').ToUpperInvariant();
        }

        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(relativePath)));
        string root = OutputRoot(workspaceRoot);
        string projectDirectory = Path.Combine(root, key);
        CheckedDirectoryExists(Path.GetDirectoryName(root)!);
        CheckedDirectoryExists(root);
        CheckedDirectoryExists(projectDirectory);
        return projectDirectory;
    }

    /// <summary>Creates a new results directory, checking all components below the trusted workspace first.</summary>
    /// <param name="workspaceRoot">The selected workspace root.</param>
    /// <param name="testProjectFile">The resolved test project file.</param>
    /// <returns>The new results directory path.</returns>
    public static string CreateRunDirectory(string workspaceRoot, string testProjectFile)
    {
        string directory = Path.Combine(ProjectDirectory(workspaceRoot, testProjectFile), Guid.NewGuid().ToString("N"));
        if (CheckedDirectoryExists(directory))
        {
            throw new IOException($"Coverage run directory '{directory}' already exists.");
        }

        return Directory.CreateDirectory(directory).FullName;
    }

    /// <summary>Finds the newest matching file without following linked files or directories.</summary>
    /// <param name="directory">The results directory to search.</param>
    /// <param name="searchPattern">The result file name or pattern.</param>
    /// <returns>The newest matching file path, or <see langword="null"/> if none exists.</returns>
    public static string? NewestFile(string directory, string searchPattern)
    {
        if ((ReadAttributes(directory) & (FileAttributes.Directory | FileAttributes.ReparsePoint))
            != FileAttributes.Directory)
        {
            return null;
        }

        EnumerationOptions options = new()
        {
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false,
            MatchType = MatchType.Win32,
            RecurseSubdirectories = true,
        };
        string? newest = null;
        DateTime newestWrite = DateTime.MinValue;
        foreach (string file in Directory.EnumerateFiles(directory, searchPattern, options))
        {
            DateTime write = File.GetLastWriteTimeUtc(file);
            if (newest is null || write > newestWrite || (write == newestWrite && string.CompareOrdinal(file, newest) < 0))
            {
                newest = file;
                newestWrite = write;
            }
        }

        return newest;
    }

    private static bool CheckedDirectoryExists(string path)
    {
        if (ReadAttributes(path) is not FileAttributes attributes)
        {
            return false;
        }

        if ((attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new CoverageOutputPathException(
                $"Unsafe coverage output path '{path}': symbolic links and reparse points are not supported.");
        }

        if ((attributes & FileAttributes.Directory) == 0)
        {
            throw new IOException($"Coverage output path '{path}' is not a directory.");
        }

        return true;
    }

    private static FileAttributes? ReadAttributes(string path)
    {
        try
        {
            // Inspect the entry itself so dangling links are detected too.
            return File.GetAttributes(path);
        }
        catch (IOException ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }
}

namespace Microsoft.Mutate4CSharp.Snapshot;

/// <summary>Indicates that a mutation snapshot destination contains a symbolic link or reparse point.</summary>
public sealed class SnapshotOutputPathException : IOException
{
    /// <summary>Initializes a new instance of the <see cref="SnapshotOutputPathException"/> class.</summary>
    public SnapshotOutputPathException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SnapshotOutputPathException"/> class.</summary>
    /// <param name="message">The unsafe path diagnostic.</param>
    public SnapshotOutputPathException(string? message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SnapshotOutputPathException"/> class.</summary>
    /// <param name="message">The unsafe path diagnostic.</param>
    /// <param name="innerException">The exception that caused this exception.</param>
    public SnapshotOutputPathException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}

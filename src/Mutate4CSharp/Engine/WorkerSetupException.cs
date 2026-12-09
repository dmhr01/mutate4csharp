namespace Microsoft.Mutate4CSharp.Engine;

/// <summary>Indicates that the unchanged worker check failed before any mutation ran.</summary>
public sealed class WorkerSetupException : Exception
{
    public WorkerSetupException()
    {
    }

    public WorkerSetupException(string? message)
        : base(message)
    {
    }

    public WorkerSetupException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}

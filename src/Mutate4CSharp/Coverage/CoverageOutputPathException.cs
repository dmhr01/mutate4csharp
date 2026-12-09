namespace Microsoft.Mutate4CSharp.Coverage;

/// <summary>Indicates a linked path in the tool-owned coverage destination.</summary>
public sealed class CoverageOutputPathException : Exception
{
    public CoverageOutputPathException()
    {
    }

    public CoverageOutputPathException(string? message)
        : base(message)
    {
    }

    public CoverageOutputPathException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}

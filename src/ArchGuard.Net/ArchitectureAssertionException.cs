namespace ArchGuard;

/// <summary>
/// Thrown when architecture rules fail during assertion.
/// </summary>
public sealed class ArchitectureAssertionException : Exception
{
    /// <summary>Creates an exception with the formatted failure message.</summary>
    public ArchitectureAssertionException(string message) : base(message)
    {
    }

    /// <summary>Creates an exception with the formatted failure message and inner exception.</summary>
    public ArchitectureAssertionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

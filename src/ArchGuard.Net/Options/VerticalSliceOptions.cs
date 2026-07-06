namespace ArchGuard;

/// <summary>
/// Configuration for vertical slice boundary rules.
/// </summary>
public sealed class VerticalSliceOptions
{
    /// <summary>Root namespace for features, for example MyApp.Features.</summary>
    public string FeatureNamespaceRoot { get; set; } = string.Empty;

    /// <summary>When true, dependencies on the shared kernel namespace are allowed.</summary>
    public bool AllowSharedKernel { get; set; }

    /// <summary>Namespace prefix for the shared kernel, for example MyApp.Shared.</summary>
    public string SharedKernelNamespace { get; set; } = string.Empty;

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(FeatureNamespaceRoot))
        {
            throw new InvalidOperationException("FeatureNamespaceRoot must be configured for vertical slice rules.");
        }

        if (AllowSharedKernel && string.IsNullOrWhiteSpace(SharedKernelNamespace))
        {
            throw new InvalidOperationException(
                "SharedKernelNamespace must be configured when AllowSharedKernel is true.");
        }
    }
}

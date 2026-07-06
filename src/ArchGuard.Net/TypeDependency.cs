namespace ArchGuard;

/// <summary>
/// A type-level dependency discovered during assembly scanning.
/// </summary>
/// <param name="SourceAssembly">Assembly containing the dependent type.</param>
/// <param name="SourceType">Full name of the dependent type.</param>
/// <param name="TargetAssembly">Assembly containing the referenced type.</param>
/// <param name="TargetType">Full name of the referenced type.</param>
public sealed record TypeDependency(
    string SourceAssembly,
    string SourceType,
    string TargetAssembly,
    string TargetType);

namespace ArchGuard;

internal static class NamespaceHelper
{
    public static bool StartsWithNamespace(string typeName, string namespacePrefix)
    {
        if (string.IsNullOrWhiteSpace(namespacePrefix))
        {
            return false;
        }

        var prefix = namespacePrefix.TrimEnd('.');

        if (typeName.Equals(prefix, StringComparison.Ordinal))
        {
            return true;
        }

        return typeName.StartsWith(prefix + ".", StringComparison.Ordinal);
    }
}

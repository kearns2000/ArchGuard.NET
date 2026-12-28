using System.Runtime.CompilerServices;

namespace ArchGuard.Fixtures.NoExecute;

public static class Marker
{
    public static string Value => "not-executed";
}

internal static class ModuleInit
{
    [ModuleInitializer]
    internal static void Init()
    {
        var path = Environment.GetEnvironmentVariable("ARCHGUARD_NOEXECUTE_MARKER");
        if (!string.IsNullOrWhiteSpace(path))
        {
            File.WriteAllText(path, "executed");
        }
    }
}

using System.Reflection;

namespace ArchGuard.Tests;

public static class TestAssembly
{
    public static Assembly Current => typeof(MyApp.Domain.Order).Assembly;
}

using System.Runtime.CompilerServices;
using EmptyFiles;

namespace TestPilot.Reporting.Tests;

internal static class ModuleInitializer
{
    [ModuleInitializer]
    public static void Initialize() => FileExtensions.AddTextExtension("sarif");
}

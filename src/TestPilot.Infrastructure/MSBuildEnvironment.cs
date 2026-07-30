using Microsoft.Build.Locator;

namespace TestPilot.Infrastructure;

/// <summary>
/// Locates and registers an MSBuild instance for <see cref="Microsoft.CodeAnalysis.MSBuild.MSBuildWorkspace"/>.
/// Must run before any code path touches MSBuild or MSBuildWorkspace types - call this as the
/// first statement of whichever method first needs project loading, not eagerly at startup,
/// since assembly loading in .NET is lazy per method and registering unconditionally would
/// cost every invocation the MSBuild-instance scan even when discovery isn't requested.
/// </summary>
public static class MSBuildEnvironment
{
    private static bool _registered;

    public static void EnsureRegistered()
    {
        if (_registered)
        {
            return;
        }

        MSBuildLocator.RegisterDefaults();
        _registered = true;
    }
}

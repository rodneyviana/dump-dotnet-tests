using System.Reflection;
using System.Runtime.Loader;

namespace ScenarioHost.Fixtures;

/// <summary>Default AppDomain is still present on .NET Core; a collectible AssemblyLoadContext is the closest modern analog to a second domain for !wdomain.</summary>
public sealed class AppDomainFixtures
{
    public AppDomain DefaultDomain { get; } = AppDomain.CurrentDomain;
    public AssemblyLoadContext SecondaryLoadContext { get; }
    public Assembly SecondaryAssembly { get; }

    public AppDomainFixtures()
    {
        SecondaryLoadContext = new AssemblyLoadContext("ScenarioHost.Secondary", isCollectible: false);
        // Load a copy of our own assembly into the secondary context to simulate a second isolation boundary.
        SecondaryAssembly = SecondaryLoadContext.LoadFromAssemblyPath(Assembly.GetExecutingAssembly().Location);
    }
}

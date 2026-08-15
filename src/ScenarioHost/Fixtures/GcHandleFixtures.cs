using System.Runtime.InteropServices;

namespace ScenarioHost.Fixtures;

/// <summary>Holds live GCHandles (pinned + normal) so !wgchandles has non-trivial rooted entries beyond statics.</summary>
public sealed class GcHandleFixtures : IDisposable
{
    private readonly List<GCHandle> _handles = new();

    public static readonly object StaticRootedMarker = "dump-dotnet-tests-static-root-marker";

    public byte[] PinnedBuffer { get; } = new byte[4096];

    public GcHandleFixtures()
    {
        _handles.Add(GCHandle.Alloc(PinnedBuffer, GCHandleType.Pinned));
        _handles.Add(GCHandle.Alloc(StaticRootedMarker, GCHandleType.Normal));
        _handles.Add(GCHandle.Alloc(new OrderRecord(Guid.NewGuid(), "GcHandle-Order", 1.23m), GCHandleType.Weak));
    }

    public void Dispose()
    {
        foreach (var handle in _handles)
        {
            if (handle.IsAllocated)
            {
                handle.Free();
            }
        }
    }
}

using System.Collections;
using System.Collections.Concurrent;

namespace ScenarioHost.Fixtures;

/// <summary>Populates and roots the generic collection/array fixtures exercised by !wdict/!whash/!wconcurrentdict/!wdo/!wfrom/!wselect/!wheap.</summary>
public sealed class CollectionsFixtures
{
    public Dictionary<string, string> StringDictionary { get; } = new();
    public Dictionary<Guid, OrderRecord> OrderDictionary { get; } = new();
    public Hashtable Hashtable { get; } = new();
    public ConcurrentDictionary<string, int> ConcurrentDictionary { get; } = new();

    public object[] ObjectArray { get; }
    public byte[] ByteArray { get; }
    public char[] CharArray { get; }
    public int[,] MultiDimensionalArray { get; }
    public string[] StringArray { get; }

    public CollectionsFixtures()
    {
        StringDictionary["assembly"] = "ScenarioHost";
        StringDictionary["CompilerVersion"] = "v" + Environment.Version;
        StringDictionary["OS"] = Environment.OSVersion.ToString();

        for (var i = 0; i < 5; i++)
        {
            var id = Guid.NewGuid();
            OrderDictionary[id] = new OrderRecord(id, $"Order-{i}", i * 10.5m);
        }

        Hashtable["utf-8"] = System.Text.Encoding.UTF8;
        Hashtable["ascii"] = System.Text.Encoding.ASCII;
        Hashtable["machine-name"] = Environment.MachineName;

        for (var i = 0; i < 8; i++)
        {
            ConcurrentDictionary[$"key-{i}"] = i * i;
        }

        ObjectArray = new object[]
        {
            "a plain string",
            42,
            Guid.NewGuid(),
            new OrderRecord(Guid.NewGuid(), "Nested-Order", 3.5m),
            null!,
        };

        ByteArray = System.Text.Encoding.UTF8.GetBytes("dump-dotnet-tests byte payload for !wdo /forcearray");
        CharArray = "dump-dotnet-tests char payload".ToCharArray();

        MultiDimensionalArray = new int[4, 6];
        for (var x = 0; x < 4; x++)
        for (var y = 0; y < 6; y++)
            MultiDimensionalArray[x, y] = x * 6 + y;

        StringArray = new[]
        {
            "http://scenariohost.local/api/orders/1",
            "<xmlLike attr=\"value\"><child/></xmlLike>",
            "system.web-like configuration string for $wildcardmatch testing",
        };
    }
}

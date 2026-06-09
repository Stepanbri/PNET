namespace Axiom.GameEngine.Core;

using System.Collections.Generic;

public static class MapGraph
{
    // Sousednost krajů ČR (15 uzlů). Středočeský kraj je rozdělen na západní (STC_W)
    // a východní (STC_E) část, aby Praha (PHA) nebyla zcela uzavřena a šla dobývat.
    // Odpovídá reálné SVG mapě cz_mapa_herni.svg (path16 = západ, CZ20 = východ).
    public static readonly Dictionary<string, List<string>> Adjacency = new()
    {
        { "PHA", new List<string> { "STC_W", "STC_E" } },
        { "STC_W", new List<string> { "PHA", "STC_E", "ULK", "PLK", "JHC" } },
        { "STC_E", new List<string> { "PHA", "STC_W", "LBK", "HKK", "PAK", "VYS", "JHC" } },
        { "KVK", new List<string> { "PLK", "ULK" } },
        { "ULK", new List<string> { "KVK", "PLK", "STC_W", "LBK" } },
        { "PLK", new List<string> { "KVK", "ULK", "STC_W", "JHC" } },
        { "LBK", new List<string> { "ULK", "STC_E", "HKK" } },
        { "HKK", new List<string> { "LBK", "STC_E", "PAK", "OLK" } },
        { "PAK", new List<string> { "HKK", "STC_E", "VYS", "OLK", "JHM" } },
        { "VYS", new List<string> { "STC_E", "PAK", "JHC", "JHM" } },
        { "JHC", new List<string> { "PLK", "STC_W", "STC_E", "VYS", "JHM" } },
        { "JHM", new List<string> { "JHC", "VYS", "PAK", "OLK", "ZLK" } },
        { "OLK", new List<string> { "HKK", "PAK", "JHM", "ZLK", "MSK" } },
        { "ZLK", new List<string> { "JHM", "OLK", "MSK" } },
        { "MSK", new List<string> { "OLK", "ZLK" } }
    };

    public static readonly List<string> AllRegions = new List<string>(Adjacency.Keys);

    public static bool AreNeighbors(string r1, string r2)
    {
        if (Adjacency.TryGetValue(r1, out var neighbors))
        {
            return neighbors.Contains(r2);
        }
        return false;
    }
}

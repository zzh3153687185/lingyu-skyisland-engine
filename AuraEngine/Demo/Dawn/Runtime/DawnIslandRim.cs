using System.Collections.Generic;

namespace AuraEngine.Demo.Dawn.Runtime;

public readonly record struct DawnRimEdge(int X, int Y);

/// <summary>Near-facing visual edge at the exact cell boundary used by DawnIsland.Generate.</summary>
public static class DawnIslandRim
{
    private static readonly IReadOnlyList<DawnRimEdge> Legacy = Create(false).AsReadOnly();
    private static readonly IReadOnlyList<DawnRimEdge> Extended = Create(true).AsReadOnly();
    public static IReadOnlyList<DawnRimEdge> SouthEdges => DawnMap.HasSouthQuarry ? Extended : Legacy;

    private static List<DawnRimEdge> Create(bool southQuarry)
    {
        var result=new List<DawnRimEdge>();
        // Include the western lip and southern toe of the quarry bench.
        for(int y=-26;y<DawnMap.SouthLimit;y++)for(int x=-39;x<167;x++)
            if(DawnMap.IsGround(x+.5,y+.5,southQuarry)&&!DawnMap.IsGround(x+.5,y+1.5,southQuarry))result.Add(new(x,y+1));
        return result;
    }
}

using System.Collections.Generic;

namespace AuraEngine.Demo.Dawn.Runtime;

public readonly record struct DawnRimEdge(int X, int Y);

/// <summary>Near-facing visual edge at the exact cell boundary used by DawnIsland.Generate.</summary>
public static class DawnIslandRim
{
    private static readonly IReadOnlyList<DawnRimEdge> Legacy = Create(false,false).AsReadOnly();
    private static readonly IReadOnlyList<DawnRimEdge> Extended = Create(true,false).AsReadOnly();
    private static readonly IReadOnlyList<DawnRimEdge> Terraces = Create(true,true).AsReadOnly();
    public static IReadOnlyList<DawnRimEdge> SouthEdges => DawnMap.HasWestTerraces ? Terraces : DawnMap.HasSouthQuarry ? Extended : Legacy;

    private static List<DawnRimEdge> Create(bool southQuarry,bool westTerraces)
    {
        var result=new List<DawnRimEdge>();
        // Include the western lip and southern toe of the quarry bench.
        for(int y=DawnMap.NorthLimit;y<DawnMap.SouthLimit;y++)for(int x=DawnMap.WestLimit;x<DawnMap.EastLimit;x++)
            if(DawnMap.IsGround(x+.5,y+.5,southQuarry,westTerraces)&&!DawnMap.IsGround(x+.5,y+1.5,southQuarry,westTerraces))result.Add(new(x,y+1));
        return result;
    }
}

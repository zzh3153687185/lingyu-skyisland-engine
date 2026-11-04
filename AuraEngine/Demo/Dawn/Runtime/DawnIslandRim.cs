using System.Collections.Generic;

namespace AuraEngine.Demo.Dawn.Runtime;

public readonly record struct DawnRimEdge(int X, int Y);

/// <summary>Near-facing visual edge at the exact cell boundary used by DawnIsland.Generate.</summary>
public static class DawnIslandRim
{
    public static IReadOnlyList<DawnRimEdge> SouthEdges { get; } = Create().AsReadOnly();

    private static List<DawnRimEdge> Create()
    {
        var result=new List<DawnRimEdge>();
        // Bounds cover the three existing DawnMap ellipses only; no new terrain is generated.
        for(int y=-26;y<26;y++)for(int x=-36;x<167;x++)
            if(DawnMap.IsGround(x+.5,y+.5)&&!DawnMap.IsGround(x+.5,y+1.5))result.Add(new(x,y+1));
        return result;
    }
}

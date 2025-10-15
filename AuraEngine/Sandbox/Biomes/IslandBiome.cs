using System;
using System.Diagnostics.CodeAnalysis;

namespace AuraEngine.Sandbox.Islands;

public abstract class IslandBiome
{ 
    public required vec2 IslandUV { get; set; }
    public abstract IDType GenerateGround(IdTables tables, int u, int v);
} 

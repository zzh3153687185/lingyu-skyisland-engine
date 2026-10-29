using Microsoft.Xna.Framework;
using System;

namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>One art contract for placed machines and their preview. No collision or save data.</summary>
internal static class DawnArtProjection
{
    public static string DeviceAsset(string typeId) => typeId.Split('.')[^1] switch
    {
        "spirit_collector" => "collector-topdown-v4",
        "furnace" => "furnace-topdown-v3",
        "miner" => "miner-topdown-v3",
        "press" => "press-topdown-v2",
        "assembler" => "assembler-topdown-v2",
        _ => "chest-topdown-v2"
    };

    public static Vector2 Fit(float width, float height, float sourceWidth, float sourceHeight)
    {
        if(width<=0||height<=0||sourceWidth<=0||sourceHeight<=0)throw new ArgumentOutOfRangeException(nameof(width));
        float scale=MathF.Min(width/sourceWidth,height/sourceHeight);
        return new(sourceWidth*scale,sourceHeight*scale);
    }
}

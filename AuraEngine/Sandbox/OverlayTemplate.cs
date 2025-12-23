using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Sandbox;

public abstract class OverlayTemplate(
    Texture2D? texture,
    rect? sourceRect, 
    BlockConfig? config = null) 
    : BlockTemplate(
        texture,
        sourceRect,
        config ?? new BlockConfig() { IsTerrain = false, BreakLevel = 0 }
    )
{ 
}

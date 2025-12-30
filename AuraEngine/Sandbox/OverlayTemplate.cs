using AuraEngine.AssetLoading;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Sandbox;

public abstract class OverlayTemplate : BlockTemplate
{
    public OverlayTemplate(
        Texture2D? texture,
        rect? sourceRect, 
        BlockConfig? config = null,
        BlockRenderConfig? renderConfig = null
    ) : base(
            texture,
            sourceRect,
            config ?? new BlockConfig() { IsTerrain = false, BreakLevel = 0 },
            renderConfig
    )
    {
    }
    public OverlayTemplate(
        BlockSprite sprite,
        BlockConfig? config = null,
        BlockRenderConfig? renderConfig = null
    ) : base(
        sprite,
        config ?? new BlockConfig() { IsTerrain = false, BreakLevel = 0 },
        renderConfig
    )
    {
    }
}

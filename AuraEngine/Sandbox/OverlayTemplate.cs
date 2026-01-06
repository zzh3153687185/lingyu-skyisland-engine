using AuraEngine.AssetLoading;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Sandbox;

public abstract class OverlayTemplate : BlockTemplate
{ 
    public OverlayTemplate(
        SpriteSet sprite,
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

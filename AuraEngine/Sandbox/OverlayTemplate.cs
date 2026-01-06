using AuraEngine.AssetLoading;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Sandbox;

public abstract class OverlayTemplate : BlockTemplate
{ 
    public OverlayTemplate(
        SpriteSet sprite,
        BlockConfig? config = null,
        BlockRenderConfig? renderConfig = null,
        BlockBreakConfig? breakConfig = null
    ) : base(
        sprite,
        config ?? new BlockConfig() { IsTerrain = false },
        renderConfig,
        breakConfig
    )
    {
    }
}

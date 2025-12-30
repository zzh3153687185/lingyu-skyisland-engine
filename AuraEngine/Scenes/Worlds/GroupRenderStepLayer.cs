using System;

namespace AuraEngine.Scenes.Worlds;

[Flags]
public enum GroupRenderStepLayer
{
    Preprocess = 0,
    Fluid = 1 << 0,
    FluidEffect = 1 << 1,
    FluidShadow = 1 << 2,
    Ground = 1 << 3,
    GroundEffect = 1 << 4,
    SolidShadow = 1 << 5,
    Overlay = 1 << 6,
    OverlayEffect = 1 << 7,
}

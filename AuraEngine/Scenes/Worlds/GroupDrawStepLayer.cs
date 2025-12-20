using System;

namespace AuraEngine.Scenes.Worlds;

[Flags]
public enum GroupDrawStepLayer
{
    Water = 1 << 0,
    WaterEffect = 1 << 1,
    Ground = 1 << 2,
    GroundEffect = 1 << 3,
    OverlayShadow = 1 << 4,
    Overlay = 1 << 5,
    OverlayEffect = 1 << 6,
}

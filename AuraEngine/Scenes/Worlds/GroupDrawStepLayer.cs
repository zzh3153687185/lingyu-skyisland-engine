using System;

namespace AuraEngine.Scenes.Worlds;

[Flags]
public enum GroupDrawStepLayer
{
    Water = 1 << 0,
    WaterEffect = 1 << 1,
    Ground = 1 << 2,
    GroundEffect = 1 << 3,
    DecorateShadow = 1 << 4,
    Decorate = 1 << 5,
    DecorateEffect = 1 << 6,
}

using AuraEngine.Sandbox.Slots;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Sandbox;

public readonly struct ItemConfig
{
    public Texture2D? Icon { get; init; }

    public float Mass { get; init; }
    public int BreakingLevel { get; init; } 

    public ItemState State { get; init; }
    public EquipmentType EquipmentType { get; init; }
    public EntityLeftClickBehave EntityLeftClick { get; init; }
    public EntityRightClickBehave EntityRightClick { get; init; }
    public BlockLeftClickBehave BlockLeftClick { get; init; }
    public BlockRightClickBehave BlockRightClick { get; init; }
     
    public bool HasDeleteAction { get; init; }
    public bool IsLightSource { get; init; } = false;

    public ItemConfig() { }
}

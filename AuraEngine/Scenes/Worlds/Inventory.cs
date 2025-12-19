using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Sandbox.Slots;
using System;
using System.Collections.Generic;
using System.Diagnostics.SymbolStore;
using System.Text;

namespace AuraEngine.Scenes.Worlds;

public class ContainerView : AuraControl<object, IWorldSceneData>
{
    private class SlotView(IReadonlySlot slot)
    {
        private IReadonlySlot _slot = slot;

        public rect Area { get; set; }
    }

    SlotView[] _slots;

    public ContainerView(IItemSlot[] slots)
    {
        this._slots = new SlotView[slots.Length];
        for(int i = 0; i < _slots.Length; i++)
        {

        }
        this.Anchor = vec2.Zero;
        this.Text = string.Empty;
    }

    public int LineCapacity { get; set; } = 9;

    public float MarginLeft { get; set; } = 5f;
    public float MarginRight { get; set; } = 5f;
    public float MarginTop { get; set; } = 5f;
    public float MarginBottom { get; set; } = 5f;
    public vec2 SlotSize { get; set; } = vec2.One * 32f;

    public override void Draw(IFrameEventArgs args)
    {

    } 
    public override void Update(IFrameEventArgs args)
    { 

    }
}

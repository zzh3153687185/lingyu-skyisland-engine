using AuraEngine.Demo.Dawn.Simulation;
using System;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private sealed record ClaimReceipt(string Item, long Amount, int Slot, double Start);
    private ClaimReceipt? _claim;

    // A split transfer has no single destination. Point to the whole backpack in that case.
    internal static int SingleClaimSlot(DawnInventorySnapshot before, DawnInventorySnapshot after, string item)
    {
        int found = -1;
        for (int i = 0; i < after.Slots.Count; i++)
        {
            var stack = after.Slots[i];
            var old = before.Slots[i];
            if (stack?.ItemId != item || stack.Amount <= (old?.ItemId == item ? old.Amount : 0)) continue;
            if (found >= 0) return -1;
            found = i;
        }
        return found;
    }

    private void DrawClaimReceipt()
    {
        if (_claim is not { } claim) return;
        float elapsed = (float)(LocatorTime - claim.Start);
        float flight = _reduceLocatorMotion ? 0 : .42f;
        float hold = _reduceLocatorMotion ? 1 : .60f;
        if (elapsed >= flight + hold)
        {
            _claim = null;
            return;
        }

        bool visibleSlot = claim.Slot is >= 0 and < 8;
        float left = visibleSlot ? 344 + 82 * claim.Slot : 338;
        float width = visibleSlot ? 76 : 662;
        if (elapsed < flight)
        {
            float p = elapsed / flight;
            p = p * p * (3 - 2 * p);
            float target = visibleSlot ? left + 36 : 997;
            float q = 1 - p;
            float x = q*q*862 + 2*q*p*(Math.Min(862,target)-70) + p*p*target;
            float y = q*q*145 + 2*q*p*246 + p*p*651;
            float size = 34 - 10*p;
            _canvas.Picture("Demo/Dawn/Art/UI/ui_flight_glow_32.png",x-size,y-size,size*2,size*2,DawnCanvas.Amber*.65f,.009f);
            _canvas.ItemIcon(claim.Item,x-size/2,y-size/2,size,size,depth:.008f);
            if (claim.Amount > 1) _canvas.Text("×"+claim.Amount,x+9,y-16,.75f,DawnCanvas.Amber,.007f);
            return;
        }

        var tint = DawnCanvas.Amber * (_reduceLocatorMotion ? 1 : 1-(elapsed-flight)/hold);
        _canvas.Box(left,639,width,2,tint,.009f);
        _canvas.Box(left,682,width,2,tint,.009f);
        _canvas.Box(left,641,2,41,tint,.009f);
        _canvas.Box(left+width-2,641,2,41,tint,.009f);
    }
}

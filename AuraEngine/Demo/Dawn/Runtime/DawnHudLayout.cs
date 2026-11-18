using System;

namespace AuraEngine.Demo.Dawn.Runtime;

// Shared by dynamic panel drawing and device-name placement, in the canvas's
// 1280x720 logical coordinates. Visibility belongs to each frame, not saves.
internal readonly record struct DawnHudVisibility(
    bool Toolbar, bool DeveloperBadge, bool CombatCard, bool PlacementHint, bool PlacementInfo,
    bool FlightProgress, bool FlightControls, bool QaIndicator, bool QaPaused);

internal enum DawnHealthTone { Steady, Caution, Critical }

internal static class DawnHudLayout
{
    internal static readonly rect CombatCard = new(368,96,514,74);
    internal static readonly rect PlacementHint = new(195,510,890,50);
    internal static readonly rect PlacementInfo = new(350,565,660,60);
    internal static readonly rect FlightProgress = new(450,108,420,42);
    internal static readonly rect FlightControls = new(350,470,620,157);
    internal static readonly rect QaActive = new(368,177,514,28);
    internal static readonly rect QaPaused = new(368,177,514,66);

    // Play HUD. The dock is the only full-width band; the shelf stays in the top-right.
    internal static readonly rect PlayDock = new(0,642,1280,78);
    internal static readonly rect PlayTitle = new(16,16,140,28);
    internal static readonly rect PlayDeveloperBadge = new(16,46,360,20);
    internal static readonly rect PlayShelf = new(848,12,418,80);
    internal static readonly rect PlayVitals = new(16,648,220,64);
    internal static readonly rect HealthTrack = new(20,666,208,10);
    internal static readonly rect PlayBerry = new(824,648,68,64);
    internal static readonly rect PlayMedicine = new(896,648,68,64);
    internal static readonly rect PlayQuest = new(976,648,288,64);
    internal static readonly rect PlayCenterClear = new(360,120,520,480);
    internal const int QuickSlotCount = 8;
    internal const int ShelfButtonCount = 8;

    internal static float UniformScale(float width,float height) => MathF.Min(width/1280f,height/720f);

    internal static rect QuickSlot(int index)
    {
        if((uint)index>=QuickSlotCount)throw new ArgumentOutOfRangeException(nameof(index));
        return new(248+index*72,648,68,64);
    }

    // 0 interact, 1 inventory, 2 craft, 3 pause, 4 book, 5 map, 6 links, 7 controls.
    internal static rect ShelfButton(int index)
    {
        if((uint)index>=ShelfButtonCount)throw new ArgumentOutOfRangeException(nameof(index));
        int column=index%4,row=index/4;
        return new(PlayShelf.X+column*106,PlayShelf.Y+row*42,100,38);
    }

    internal static DawnHealthTone HealthTone(double hp)
    {
        if(!double.IsFinite(hp)||hp<=30)return DawnHealthTone.Critical;
        if(hp<=60)return DawnHealthTone.Caution;
        return DawnHealthTone.Steady;
    }

    internal static float HealthFillWidth(double hp)
    {
        if(!double.IsFinite(hp)||hp<=0)return 0;
        if(hp>=100)return HealthTrack.Width;
        return HealthTrack.Width*(float)(hp/100.0);
    }

    internal static bool ResourcePresent(double amount) => double.IsFinite(amount)&&amount>0;

    internal static bool ConsumableAvailable(bool flying,long count) => !flying&&count>0;

    internal static bool PlayHudTakesPointer(string overlay) => overlay.Length==0;

    internal static bool DeviceLabelAvoidsHud(float textX,float textY,float textWidth,DawnHudVisibility visible)
    {
        float left=textX-4,top=textY-2,right=textX+textWidth+4,bottom=textY+18;
        if(left<0||top<0||right>1280||bottom>PlayDock.Y)return false;
        bool Intersects(rect area) => left<area.Right&&right>area.Left&&top<area.Bottom&&bottom>area.Top;
        if(Intersects(PlayTitle))return false;
        if(visible.DeveloperBadge&&Intersects(PlayDeveloperBadge))return false;
        if(visible.Toolbar&&Intersects(PlayShelf))return false;
        if(Intersects(PlayDock))return false;
        if(visible.CombatCard&&Intersects(CombatCard))return false;
        if(visible.PlacementHint&&Intersects(PlacementHint))return false;
        if(visible.PlacementInfo&&Intersects(PlacementInfo))return false;
        if(visible.FlightProgress&&Intersects(FlightProgress))return false;
        if(visible.FlightControls&&Intersects(FlightControls))return false;
        if(visible.QaIndicator&&Intersects(visible.QaPaused?QaPaused:QaActive))return false;
        return true;
    }
}

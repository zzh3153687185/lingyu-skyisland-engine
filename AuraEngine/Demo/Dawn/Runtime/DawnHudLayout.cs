namespace AuraEngine.Demo.Dawn.Runtime;

// Shared by dynamic panel drawing and device-name placement, in the canvas's
// 1280x720 logical coordinates. Visibility belongs to each frame, not saves.
internal readonly record struct DawnHudVisibility(
    bool Toolbar, bool DeveloperBadge, bool CombatCard, bool PlacementHint, bool PlacementInfo,
    bool FlightProgress, bool FlightControls, bool QaIndicator, bool QaPaused, bool ProductionPanel = false,
    bool CompactStatus = false);

internal static class DawnHudLayout
{
    internal static readonly rect Status = new(18,18,330,132);
    internal static rect StatusBounds(bool showPower) => showPower ? Status : new(Status.X, Status.Y, Status.Width, 62);
    internal static readonly rect Toolbar = new(368,18,517,38);
    internal static readonly rect DevicePanel = new(816,18,446,612);
    internal static readonly rect Quest = new(900,18,362,142);
    internal static readonly rect DevicePanelQuest = new(18,162,330,142);
    internal static readonly rect CombatCard = new(368,96,514,74);
    internal static readonly rect PlacementHint = new(195,510,890,50);
    internal static readonly rect PlacementInfo = new(350,565,660,60);
    internal static readonly rect FlightProgress = new(450,108,420,42);
    internal static readonly rect FlightControls = new(350,470,620,157);
    internal static readonly rect QaActive = new(368,177,514,28);
    internal static readonly rect QaPaused = new(368,177,514,66);

    internal static rect? FindWorldCaption(rect machine, float textWidth, DawnHudVisibility hud,
        System.Collections.Generic.List<rect> obstacles)
    {
        const float height = 20, gap = 4;
        float width = textWidth + 8;
        float x = machine.X + (machine.Width - width) / 2;
        float y = machine.Y + (machine.Height - height) / 2;
        System.ReadOnlySpan<rect> choices = [
            new(x, machine.Top - height - gap, width, height),
            new(x, machine.Bottom + gap, width, height),
            new(machine.Right + gap, y, width, height),
            new(machine.Left - width - gap, y, width, height)
        ];
        foreach (var area in choices)
        {
            if (!DeviceLabelAvoidsHud(area.X + 4, area.Y + 2, textWidth, hud)) continue;
            bool blocked = false;
            foreach (var obstacle in obstacles)
            {
                if (!area.Intersects(obstacle)) continue;
                blocked = true;
                break;
            }
            if (!blocked) return area;
        }
        return null;
    }

    internal static bool DeviceLabelAvoidsHud(float textX,float textY,float textWidth,DawnHudVisibility visible,float height=20)
    {
        float left=textX-4,top=textY-2,right=textX+textWidth+4,bottom=top+height;
        if(left<0||top<0||right>1280||bottom>639)return false;
        bool Intersects(rect area) => left<area.Right&&right>area.Left&&top<area.Bottom&&bottom>area.Top;
        if(Intersects(StatusBounds(!visible.CompactStatus)))return false;
        if(Intersects(visible.ProductionPanel?DevicePanelQuest:Quest))return false;
        if(visible.ProductionPanel&&Intersects(DevicePanel))return false;
        if(visible.Toolbar&&Intersects(Toolbar))return false;
        if(visible.DeveloperBadge&&Intersects(new rect(368,64,532,24)))return false;
        if(visible.CombatCard&&Intersects(CombatCard))return false;
        if(visible.PlacementHint&&Intersects(PlacementHint))return false;
        if(visible.PlacementInfo&&Intersects(PlacementInfo))return false;
        if(visible.FlightProgress&&Intersects(FlightProgress))return false;
        if(visible.FlightControls&&Intersects(FlightControls))return false;
        if(visible.QaIndicator&&Intersects(visible.QaPaused?QaPaused:QaActive))return false;
        return true;
    }
}

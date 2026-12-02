using AuraEngine.Framework;
using AuraEngine.Utilities;
using System;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private string[]? _presentedDialogue;
    private int _presentedPage;
    private DawnStoryPage? _storyPage;
    private double _illustrationSince;

    private void DrawStoryDialogue()
    {
        if (!ReferenceEquals(_presentedDialogue, _dialogue) || _presentedPage != _dialogueIndex)
        {
            var next = DawnStoryPage.Read(_dialogue[_dialogueIndex]);
            if (!ReferenceEquals(_presentedDialogue, _dialogue) || _storyPage?.IsElder != next.IsElder ||
                _storyPage?.Illustration != next.Illustration)
                _illustrationSince = LocatorTime;
            _storyPage = next;
            _presentedDialogue = _dialogue;
            _presentedPage = _dialogueIndex;
        }
        var page = _storyPage!;
        float reveal = LocatorMotionProgress(LocatorTime - _illustrationSince, .20, _reduceLocatorMotion);

        _canvas.HitArea(0, 0, 1280, 720, () => {});
        _canvas.Shade(0, 153, 1280, 567, new col(7, 20, 27) * .86f, true, .029f);
        if (page.Illustration is not null)
            DrawFoundPage(page, reveal);
        else
            DrawSpokenPage(page, reveal);
    }

    private void DrawSpokenPage(DawnStoryPage page, float reveal)
    {
        bool ridge = IsFirstRidgeArrivalPrompt();
        float left = page.IsElder ? 293 : 100;
        float textX = page.IsElder ? 423 : 136;
        float top = ridge ? 350 : 425;
        float width = 1160 - textX;
        _canvas.Skin("dialog", left, top, 1184 - left, 679 - top, .024f);
        if (page.IsElder)
        {
            var portrait = _canvas.Texture("Demo/Dawn/Art/elder-portrait-v1.png");
            const float height = 423;
            float portraitWidth = height * portrait.Width / portrait.Height;
            _canvas.Picture(portrait, 66 - (1 - reveal) * 15, 679 - height, portraitWidth, height, depth: .022f);
        }
        DrawStoryByline(page.Speaker, textX, top, new col(242, 221, 167), DawnCanvas.Muted);
        UiTextBlock(page.Narrative, textX, top + 64, width, 1.48f, DawnCanvas.Ink, 3);
        if (page.Guidance.Length > 0)
            DrawStoryInstruction(page.Guidance, textX, top + 148, width, DawnCanvas.Amber);

        if (ridge)
        {
            bool available = RidgeArrivalGuardian() is not null;
            UiTextBlock(DawnText.Get(available ? "RidgeEngageHelp" : "RidgeEngageUnavailable"),
                textX, 560, width, 1.03f, DawnCanvas.Muted, 2);
            UiButton(DawnText.Get("RidgeEngageButton"), textX, 620, 322, EngageRidgeArrivalGuardian, available);
        }
        UiButton(DawnText.Get("NextDialogue"), 888, 620, 258, AdvanceDialogue);
    }

    private void DrawFoundPage(DawnStoryPage page, float reveal)
    {
        var ink = new col(48, 53, 44);
        var copper = new col(104, 70, 36);
        const float left = 104, top = 380, rightPage = 440;
        _canvas.Skin("book_page", left, top, 1072, 298, .024f);
        _canvas.Box(rightPage - 14, top + 18, 1, 260, new col(144, 119, 75), .021f);
        PresentationArt(page.Illustration!, left + 27, top + 27 + (1 - reveal) * 8, 267, 237);
        DrawStoryByline(page.Speaker, rightPage + 17, top, copper, copper);
        UiTextBlock(page.Narrative, rightPage + 17, top + 67, 668, 1.48f, ink, 3);
        if (page.Guidance.Length > 0)
            DrawStoryInstruction(page.Guidance, rightPage + 17, top + 160, 665, copper);
        UiButton(DawnText.Get("NextDialogue"), 888, 620, 258, AdvanceDialogue);
    }

    private void DrawStoryByline(string speaker, float x, float top, col speakerColour, col detailColour)
    {
        float baseline = top + 20;
        _canvas.Box(x, baseline + 1, 3, 22, speakerColour, .016f);
        _canvas.Text(speaker, x + 13, baseline, 1.46f, speakerColour, .014f);
        string place = DawnText.Get(State.DawnMapAnchors.PlaceLabel(Position.X, Position.Y, _save.WestTerraces));
        _canvas.Text(place, x + UiTextWidth(speaker, 1.46f) + 36, baseline + 5, 1, detailColour, .014f);
        if (_dialogue.Length > 1)
            _canvas.Text(DawnText.Format("ExhibitStoryPage", _dialogueIndex + 1, _dialogue.Length),
                1090, baseline + 5, 1, detailColour, .014f);
    }

    private void DrawStoryInstruction(string guidance, float x, float y, float width, col ink)
    {
        _canvas.Box(x, y - 10, width, 1, ink * .42f, .015f);
        _canvas.Picture("Demo/Dawn/Art/UI/icon_pin.png", x, y, 21, 21, depth: .012f);
        UiTextBlock(guidance, x + 30, y, width - 30, 1.12f, ink, 2);
    }

    private double _gatherConfirmTime;
    private vec2 _gatherConfirmPoint;
    private string? _gatheredItem;
    private int _gatheredAmount;

    private void ConfirmGather(string item, int credited, double x, double y)
    {
        _gatherConfirmPoint = new((float)x, (float)y);
        _gatheredItem = item;
        _gatheredAmount = credited;
        _gatherConfirmTime = .62;
    }

    private void DrawWorldObjectiveAndGather(DawnHudVisibility hud)
    {
        if (!_save.BookAcquired)
            DrawObjectiveMarker(Project(-18, -12), Distance(-18, -12, Position), true, hud);
        else if (!_sim.State.CompletedQuests.Contains("dawn.quest.tools") &&
                 _sim.EventCount("discovered", "dawn.homestead") == 0)
            DrawObjectiveMarker(Project(0, 0), Distance(0, 0, Position), false, hud);

        // One receipt per successful inventory transaction. It sits clear of the
        // work-in-progress label when the same deposit is harvested repeatedly.
        if (_gatherConfirmTime > 0 && _gatheredItem is not null)
        {
            vec2 point = Project(_gatherConfirmPoint.X, _gatherConfirmPoint.Y);
            float t = Math.Clamp((float)(1 - _gatherConfirmTime / .62), 0, 1);
            float rise = _reduceLocatorMotion ? 0 : 13 * t;
            float opacity = _reduceLocatorMotion ? 1 : Math.Clamp((1 - t) * 5, 0, 1);
            string delta = "+" + _gatheredAmount;
            float width = 42 + UiTextWidth(delta, 1.2f);
            float x = point.X - width / 2, y = point.Y - 126 - rise;
            if (DawnHudLayout.DeviceLabelAvoidsHud(x, y, width, hud, 34))
            {
                _canvas.Skin("panel_soft", x, y, width, 34, .043f, col.White * opacity);
                _canvas.ItemIcon(_gatheredItem, x + 6, y + 4, 26, 26, col.White * opacity);
                _canvas.Text(delta, x + 35, y + 6, 1.2f, DawnCanvas.Ink * opacity, .038f);
            }
        }

        if (_gatherNode is null || _gatherProgress <= 0 ||
            !_save.ResourceNodes.TryGetValue(_gatherNode, out var resource)) return;
        vec2 deposit = Project(resource.X, resource.Y);
        string name = DawnText.Format("ExhibitGather", _catalog.Items[resource.ItemId].Name);
        float labelWidth = MathF.Max(134, UiTextWidth(name) + 48);
        float labelX = deposit.X - labelWidth * .5f, labelY = deposit.Y - 80;
        if (!DawnHudLayout.DeviceLabelAvoidsHud(labelX, labelY, labelWidth, hud, 40)) return;
        _canvas.Skin("panel", labelX, labelY, labelWidth, 38, .043f);
        _canvas.ItemIcon(resource.ItemId, labelX + 7, labelY + 3, 22, 22);
        _canvas.Text(name, labelX + 34, labelY + 5, 1, DawnCanvas.Ink, .041f);
        _canvas.Box(labelX + 8, labelY + 28, labelWidth - 16, 4, new col(62, 81, 74), .040f);
        float progress = Math.Clamp((float)(_gatherProgress / _gatherDuration), 0, 1);
        _canvas.Box(labelX + 8, labelY + 28, (labelWidth - 16) * progress, 4, DawnCanvas.Jade, .039f);
    }

    private void DrawObjectiveMarker(vec2 point,double distance,bool book,DawnHudVisibility hud)
    {
        bool near=book&&distance<2&&_placingType is null&&!_linkingMode;
        vec2 direction=point-new vec2(640,360);
        float ax=MathF.Abs(direction.X),ay=MathF.Abs(direction.Y);
        int arrow=ax>ay*2 ? (direction.X<0?0:1) :
            ay>ax*2 ? (direction.Y<0?2:3) :
            direction.X<0 ? (direction.Y<0?4:5) : (direction.Y<0?6:7);
        string label=near?DawnText.Get("ExhibitBookInteract"):
            DawnText.Format(book?"ExhibitBookDistance":"ExhibitHomeDistance","",distance).TrimStart();
        float width=UiTextWidth(label,1.12f)+44;
        float x=point.X-width*.5f,y=point.Y-104;
        bool anchored=DawnHudLayout.DeviceLabelAvoidsHud(x,y,width,hud,near?70:64);
        if(!anchored)
        {
            // Bring distant or HUD-occluded targets back to the edge of the
            // usable view along their actual bearing from the player.
            vec2 centre=new(640,360);
            float t=MathF.Min(1,MathF.Min((610-width*.5f)/MathF.Max(ax,1),202/MathF.Max(ay,1)));
            bool placed=false;
            for(int step=0;step<=8;step++)
            {
                vec2 pin=centre+direction*(t*(1-step/8f));
                x=pin.X-width*.5f;y=pin.Y-18;
                if(DawnHudLayout.DeviceLabelAvoidsHud(x,y,width,hud,near?38:31)){placed=true;break;}
            }
            if(!placed)return;
        }
        // The highlighted book can be collected by clicking its own prompt. Reuse the
        // same distance, inventory, and dialogue transaction as the Interact button.
        if (near)
        {
            _canvas.Button(label, x, y, width, Interact, interfaceIcon: "interact");
            if (anchored)
                _canvas.Picture("Demo/Dawn/Art/UI/objective_marker_near.png", x + width / 2 - 12, y + 38, 24, 32, depth: .043f);
            return;
        }
        _canvas.Skin("panel",x,y,width,31,.043f);
        if(near)_canvas.Picture("Demo/Dawn/Art/UI/icon_pin.png",x+7,y+5,22,22,depth:.041f);
        else _canvas.Picture("Demo/Dawn/Art/UI/objective_arrows_8.png",x+9,y+7,18,18,depth:.041f,source:new rect(arrow*16,0,16,16));
        _canvas.Text(label,x+34,y+6,1.12f,near?DawnCanvas.Ink:DawnCanvas.Amber,.040f);
        // The pin sits below its label only if the complete footprint clears the HUD.
        if(anchored)_canvas.Picture("Demo/Dawn/Art/UI/objective_marker"+(near?"_near":"")+".png",x+width*.5f-12,y+31,24,32,depth:.043f);
    }
}


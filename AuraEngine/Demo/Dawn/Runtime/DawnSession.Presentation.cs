using AuraEngine.Framework;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    // Visual duration only. The simulation is paused and the crossing already
    // committed; this transient timer is deliberately absent from the save schema.
    private const double PortalPresentationSeconds=2;
    private bool _portalPresentationActive;
    private double _portalPresentationElapsed;

    private void BeginPortalPresentation()
    {
        _portalPresentationActive=true;_portalPresentationElapsed=0;
        SetOverlay("portal_transition");
        SceneData.World.GlobalData.TimeFlow=false;
        _audio.Play(DawnAudioCue.Portal);
    }

    /// <returns>True when the visual transition owns this update's input/simulation.</returns>
    private bool UpdatePortalPresentation(double seconds)
    {
        if(!_portalPresentationActive||_overlay=="pause")return false;
        if(_overlay!="portal_transition"){_portalPresentationActive=false;return false;}
        SceneData.World.GlobalData.TimeFlow=false;
        // Dispatch only the already-rendered full-screen no-op owner. This clears
        // repeated clicks without exposing the world or the consumed portal button.
        _canvas.DispatchClick();
        _portalPresentationElapsed+=seconds;
        if(_portalPresentationElapsed>=PortalPresentationSeconds)
        {
            _portalPresentationActive=false;
            _save.EndingShown=true;SetOverlay("ending");Save();
            _audio.Play(DawnAudioCue.Research);
        }
        SyncPlayer();
        return true;
    }

    private void PresentationArt(string path,float x,float y,float width,float height,float opacity=1,float depth=.01f)
    {
        var texture=_canvas.Texture(path);
        float scale=MathF.Min(width/texture.Width,height/texture.Height);
        float actualWidth=texture.Width*scale,actualHeight=texture.Height*scale;
        _canvas.Picture(texture,x+(width-actualWidth)*.5f,y+(height-actualHeight)*.5f,actualWidth,actualHeight,col.White*opacity,depth);
    }

    private void DrawPortalConfirmation()
    {
        UiTextBlock(DawnText.Get("PortalHelp"),220,175,520,1.1f,maxLines:9);
        _canvas.Text(DawnText.Format("PortalHeldTalisman",_sim.Inventory.Count("dawn.ancient_talisman")),220,375,1,DawnCanvas.Amber,.01f);
        PresentationArt("Demo/Dawn/Art/portal-ground-v2.png",765,152,270,330);
        PresentationArt("Demo/Dawn/Art/ancient-talisman-v1.png",744,351,90,120);
        bool available=_sim.Inventory.Count("dawn.ancient_talisman")>0&&!_save.TalismanConsumed
            &&_save.SealOpen&&_sim.State.UnlockedTech.Contains("dawn.tech.ancient")&&Distance(18,-18,Position)<=2;
        UiButton(DawnText.Get("CrossPortal"),220,460,470,CrossPortal,available);
        if(!available)UiTextBlock(DawnText.Get("PortalUnavailable"),220,515,680,1,DawnCanvas.Muted,2);
        else UiTextBlock(DawnText.Get("PortalCommitHelp"),220,515,680,1,DawnCanvas.Muted,2);
    }

    private void DrawPortalPresentation()
    {
        float elapsed = (float)(_portalPresentationElapsed / PortalPresentationSeconds);
        var shot = DawnCrossingShot.Sample(elapsed, _reduceLocatorMotion);
        _canvas.HitArea(0, 0, 1280, 720, () => {});
        _canvas.Box(-1000, -1000, 3280, 2720, new col(8, 22, 29), .10f);
        if (shot.Vista < 1)
        {
            _canvas.Picture(_skyCanvas.Texture("Demo/Dawn/Art/cloudsea-overhead-v2.png"),
                0, 0, 1280, 720, col.White * .7f, .09f);
            float size = 408 * shot.GateScale;
            PresentationArt("Demo/Dawn/Art/portal-ground-v2.png", (1280 - size) / 2, (580 - size) / 2,
                size, size, depth: .07f);
            if (shot.Talisman > 0)
                PresentationArt("Demo/Dawn/Art/ancient-talisman-v1.png", 586, 200, 108, 142, shot.Talisman, .06f);
        }
        if (shot.Vista > 0)
            _canvas.Picture("Demo/Dawn/Art/sky-v1.png", 0, 0, 1280, 720, col.White * shot.Vista, .05f);
        _canvas.Shade(0, 310, 1280, 410, new col(7, 22, 29), true, .04f);
        _canvas.Box(74, 541, 56, 3, DawnCanvas.Amber, .035f);
        _canvas.Text(DawnText.Get(shot.Arrival ? "PortalTransitionArrival" : "PortalTransitionOpening"),
            72, 568, 2.1f, DawnCanvas.Ink, .03f);
        _canvas.Text(DawnText.Get("PortalTransitionSaved"), 75, 632, 1.12f, DawnCanvas.Ink, .03f);
    }

    private void EndingStat(string key, string value, float x, float y)
    {
        var ink = new col(51, 52, 42);
        _canvas.Text(DawnText.Get(key), x, y, 1.03f, new col(93, 76, 52), .025f);
        _canvas.Text(FitUiText(value, 192, 1.52f), x, y + 25, 1.52f, ink, .024f);
    }

    private void DrawChapterEnding()
    {
        _canvas.HitArea(0, 0, 1280, 720, () => {});
        _canvas.Box(-1000, -1000, 3280, 2720, new col(13, 30, 36), .10f);
        _canvas.Picture("Demo/Dawn/Art/sky-v1.png", 0, 0, 1280, 720, depth: .09f);
        _canvas.Shade(0, 160, 1280, 540, new col(7, 23, 30), true, .08f);
        _canvas.Box(0, 700, 1280, 20, new col(7, 23, 30), .08f);

        _canvas.Text(DawnText.Get("EndingArrivalPlace"), 61, 366, 1.28f, DawnCanvas.Ink, .06f);
        _canvas.Box(61, 408, 64, 3, DawnCanvas.Amber, .06f);
        _canvas.Text(DawnText.Get("EndingChapterTitle"), 57, 431, 2.65f, DawnCanvas.Ink, .05f);
        UiTextBlock(DawnText.Get("EndingArrivalNarrative"), 62, 510, 448, 1.12f, DawnCanvas.Ink, 5);
        _canvas.Text(DawnText.Get("CandidateVersion"), 62, 656, 1, DawnCanvas.Muted, .03f);

        // A written record of this particular run. All six measurements come directly
        // from the active save/simulation, including after Continue and chapter review.
        var ink = new col(48, 53, 44);
        var bronze = new col(99, 70, 40);
        const float right = 553;
        _canvas.Skin("book_page", right, 104, 682, 450, .04f);
        _canvas.Text(DawnText.Get("EndingArrivalSaved"), right + 31, 140, 1.18f, bronze, .03f);
        _canvas.Box(right + 31, 177, 620, 1, bronze * .70f, .03f);
        long seconds = (long)Math.Floor(_save.GameSeconds);
        EndingStat("EndingStatTime", DawnText.Format("EndingTimeValue", seconds / 60, seconds % 60), right + 32, 199);
        EndingStat("EndingStatXP", _sim.State.XP.ToString(), right + 245, 199);
        EndingStat("EndingStatAutomation", _sim.EventCount("automation", "dawn.copper_plate").ToString(), right + 449, 199);
        EndingStat("EndingStatTechnology", DawnText.Format("EndingCountValue", _sim.State.UnlockedTech.Count,
            _catalog.Technologies.Count), right + 32, 288);
        EndingStat("EndingStatQuests", DawnText.Format("EndingCountValue", _sim.State.CompletedQuests.Count,
            _catalog.Quests.Count), right + 245, 288);
        EndingStat("EndingStatDevices", _sim.State.Devices.Count.ToString(), right + 449, 288);
        _canvas.Box(right + 31, 370, 620, 1, bronze * .70f, .03f);
        _canvas.Text(DawnText.Get("EndingFutureTitle"), right + 32, 399, 1.20f, bronze, .02f);
        UiTextBlock(DawnText.Get("EndingFutureDirection"), right + 32, 442, 612, 1.05f, ink, 4);

        UiButton(DawnText.Get("EndingExplore"), right, 582, 202, () => SetOverlay(""));
        UiButton(DawnText.Get("EndingHome"), right + 216, 582, 253, () =>
        {
            SceneData.PlayerController.Entity.Data.Location = new(0, 0);
            SetOverlay("");
            Save();
        });
        UiButton(DawnText.Get("EndingCapture"), right + 483, 582, 199, () => _captureRequested = true);
        _canvas.Text(DawnText.Get("EndingReviewHelp"), right + 4, 642, 1, DawnCanvas.Ink, .01f);
    }

    private readonly DawnCanvas _skyCanvas=new();
    internal void PreviewCloud(byte[] bytes) => _skyCanvas.PreviewCloud(bytes);
    public void DrawGround(IFrameEventArgs args)=>_groundArt.DrawGround(args);
    private rect? _cliffStripBounds;
    private rect CliffStripBounds()
    {
        if(_cliffStripBounds is { } cached)return cached;
        var texture=_skyCanvas.Texture("Demo/Dawn/Art/cliff-edge-v2.png");
        var pixels=new col[texture.Width*texture.Height];texture.GetData(pixels);
        int top=texture.Height,bottom=-1;
        for(int y=0;y<texture.Height;y++)for(int x=0;x<texture.Width;x++)
            if(pixels[y*texture.Width+x].A>=220){top=Math.Min(top,y);bottom=Math.Max(bottom,y);}
        if(bottom<top)throw new System.IO.InvalidDataException("Cliff edge has no opaque pixels.");
        // Preserve the full horizontal span for tiling; crop only transparent vertical margins.
        return (_cliffStripBounds=new rect(0,top,texture.Width,bottom-top+1)).Value;
    }
    private void DrawIslandRim()
    {
        var bounds=CliffStripBounds();
        foreach(var edge in DawnIslandRim.SouthEdges)
        {
            vec2 screen=new vec2(edge.X,edge.Y)*SceneData.Camera.ViewTransform+GameStates.Global.Window.Size*.5f;
            vec2 point=(screen-_skyCanvas.Offset)/_skyCanvas.Scale;
            float tile=SceneData.Camera.Scale/_skyCanvas.Scale;
            if(point.X+tile<0||point.X>1280||point.Y+tile*1.2f<0||point.Y-tile*.08f>720)continue;
            int slice=((edge.X%4)+4)%4;
            float left=MathF.Floor(bounds.Width*slice/4f),right=MathF.Floor(bounds.Width*(slice+1)/4f);
            // Overlap the turf by .08 cell under the World surface; no floating whole-island sprites.
            _skyCanvas.Picture("Demo/Dawn/Art/cliff-edge-v2.png",point.X,point.Y-tile*.08f,tile+.25f,tile*1.2f,
                source:new rect(left,bounds.Y,right-left,bounds.Height));
        }
    }
    public void DrawSkyBackground(float sceneTime)
    {
        _skyCanvas.Begin();
        _skyCanvas.Box(-1000,-1000,3280,2720,new col(102,166,178));
        _skyCanvas.Picture("Demo/Dawn/Art/cloudsea-overhead-v2.png",-20-MathF.Sin(sceneTime*.0008f)*8,-18,1320,756);
        DrawIslandRim();
    }

    private void DrawCombatAndTravel()
    {
        foreach(var enemy in _save.EnemyStates.Values)
        {
            if(enemy.Defeated||!_brains.TryGetValue(enemy.Id,out var brain))continue;
            if(brain.Phase is "windup" or "charge")
            {
                bool charging=brain.Phase=="charge";
                for(float distance=0;distance<4.8f;distance+=.22f)
                {
                    var point=Project(enemy.X+brain.Direction.X*distance,enemy.Y+brain.Direction.Y*distance);
                    _canvas.Box(point.X-3,point.Y-3,6,6,charging?new col(224,99,64,210):new col(238,185,81,150),.046f);
                }
            }
        }
        if(_attackVisual>0)
        {
            float angle=MathF.Atan2(_facing.Y,_facing.X),progress=1-_attackVisual/.18f;
            for(int i=0;i<13;i++)
            {
                float arc=angle-.9f+progress*1.8f-i*.045f;
                vec2 point=Project(Position.X+MathF.Cos(arc)*1.1,Position.Y+MathF.Sin(arc)*1.1-.45);
                _canvas.Box(point.X-3,point.Y-3,6,6,new col(242,225,168,220-i*12),.045f);
            }
        }
        if(HasMouseMove)
        {
            var target=_mousePath[^1];vec2 point=Project(target.X,target.Y);
            for(int i=0;i<16;i++)
            {
                float angle=i*MathF.PI/8;_canvas.Box(point.X+MathF.Cos(angle)*9-1,point.Y+MathF.Sin(angle)*5-1,3,3,DawnCanvas.Jade,.045f);
            }
        }
        if(_flying)
        {
            // UpdateFlight tests progress 0.40..0.55 and |lane| < 0.7 on the current
            // origin/target segment, including return and abort flights.
            vec2 minimum=new(float.MaxValue,float.MaxValue),maximum=new(float.MinValue,float.MinValue);
            for(int i=0;i<8;i++)
            {
                double progress=.4+.15*i/7.0;
                vec2 centre=vec2.Lerp(_flightOrigin,_flightTarget,(float)progress);
                for(int side=-1;side<=1;side+=2)
                {
                    vec2 point=Project(centre.X,centre.Y+side*.7*Math.Sin(progress*Math.PI));
                    minimum=new(MathF.Min(minimum.X,point.X),MathF.Min(minimum.Y,point.Y));
                    maximum=new(MathF.Max(maximum.X,point.X),MathF.Max(maximum.Y,point.Y));
                }
            }
            // Reviewed alpha>=220 bounds of the original transparent PNG; see ART_DAWN_WIND_20261024.md.
            // Fit instead of stretching: abort routes can have a short, sloped wind band.
            float fit=MathF.Min((maximum.X-minimum.X)/1879f,(maximum.Y-minimum.Y)/542f);
            float width=1879*fit,height=542*fit;vec2 centrePoint=(minimum+maximum)*.5f;
            if(fit>0)_canvas.Picture("Demo/Dawn/Art/wind-gust-v1.png",centrePoint.X-width*.5f,centrePoint.Y-height*.5f,width,height,
                depth:.045f,source:new rect(65,171,1879,542));
        }
    }
}

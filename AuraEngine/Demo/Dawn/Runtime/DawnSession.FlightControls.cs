using AuraEngine.Development;
using AuraEngine.Framework;
using Microsoft.Xna.Framework;
using System;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private readonly DawnFlightPreparation _flightPreparation=new();
    private double? _flightMouseLaneTarget;
    private double _flightMouseSpeed=1;
    private bool _flightControlsReturning;
    private vec2 _flightControlsOrigin,_flightControlsTarget;

    private void ResetFlightControls()
    {
        _flightMouseLaneTarget=null;
        _flightMouseSpeed=1;
        _flightControlsReturning=_flightReturning;
        _flightControlsOrigin=_flightOrigin;_flightControlsTarget=_flightTarget;
    }
    private void DrawFlightPreparation()
    {
        UiTextBlock(DawnText.Get("FlightPreparationHelp"),220,448,820,1,DawnCanvas.Muted,1);
        void Choice(string key,DawnFlightLane lane,float x)
        {
            string label=DawnText.Get(key);
            if(_flightPreparation.Choice==lane)label=DawnText.Format("FlightSelectedControl",label);
            else if(_flightPreparation.Choice is null&&lane==DawnFlightLane.Center)label=DawnText.Get("FlightPreparationDefault");
            UiButton(label,x,478,180,()=>_flightPreparation.Select(lane));
        }
        Choice("FlightLaneLeft",DawnFlightLane.Left,220);
        Choice("FlightLaneCenter",DawnFlightLane.Center,410);
        Choice("FlightLaneRight",DawnFlightLane.Right,600);
    }
    private void DrawFlightControls()
    {
        if(!_flying||_overlay.Length>0)return;
        // Generic button backgrounds use .08/.07, so keep this backing behind them.
        rect area=DawnHudLayout.FlightControls;
        _canvas.Box(area.X,area.Y,area.Width,area.Height,new col(12,28,32,242),.09f);
        _canvas.HitArea(area.X,area.Y,area.Width,area.Height,()=>{});
        _canvas.Text(DawnText.Get("FlightMouseHelp"),365,485,1,DawnCanvas.Muted,.04f);
        UiButton(DawnText.Get("FlightRequestReturn"),775,470,150,()=>SetOverlay("flight_abort"));
        _canvas.Text(DawnText.Get("FlightLaneLabel"),365,524,1,DawnCanvas.Ink,.04f);
        string LaneLabel(string key,double target)=>_flightMouseLaneTarget==target?DawnText.Format("FlightSelectedControl",DawnText.Get(key)):DawnText.Get(key);
        UiButton(LaneLabel("FlightLaneLeft",-3),455,512,150,()=>_flightMouseLaneTarget=-3);
        UiButton(LaneLabel("FlightLaneCenter",0),615,512,150,()=>_flightMouseLaneTarget=0);
        UiButton(LaneLabel("FlightLaneRight",3),775,512,150,()=>_flightMouseLaneTarget=3);
        _canvas.Text(DawnText.Get("FlightSpeedLabel"),365,574,1,DawnCanvas.Ink,.04f);
        string SpeedLabel(string key,double speed)=>_flightMouseSpeed==speed?DawnText.Format("FlightSelectedControl",DawnText.Get(key)):DawnText.Get(key);
        UiButton(SpeedLabel("FlightSpeedSlow",.85),455,562,150,()=>_flightMouseSpeed=.85);
        UiButton(SpeedLabel("FlightSpeedCruise",1),615,562,150,()=>_flightMouseSpeed=1);
        UiButton(SpeedLabel("FlightSpeedFast",1.15),775,562,150,()=>_flightMouseSpeed=1.15);
        _canvas.Text(DawnText.Format("FlightControlState",_flightLane,_flightMouseSpeed),365,606,1,DawnCanvas.Muted,.04f);
    }
    private void DrawWindowSizeControls()
    {
        var manager=GameStates.Global.ServiceProvider.GetService(typeof(GraphicsDeviceManager)) as GraphicsDeviceManager;
        UiButton(DawnText.Format("WindowSizeChoice",1280,720),620,410,160,()=>SetDawnWindowSize(1280,720),manager is not null);
        UiButton(DawnText.Format("WindowSizeChoice",1920,1080),800,410,160,()=>SetDawnWindowSize(1920,1080),manager is not null);
        UiTextBlock(DawnText.Get("WindowSizeHelp"),620,458,340,1,DawnCanvas.Muted,3);
    }
    private void SetDawnWindowSize(int width,int height)
    {
        if(SceneData.World.Settings.DemoId!="dawn")return;
        var manager=GameStates.Global.ServiceProvider.GetService(typeof(GraphicsDeviceManager)) as GraphicsDeviceManager;
        if(manager is null)return;
        int previousWidth=manager.PreferredBackBufferWidth,previousHeight=manager.PreferredBackBufferHeight;
        bool previousFullscreen=manager.IsFullScreen;
        try
        {
            manager.IsFullScreen=false;
            manager.PreferredBackBufferWidth=width;manager.PreferredBackBufferHeight=height;
            manager.ApplyChanges();
            _canvas.ClearInput();
        }
        catch(Exception failure)
        {
            DevelopmentRuntime.ReportException(failure,"dawn.window.resize");
            manager.IsFullScreen=previousFullscreen;
            manager.PreferredBackBufferWidth=previousWidth;manager.PreferredBackBufferHeight=previousHeight;
            try{manager.ApplyChanges();}
            catch(Exception rollbackFailure){throw new AggregateException(failure,rollbackFailure);}
            Toast(DawnText.Get("WindowSizeFailed"));
        }
    }
}

using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.IO;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed class DawnTitleScene : Scene<DawnTitleScene.TitleData>
{
    public sealed class TitleData : SceneData<SurfaceManager,ComponentManager<TitleData>>
    {
        public TitleArt Art { get; }
        public TitleData() { Art=new(){Surface=SurfaceManager.Default}; SurfaceManager.Default.Blend=BlendState.AlphaBlend; SurfaceManager.Default.RenderOrder=SpriteSortMode.Deferred; }
    }
    public DawnTitleScene()
    {
        GameStates.Global.Window.Title=DawnText.Get("WindowTitle");
        Data=new(); GameStates.Global.GameSettings.MasterAlpha=1;
    }
    public sealed class TitleArt : GameEntity<TitleData>
    {
        private readonly DawnCanvas _canvas=new();
        private string? _error;
        public override void Initialize(ISceneData data){base.Initialize(data);Destroy+=(_,_)=>_canvas.Dispose();}
        public override void Update(IFrameEventArgs args) => _canvas.DispatchClick();
        private void Try(Action action) { try{action();}catch(Exception exception){_error=exception.Message;Development.DevelopmentRuntime.ReportException(exception,"dawn.title");} }
        public override void Draw(IFrameEventArgs args)
        {
            _canvas.Begin();
            _canvas.Box(-200,-200,1680,1120,new col(12,24,30),.95f);
            _canvas.Picture("Demo/Dawn/Art/sky-v1.png",-20+MathF.Sin(args.SceneTime*.001f)*8,-18,1320,756,col.White,.70f);
            // A cinematic vista belongs here; top-down floor sprites do not float in the sky.
            _canvas.Skin("panel",60,70,430,570,.30f);
            _canvas.Text(DawnText.Get("Title"),95,105,3.5f,DawnCanvas.Jade);
            _canvas.Text(DawnText.Get("Subtitle"),98,179,1.2f,DawnCanvas.Muted);
            _canvas.Box(98,218,350,1,DawnCanvas.Amber,.20f);
            int row=0;
            foreach(string line in DawnText.Get("TitlePitch").Split('\n'))
                _canvas.Text(line,98,240+row++*29,1.25f,DawnCanvas.Ink);
            _canvas.Box(98,340,350,1,new col(65,101,91),.20f);
            _canvas.Button(DawnText.Get("NewGame"),98,365,350,()=>Try(DawnModule.NewGame));
            _canvas.Button(DawnText.Get("Continue"),98,416,350,()=>Try(()=>DawnModule.Continue()),File.Exists(DawnModule.SavePath));
            if(_error is not null)
            {
                _canvas.Text(DawnText.Get("SaveError"),98,480,1,DawnCanvas.Amber);
                _canvas.Text(_error.Length>48?_error[..48]:_error,98,510,.85f,DawnCanvas.Muted);
                _canvas.Button(DawnText.Get("LoadBackup"),98,550,350,()=>Try(()=>DawnModule.Continue(true)),File.Exists(DawnModule.SavePath+".bak"));
            }
            else _canvas.Button(DawnText.Get("Exit"),98,467,350,GameStates.ExitGame);
            _canvas.Text(DawnText.Get("CandidateVersion"),760,670,1,DawnCanvas.Muted);
        }
    }
    public override void Leave(){base.Leave();}
}

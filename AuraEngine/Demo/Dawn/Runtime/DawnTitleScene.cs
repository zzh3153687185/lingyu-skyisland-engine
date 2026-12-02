using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.IO;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed class DawnTitleScene : Scene<DawnTitleScene.TitleData>
{
    public sealed class TitleData : SceneData<SurfaceManager, ComponentManager<TitleData>>
    {
        public TitleArt Art { get; }

        public TitleData()
        {
            Art = new() { Surface = SurfaceManager.Default };
            SurfaceManager.Default.Blend = BlendState.AlphaBlend;
            SurfaceManager.Default.RenderOrder = SpriteSortMode.Deferred;
        }
    }

    public DawnTitleScene()
    {
        GameStates.Global.Window.Title = DawnText.Get("WindowTitle");
        Data = new();
        GameStates.Global.GameSettings.MasterAlpha = 1;
    }

    public sealed class TitleArt : GameEntity<TitleData>
    {
        private readonly DawnCanvas _canvas = new();
        private string? _error;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            Destroy += (_, _) => _canvas.Dispose();
        }

        public override void Update(IFrameEventArgs args) => _canvas.DispatchClick();

        private void Try(Action action)
        {
            try { action(); }
            catch (Exception exception)
            {
                _error = exception.Message;
                Development.DevelopmentRuntime.ReportException(exception, "dawn.title");
            }
        }

        public override void Draw(IFrameEventArgs args)
        {
            _canvas.Begin();
            var shadow = new col(8, 26, 34);
            _canvas.Box(-1000, -1000, 3280, 2720, shadow, .95f);
            _canvas.Picture("Demo/Dawn/Art/sky-v1.png", 0, 0, 1280, 720, depth: .90f);
            // Leave the sunrise and cliffs visible beside the menu.
            _canvas.Shade(420, 0, 490, 720, shadow, false, .82f);
            _canvas.Box(910, 0, 370, 720, shadow, .82f);
            _canvas.Shade(0, 515, 1280, 205, new col(9, 29, 33) * .65f, true, .80f);

            const float left = 885, width = 315;
            _canvas.Text(DawnText.Get("Subtitle"), left + 3, 101, 1.22f, DawnCanvas.Amber);
            _canvas.Text(DawnText.Get("Title"), left - 3, 139, 5.8f, DawnCanvas.Ink);
            _canvas.Box(left, 265, 64, 3, DawnCanvas.Amber);
            float y = 292;
            foreach (string line in DawnText.Get("TitlePitch").Split('\n'))
            {
                _canvas.Text(line, left, y, 1.37f, DawnCanvas.Ink);
                y += 32;
            }

            bool hasJourney = File.Exists(DawnModule.SavePath);
            Action newJourney = () => Try(DawnModule.NewGame);
            Action resume = () => Try(() => DawnModule.Continue());
            _canvas.Button(DawnText.Get(hasJourney ? "Continue" : "NewGame"), left, 423, width,
                hasJourney ? resume : newJourney);
            _canvas.Box(left, 426, 3, 32, DawnCanvas.Amber, .03f);
            _canvas.Button(DawnText.Get(hasJourney ? "NewGame" : "Continue"), left, 471, width,
                hasJourney ? newJourney : resume, hasJourney);
            _canvas.Button(DawnText.Get("Exit"), left, 519, width, GameStates.ExitGame);
            if (_error is not null || (!hasJourney && File.Exists(DawnModule.SavePath + ".bak")))
            {
                if (_error is not null)
                {
                    _canvas.Text(DawnText.Get("SaveError"), left, 571, 1, DawnCanvas.Amber);
                    _canvas.Text(_error.Length > 18 ? _error[..17] + "…" : _error,
                        left, 597, 1, DawnCanvas.Muted);
                }
                _canvas.Button(DawnText.Get("LoadBackup"), left, 626, width,
                    () => Try(() => DawnModule.Continue(true)), File.Exists(DawnModule.SavePath + ".bak"));
            }
            _canvas.Text(DawnText.Get("CandidateVersion"), 40, 670, 1, DawnCanvas.Ink);
        }
    }
}

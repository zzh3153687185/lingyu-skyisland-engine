using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Diagnostics;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene : Scene<IWorldSceneData>
{
    public WorldScene(World world)
    {
        this.Data = new WorldSceneData(world);
        this.Data.EasingManager.Create(30f, 0.0f, 1.0f).Run(x =>
        {
            GameStates.Global.GameSettings.MasterAlpha = x;
        });
    }

    private Stopwatch _drawTimer = new Stopwatch();
    private class FrameEventArgs() : IFrameEventArgs
    {
        public float SceneTime { get; set; }
        public float TimeElapsed { get; set; }
    }
    private FrameEventArgs _offlineArgs = new();

    public override void Leave()
    {
        base.Leave();
    }

    public override RenderTarget2D Draw(GameTime args)
    {
        if (!this._drawTimer.IsRunning) this._drawTimer.Start();
        float msElapsed = this._drawTimer.ElapsedTicks * 1000f / Stopwatch.Frequency;
        this._offlineArgs.TimeElapsed = msElapsed;
        this._offlineArgs.SceneTime = this.SceneTime;
        this._drawTimer.Restart();

        var rque = this.Data.OfflineRenderQueue as OfflineRenderQueue;
        rque?.StartFrame();
        RenderTarget2D result = base.Draw(args);
        this.Data.Dawn?.CaptureIfRequested(result);
        rque?.LeaveFrame(this._offlineArgs);
        return result;
    }
}

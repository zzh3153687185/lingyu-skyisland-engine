using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene : Scene<IWorldSceneData>
{
    private WorldSceneData _data;
    public WorldScene(World world)
    {
        this.Data = this._data = new WorldSceneData(world);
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

    public override RenderTarget2D Draw(GameTime args)
    {
        if (!this._drawTimer.IsRunning) this._drawTimer.Start();
        float msElapsed = this._drawTimer.ElapsedTicks * 1000f / Stopwatch.Frequency;
        this._offlineArgs.TimeElapsed = msElapsed;
        this._offlineArgs.SceneTime = this.SceneTime;
        this._drawTimer.Restart();

        this._data.OfflineRenderQueue.StartFrame();
        RenderTarget2D result = base.Draw(args);
        this._data.OfflineRenderQueue.LeaveFrame(_offlineArgs);
        return result;
    }
}

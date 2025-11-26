using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using AuraEngine.Framework;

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
}

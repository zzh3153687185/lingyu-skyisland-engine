using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using System;
using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene : Scene<IWorldSceneData>
{
    public WorldScene(World world)
    {
        this.Data = new WorldSceneData(world);
        this.Data.EasingManager.Create(30f, 0.0f, 1.0f).Run(x => { 
            GameStates.Global.GameSettings.MasterAlpha = x;
        });
    }
}

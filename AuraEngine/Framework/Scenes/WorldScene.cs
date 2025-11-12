using AuraEngine.Framework.Objects;
using System;
using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene : Scene<IWorldSceneData>
{
    public WorldScene()
    {
        this.Data = new WorldSceneData();
    }
}

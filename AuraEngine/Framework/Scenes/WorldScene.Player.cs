using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene
{
    private class Player : GameEntity<IWorldSceneData>, IWorldEntity, IPlayer
    {
        public vec2 Location { get; private set; }
        public float Rotation { get; private set; }

        ForceLoadSpot _forceLoader = null!;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            this.AddInstance(_forceLoader = new(this));
        }

        public override void Draw(IFrameEventArgs args)
        { 
        }
        public override void Update(IFrameEventArgs args)
        { 
        }
    }
}

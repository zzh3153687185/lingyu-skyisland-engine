using AuraEngine.Framework.Render;

namespace AuraEngine.Framework.Objects
{
    public abstract partial class GameEntity<T> : GameObject<T>, IDrawableObject where T : class, ISceneData
    {
        public required ISurface Surface { get; init; }

        public abstract void Draw(IFrameEventArgs args);
    }
}

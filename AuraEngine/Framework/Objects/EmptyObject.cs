namespace AuraEngine.Framework.Objects
{
    public sealed class EmptyObject<T> : GameObject<T> where T : class, ISceneData
    {
        public override void Update(IFrameEventArgs args)
        {
        }
    }
    public sealed class EmptyObject: GameObject<ISceneData> {
        public override void Update(IFrameEventArgs args)
        {
        }
    }
}

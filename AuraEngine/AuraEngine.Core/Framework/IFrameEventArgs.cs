namespace AuraEngine.Framework
{
    public interface IFrameEventArgs : IGameEventArgs
    {
        public float TimeElapsed { get; }
    }
}

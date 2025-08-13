namespace AuraEngine.Framework
{
    public interface IFrameEventArgs : IGameEventArgs
    {
        /// <summary>
        /// Time elapsed. Counted by standard frame time. 1 standard frame is 16 ms.
        /// </summary>
        public float TimeElapsed { get; }
    }
}

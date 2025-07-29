using System.Collections.Generic;

namespace AuraEngine.Framework.Objects
{
    public interface ISurfaceDrawArgs : IFrameEventArgs
    {
        IEnumerable<IDrawableObject> DrawableObjects { get; } 
    }
}

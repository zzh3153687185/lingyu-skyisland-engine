using AuraEngine.Framework;
using System;
using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Sandbox;

public interface IWorldEntity<out T> : IWorldEntity where T : IEntityData
{
    new T Data { get; }
}

public interface IWorldEntity
{ 
    Guid Id { get; }
    bool Disposed { get; }
    IEntityData Data { get; }

    /// <summary>
    /// Unload this entity to file and mark disposed. 
    /// </summary>
    void Delete();

    /// <summary>
    /// Permanently remove this entity and related files.
    /// </summary>
    void Dispose();
    void UIPreDraw(IFrameEventArgs args);
    void UIUpdate(IUIUpdateArgs args);
}

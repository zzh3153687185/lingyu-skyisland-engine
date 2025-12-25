using AuraEngine.Framework.Physics;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Scenes.Worlds;

/// <summary>
/// Defines a step in the world block render group pipeline that can be initialized, updated, and drawn within a rendering context.
/// </summary>
/// <remarks>Implementations of this interface are responsible for managing their own resources and must be
/// disposed of when no longer needed. The interface is typically used to represent a modular stage in a rendering
/// workflow, such as preparing, updating, or drawing a group of renderable objects. Thread safety and reentrancy are
/// not guaranteed and depend on the specific implementation.</remarks>
public interface IRenderGroupStep : IDisposable
{ 
    /// <summary>
    /// Gets a value indicating whether the object has been disposed.
    /// </summary>
    public bool Disposed { get; }

    public void Initialize(IWorldSceneData sceneData, IReadonlyBlockChunk chunk, vec2i groupLocalCoord);

    public void Update(IRenderGroupArgs args);

    public void Draw();

    public void AcceptMomentum(MomentumDistribution momentum);

    public static recti ToDrawArea(vec2i groupLocalCoord)
    {
        int groupSize = BlockChunk.GROUP_SIZE;
        var viewport = new recti(
            groupLocalCoord * groupSize,
            new vec2i(groupSize - 1, groupSize - 1)
        );
        return viewport;
    }

    void BlockChange(vec2i loc, BlockTemplate newBlock);
}

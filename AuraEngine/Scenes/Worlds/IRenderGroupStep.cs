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

    /// <summary>
    /// Initializes the object with the specified world scene data, a 3x3 grid of block chunks, and the local group
    /// coordinates.
    /// </summary>
    /// <param name="sceneData">The world scene data to use for initialization. Cannot be null.</param>
    /// <param name="chunk3x3Grid">An array containing the 3x3 grid of block chunks surrounding the target area. The array must contain exactly 9
    /// elements, corresponding to the neighboring chunks in a 3x3 layout.</param>
    /// <param name="groupLocalCoord">The group coordinates of the chunk3x3Grid[4]'s render group grid.</param>
    public void Initialize(IWorldSceneData sceneData, IReadonlyBlockChunk[] chunk3x3Grid, vec2i groupLocalCoord);

    public recti GroupWorldArea { get; }

    public void Update(IRenderGroupArgs args);

    public void DrawBlock();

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
    void DrawEntity(ReadOnlySpan<IWorldEntity> entities);
}

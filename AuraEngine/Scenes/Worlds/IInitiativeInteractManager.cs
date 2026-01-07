
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    /// <summary>
    /// This interface defines the interacter on the willing of player and other initiative entities. <br/> 
    /// Every player input including other players in different clients will be processed by this manager.<br/> 
    /// Entity behavior will be processed by this manager as well.<br/> 
    /// Simulate these behavior on their devices and notice the server if there will be changes on the world.<br/> 
    /// </summary>
    public interface IClientInitiativeInteractManager
    {
        event Action<IBlockBreakArgs>? AfterOverlayBreak;

        DigActionResult Dig(IWorldEntity<IDigAnimator> digger, vec2 loc);

        void BreakBlock(IWorldEntity breaker, vec2i loc);

        /// <summary>
        /// If this scene is held by server, world data should be saved. <br/>
        /// For client which does not have world data, save cache or do nothing.
        /// </summary>
        void SaveWorld();

        void RunCraftRecipe(IRecipeInfo currentRecipe, IPlayerEntityData entityData);
    }
}
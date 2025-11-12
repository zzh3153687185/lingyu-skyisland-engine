using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Objects
{
    /// <summary>
    /// Defines the interface for game objects in the Aura Engine framework.
    /// The game objects form a tree, where each game object can have multiple sub-objects.
    /// </summary>
    public interface IGameObject
    {
        /// <summary>
        /// Get the resources provided by scene. 
        /// </summary>
        ISceneData SceneData { get; }
        /// <summary>
        /// Initialize the game object instance with the provided scene data.
        /// </summary>
        /// <param name="data"></param>
        void Initialize(ISceneData data);
        /// <summary>
        /// Add a new sub-object to the game object.
        /// </summary>
        void AddInstance(IGameObject subObject);
        /// <summary>
        /// Update the game object instance, this is called every frame.
        /// </summary>
        void Update(IFrameEventArgs args);
        /// <summary>
        /// Remove the disposed sub-object, then recursively extracts the sub-objects instances to target list.
        /// </summary>
        /// <returns></returns>
        void Extract(ICollection<IGameObject> target);
        /// <summary>
        /// Destroys the game object instance, this is called when the game object is no longer needed. You should also destroy all sub-objects in this method.
        /// </summary>
        void InstanceDestroy(IFrameEventArgs args);
        /// <summary>
        /// Indicates whether the game object has been destroyed.
        /// </summary>
        bool IsDestroyed { get; }
    }
}

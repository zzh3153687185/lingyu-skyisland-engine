using AuraEngine.Framework.Objects;
using System.Collections.Generic;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// Defines the interface for managing surfaces in the Aura Engine framework.
    /// </summary>
    public interface ISurfaceManager
    {
        /// <summary>
        /// The default surface where all drawable objects will be rendered finally.
        /// </summary>
        ISurface Default { get; }

        /// <summary>
        /// Get the surface by name. If the surface does not exist, throw an exception.
        /// </summary>
        /// <param name="name"></param>
        /// <returns></returns>
        ISurface Get(string name);

        /// <summary>
        /// Draw all surfaces and merge other surfaces to default surface as output.
        /// </summary>
        public void DrawAll(ISurfaceDrawArgs args);
    }
}
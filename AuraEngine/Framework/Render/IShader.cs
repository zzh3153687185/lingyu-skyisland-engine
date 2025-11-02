using Microsoft.Xna.Framework.Graphics;
using System.Collections;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// Defines the contract for a shader that manages effect parameters and textures for rendering operations.
    /// </summary>
    /// <remarks>Implementations of this interface provide mechanisms to apply uniform parameters and register
    /// textures to the graphics device. The interface exposes the underlying effect and indicates whether the shader
    /// has been disposed. Members should be used in accordance with the graphics device's lifecycle and resource
    /// management requirements.</remarks>
    public interface IShader
    {
        Effect InnerEffect { get; }
        bool Disposed { get; } 

        /// <summary>
        /// Write uniform arguments.
        /// </summary>
        void ApplyParameters();
        /// <summary>
        /// Write the register textures to graphic device
        /// </summary>
        void ApplyTextures(int offset);
    }
}
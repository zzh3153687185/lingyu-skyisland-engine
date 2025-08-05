using Microsoft.Xna.Framework.Graphics;
using System.Collections;

namespace AuraEngine.Framework.Render
{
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
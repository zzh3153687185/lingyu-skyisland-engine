using Microsoft.Xna.Framework.Graphics;
using System.Collections;

namespace AuraEngine.Framework.Render
{
    public interface IShader
    {
        Effect InnerEffect { get; }
        bool Disposed { get; } 

        /// <summary>
        /// Apply the effect and write uniform arguments.
        /// </summary>
        void Apply();
        /// <summary>
        /// Write the register textures to graphic device
        /// </summary>
        void ApplyTextures(int offset);
    }
}
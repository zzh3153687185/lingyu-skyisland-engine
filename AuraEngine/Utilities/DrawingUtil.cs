using AuraEngine.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Utilities
{
    public static class DrawingUtil
    {
        private static RenderTarget2D? _current = null;

        /// <summary>
        /// Applies the specified render target as the current render target for drawing operations.
        /// If target is null, objects will directly draw to window.
        /// </summary>
        /// <param name="target"></param>
        public static void UseRenderTarget(this RenderTarget2D? target)
        {
            if (target == _current) return;
            _current = target;
            GameStates.Global.Device.SetRenderTarget(target);
        } 

        public static void Clear(col color)
        {
            GameStates.Global.Device.Clear(color);
        }   
    }
}

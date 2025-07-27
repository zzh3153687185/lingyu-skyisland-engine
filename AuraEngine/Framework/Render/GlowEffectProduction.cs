using AuraEngine.Framework.Initialize; 
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Framework.Render
{
    public class GlowEffectProduction : RenderProduction
    {
        private static Effect GlowEffect { get; }
        [GameInitializer]
        public static void Initialize()
        {

        }

        public override RenderTarget2D Apply(RenderTarget2D source, IFrameEventArgs args)
        {
            throw new NotImplementedException("Glow effect production is not implemented yet.");
        }
    }
}

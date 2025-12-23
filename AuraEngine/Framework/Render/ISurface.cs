using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenTK.Graphics.ES20;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// Defines the interface for surfaces in the Aura Engine framework. Surfaces are used to render drawable objects.
    /// </summary>
    public interface ISurface : IComparable<ISurface>
    {
        /// <summary>
        /// The order of drawing. Lower priority will be drawed first.
        /// </summary>
        public float Priority { get; }

        /// <summary>
        /// Gets the name of the surface.
        /// </summary>
        public string Name { get; }
          
        /// <summary>
        /// Gets the render target for the surface. This is where drawable objects will be rendered. If EndDraw is not called, this may be null.
        /// </summary>
        public RenderTarget2D? RenderTarget { get; }

        /// <summary>
        /// The transform matrix applied to the surface. 
        /// </summary>
        Matrix ViewTransform { get; set; }
        col BackgroundColor { get; set; }

        /// <summary>
        /// Begins the drawing process for the surface. This method is called at the start of each frame to prepare the surface for rendering drawable objects.
        /// </summary>
        /// <param name="args"></param>
        public void BeginDraw(IFrameEventArgs args);

        /// <summary>
        /// Ends the drawing process for the surface. This method is called at the end of each frame to finalize the rendering of drawable objects.
        /// After this method is called, render target is updated and ready to use.
        /// </summary> 
        public void EndDraw();

        /// <summary>
        /// Appends a render production to the surface and return itself. Render productions are used for post effects or additional rendering steps on the surface.
        /// </summary>
        /// <param name="production"></param>
        [MemberNotNull(nameof(RenderTarget))]
        public T AppendProduction<T>(T production) where T : IRenderProduction;
         
        int IComparable<ISurface>.CompareTo(ISurface? other)
        {
            if (other == null) return -1;
            int g = this.Priority.CompareTo(other.Priority);
            if (g == 0) return this.Name.CompareTo(other.Name);
            return g;
        }

        /// <summary>
        /// Get the xy position on the surface from uv position
        /// </summary>
        /// <param name="u"></param>
        /// <param name="v"></param>
        /// <returns></returns>
        vec2 XY(float u, float v);

        public static bool operator <(ISurface left, ISurface right)
        {
            return left.CompareTo(right) < 0;
        }

        public static bool operator <=(ISurface left, ISurface right)
        {
            return left.CompareTo(right) <= 0;
        }

        public static bool operator >(ISurface left, ISurface right)
        {
            return left.CompareTo(right) > 0;
        }

        public static bool operator >=(ISurface left, ISurface right)
        {
            return left.CompareTo(right) >= 0;
        }
         
    }
}

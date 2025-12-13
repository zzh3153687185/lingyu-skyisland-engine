using System.Runtime.InteropServices;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// A shader that renders a bound shape (circle or rectangle) with adjustable parameters as mask.
    /// </summary>
    public class BoundShader : MGShader
    {
        public BoundShader() : base(Shaders.EffBound)
        {
        }

        public override void ApplyParameters()
        {
            base.ApplyParameters();
            InnerEffect.Parameters["iShape"]?.SetValue(this.Shape);
            InnerEffect.Parameters["iRadius"]?.SetValue(this.Radius);
            InnerEffect.Parameters["iWidth"]?.SetValue(this.Width);
        }
        /// <summary>
        /// The shape of bound. If value is 1, get circle. If value is 0, get rectangle.
        /// </summary>
        public float Shape { get; set; }

        /// <summary>
        /// The size in the bound
        /// </summary>
        public float Radius { get; set; } = 0.5f;

        /// <summary>
        /// The width of boundary line
        /// </summary>
        public float Width { get; set; } = 0.01f;
    }
}

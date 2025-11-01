using System.Runtime.InteropServices;

namespace AuraEngine.Framework.Render
{
    public class TransformShader : Shader
    {
        public TransformShader() : base(Shaders.EffTransform)
        {
        } 

        public override void ApplyParameters()
        {
            base.ApplyParameters();
            InnerEffect.Parameters["iScale"]?.SetValue(this.Scale);
            InnerEffect.Parameters["iRotate"]?.SetValue(this.Rotate);
            InnerEffect.Parameters["iOffset"]?.SetValue(this.Offset);
            InnerEffect.Parameters["iAlpha"]?.SetValue(this.Alpha);
            InnerEffect.Parameters["iBrimFade"]?.SetValue(this.BrimFade);
            InnerEffect.Parameters["iCentreUV"]?.SetValue(this.CentreUV);
        }

        // Uniform variables
        // float iScale;
        // float iRotate;
        // float2 iOffset;
        // float iAlpha;
        // float iBrimFade;
        // float2 iCentreUV;

        /// <summary>
        /// The scale of the texture.
        /// </summary>
        public float Scale { get; set; } = 1.0f;

        /// <summary>
        /// The rotation of the texture in radians.
        /// </summary>
        public float Rotate { get; set; } = 0.0f;

        /// <summary>
        /// The offset of the texture.
        /// </summary>
        public vec2 Offset { get; set; } = vec2.Zero;

        /// <summary>
        /// The alpha of the texture.
        /// </summary>
        public float Alpha { get; set; } = 1.0f;

        /// <summary>
        /// The brim fade of the texture.
        /// </summary>
        public float BrimFade { get; set; } = 0.0f;

        /// <summary>
        /// The centre UV of the texture.
        /// </summary>
        public vec2 CentreUV { get; set; } = new vec2(0.5f, 0.5f);
    }
}

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// A point light shader. Effect path: Content/Shaders/eff_point_light.fx
    /// </summary>
    public class PointLightShader : MGShader
    {
        public PointLightShader() : base(Shaders.EffPointLight)
        {
        }

        public override void ApplyParameters()
        {
            base.ApplyParameters();
            InnerEffect.Parameters["iOutIntensity"]?.SetValue(this.OutIntensity);
            InnerEffect.Parameters["iIntensity"]?.SetValue(this.Intensity);
            InnerEffect.Parameters["iRadius"]?.SetValue(this.Radius);
            InnerEffect.Parameters["iColor"]?.SetValue(this.Color.ToVector4());
            InnerEffect.Parameters["iGamma"]?.SetValue(this.Gamma);
        }

        /// <summary>
        /// The intensity of light out of the bound
        /// </summary>
        public float OutIntensity { get; set; } = 0.0f;

        /// <summary>
        /// The gamma correction factor
        /// </summary>
        public float Gamma { get; set; } = 1.0f;

        /// <summary>
        /// The intensity of light centre
        /// </summary>
        public float Intensity { get; set; } = 1.0f;

        /// <summary>
        /// The radius of bound. 
        /// </summary>
        public vec2 Radius { get; set; } = vec2.One * 0.5f;

        /// <summary>
        /// The color of the light.
        /// </summary>
        public col Color { get; set; } = col.White;
    }
}

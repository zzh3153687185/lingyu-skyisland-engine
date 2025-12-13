namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// The seismic shader which creates a seismic wave effect.
    /// </summary>
    public class SeismicShader : MGShader
    { 
        public SeismicShader() : base(Shaders.EffSeismic)
        {
        }

        public override void ApplyParameters()
        {
            base.ApplyParameters();
            InnerEffect.Parameters["iIntensity"]?.SetValue(this.Intensity);
            InnerEffect.Parameters["iRadius"]?.SetValue(this.Radius);
            InnerEffect.Parameters["iCentreUV"]?.SetValue(this.CentreUV);
        }

        /// <summary>
        /// The intensity of the seismic effect.
        /// </summary>
        public float Intensity { get; set; } = 1.0f;

        /// <summary>
        /// The radius of the seismic effect in uv coordinates.
        /// </summary>
        public float Radius { get; set; } = 0.4f;

        /// <summary>
        /// The centre of the seismic effect in uv coordinates.
        /// </summary>
        public vec2 CentreUV { get; set; }
    }
}

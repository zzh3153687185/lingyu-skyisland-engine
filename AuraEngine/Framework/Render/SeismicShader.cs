namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// The seismic shader which creates a seismic wave effect.
    /// </summary>
    public class SeismicShader : Shader
    { 
        public SeismicShader() : base(Shaders.EffSeismic)
        {
        }

        public override void ApplyParameters()
        {
            base.ApplyParameters();
            InnerEffect.Parameters["iIntensity"]?.SetValue(this.Intensity);
            InnerEffect.Parameters["iRadius"]?.SetValue(this.Radius);
            InnerEffect.Parameters["iCentre"]?.SetValue(this.Centre);
        }

        /// <summary>
        /// The intensity of the seismic effect.
        /// </summary>
        public float Intensity { get; set; }

        /// <summary>
        /// The radius of the seismic effect.
        /// </summary>
        public float Radius { get; set; }

        /// <summary>
        /// The centre of the seismic effect.
        /// </summary>
        public vec2 Centre { get; set; }
    }
}

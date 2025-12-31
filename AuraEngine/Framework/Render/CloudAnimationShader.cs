using AuraEngine.Utilities;

namespace AuraEngine.Framework.Render;

public class CloudAnimationShader : MGShader
{
    public CloudAnimationShader() : base(Shaders.AnimCloud)
    {
    }

    public override void ApplyParameters()
    {
        base.ApplyParameters();
        InnerEffect.Parameters["iCloudScale"]?.SetValue(this.CloudScale);
        InnerEffect.Parameters["iCloudCover"]?.SetValue(this.CloudCover);
        InnerEffect.Parameters["iCloudAlpha"]?.SetValue(this.CloudAlpha);
        InnerEffect.Parameters["iIntensity"]?.SetValue(this.Intensity);
        InnerEffect.Parameters["iCloudColor"]?.SetValue(this.CloudColor); 
        InnerEffect.Parameters["iWorldArea"]?.SetValue(new vec4(this.DrawArea.TopLeft, this.DrawArea.BottomRight));
    }

    // Uniform variables  

    //float iCloudScale;
    //float iCloudCover;
    //float iCloudAlpha;
    //float iIntensity;
    //float3 iCloudColor; 
    //float4 iWorldArea;

    public float CloudScale { get; set; } = 1.0f;
    public float CloudCover { get; set; } = 0.25f;
    public float CloudAlpha { get; set; } = 5.0f;
    public float Intensity { get; set; } = 1.0f;
    public vec3 CloudColor { get; set; } = new vec3(1.0f, 1.0f, 1.0f);
    public rect DrawArea { get; set; } 
}

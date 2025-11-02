#if OPENGL
#define SV_POSITION POSITION
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_4_0_level_9_1
#define PS_SHADERMODEL ps_4_0_level_9_1
#endif
 
float iTime;
float2 iResolution;
 
static const float3 DIVINE_COLOR = float3(0.3, 0.6, 0.9);

float hash(float p)
{
    return frac(
        sin(p * 128.1) * 33758.5453
    );
}
 
float noise(float p)
{
    float i = floor(p);
    float f = frac(p);
     
    float u = f * f * (3.0 - 2.0 * f);
    
    return lerp(
        hash(i),
        hash(i + 1.0),
        u
    );
}

float divine(float2 uv)
{
    uv.x += uv.y * (.2 + sin(iTime) * .03) + iTime * .1;
    float y = uv.y;
    uv *= 4.;
    float ret = 0.;
    float lac = 2.0;
    float amp = .5;
    float gain = .5;
    
    for (float p = 0.; p <= 2.; p++)
    {
        ret += max(0.06, noise(uv.x) * 1.6 - .06) * amp;
        uv.x *= lac;
        uv.x += 102.3 + p * 44. - iTime * .5;
        amp *= gain;
    }
    return pow(max(.3 / ret * ((y * 1.5 - .5) + .03 / ret), .0), 1.6) * 0.5;
}
struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
};

Texture2D SpriteTexture;

sampler2D SpriteTextureSampler = sampler_state
{
    Texture = <SpriteTexture>;
};

float4 DivinePS(VertexShaderOutput input) : COLOR
{ 
    float4 col = tex2D(SpriteTextureSampler, input.TextureCoordinates);
    float2 uv = (input.TextureCoordinates * iResolution - iResolution * 0.5) / iResolution.y * 2.0;
    uv.y = 1. - uv.y;
     
    return col + divine(uv) * float4(DIVINE_COLOR, 1.0);
}

technique DivineDrawing
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL DivinePS();
    }
};
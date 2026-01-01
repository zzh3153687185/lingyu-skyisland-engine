#if OPENGL
#define SV_POSITION POSITION
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_4_0_level_9_1
#define PS_SHADERMODEL ps_4_0_level_9_1
#endif

Texture2D ColorTexture;
Texture2D LightMapTexture;
 
sampler2D ColorTextureSampler = sampler_state
{
    Texture = <ColorTexture>;
    AddressU = CLAMP;
    AddressV = CLAMP;
    MinFilter = POINT;
    MagFilter = POINT;
    MipFilter = NONE;
};

sampler2D LightMapTextureSampler = sampler_state
{
    Texture = <LightMapTexture>;
    AddressU = CLAMP;
    AddressV = CLAMP;
    MinFilter = POINT;
    MagFilter = POINT;
    MipFilter = NONE;
}; 

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0; 
};

float3 colorRemap(float3 v)
{
    // y = 0.5 / (1. - x) 
    // x = 1. - .5 / y
    float3 mask = step(1.0.rrr, v);
     
    float3 branch1 = v * 0.5;
    float3 branch2 = 1.0 - 0.5 / v;
     
    return lerp(branch1, branch2, mask);
}

float3 colorMap(float3 v)
{
    float3 mask = step(0.5.rrr, v);
    
    float3 branch1 = v * 2.;
    float3 branch2 = 0.5 / (1. - v);

    return lerp(branch1, branch2, mask);
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float2 uv = input.TexCoord;
    float3 light = colorMap(tex2D(LightMapTextureSampler, uv).rgb);
    float4 origin = tex2D(ColorTextureSampler, uv);
    return float4(origin.rgb * light, origin.a);
}

technique SpriteDrawing
{
    pass P0
    { 
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};
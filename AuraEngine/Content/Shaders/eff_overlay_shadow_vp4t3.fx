#if OPENGL
#define SV_POSITION POSITION
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_4_0_level_9_1
#define PS_SHADERMODEL ps_4_0_level_9_1
#endif

matrix WorldViewProjection; 
float2 iAtlasTexel;
float2 iAtlasOffset;
float2 iTileUVSize;
float iIntensity;
float3 iShadowColor; 
float3 iLightDirection; 

Texture2D SpriteTexture;

sampler2D SpriteTextureSampler = sampler_state
{
    Texture = <SpriteTexture>;
};

struct VertexShaderInput
{
    float4 Position : POSITION0;
    float3 TexCoord : TEXCOORD0;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float3 TexCoord : TEXCOORD0;
};

float2 calcVertexLoc(float3 src)
{ 
    return src.xz - src.y / iLightDirection.y * iLightDirection.xz;
}

VertexShaderOutput MainVS(in VertexShaderInput input)
{
    VertexShaderOutput output = (VertexShaderOutput) 0;

    float2 xy = calcVertexLoc(float3(input.Position.x, input.TexCoord.z, input.Position.w));
    output.Position = mul(float4(xy, input.Position.z, 1.0), WorldViewProjection);
    output.TexCoord = input.TexCoord;

    return output;
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
    if (input.TexCoord.z < 0.0)
        discard; 
        
    float a = 0.0, tot = 0.0;
    float2 tileId = floor((input.TexCoord.xy - iAtlasOffset) / iTileUVSize);
    float4 ltrb = float4(tileId * iTileUVSize, (tileId + float2(1.0, 1.0)) * iTileUVSize);
    const float2 offsets[9] =
    {
        float2(-1, -1), float2(0, -1), float2(1, -1),
        float2(-1, 0), float2(0, 0), float2(1, 0),
        float2(-1, 1), float2(0, 1), float2(1, 1)
    };
    const float weights[9] = {
        0.0625, 0.125, 0.0625,
        0.125, 0.25, 0.125,
        0.0625, 0.125, 0.0625
    };
    [unroll]
    for (int i = 0; i < 9; i++) {
        float2 sampleUV = input.TexCoord.xy + iAtlasTexel * offsets[i];
        float inBoundsX = step(ltrb.x, sampleUV.x) * step(sampleUV.x, ltrb.z);
        float inBoundsY = step(ltrb.y, sampleUV.y) * step(sampleUV.y, ltrb.w);
        float weight = inBoundsX * inBoundsY * weights[i];
        tot += weight;
        a += weight * tex2D(SpriteTextureSampler, sampleUV).a;
    }
    float3 col = iShadowColor.xyz;
    return float4(col, (a / max(0.1, tot)) * iIntensity);

} 

technique BasicColorDrawing
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
}; 
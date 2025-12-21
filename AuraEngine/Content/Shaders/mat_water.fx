#if OPENGL
#define SV_POSITION POSITION
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_4_0_level_9_1
#define PS_SHADERMODEL ps_4_0_level_9_1
#endif

Texture2D WaterTexture;
Texture2D WaterInfoTexture;
 
sampler2D WaterTextureSampler = sampler_state
{
    Texture = <WaterTexture>;
    AddressU = WRAP;
    AddressV = WRAP;
    MinFilter = POINT;
    MagFilter = POINT;
    MipFilter = NONE;
};

sampler2D WaterInfoTextureSampler = sampler_state
{
    Texture = <WaterInfoTexture>;
    AddressU = CLAMP;
    AddressV = CLAMP;
    MinFilter = POINT;
    MagFilter = POINT;
    MipFilter = NONE;
};

struct VertexShaderInput
{
    float2 Position : POSITION0;
    float2 TexCoord : TEXCOORD0;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
    float2 WorldPosition : TEXCOORD1;
};

matrix WorldViewProjection;

VertexShaderOutput MainVS(in VertexShaderInput input)
{
    VertexShaderOutput output = (VertexShaderOutput) 0;

    output.Position = mul(float4(input.Position, 0.0, 1.0), WorldViewProjection);
    output.TexCoord = input.TexCoord;
    output.WorldPosition = input.Position;

    return output;
}
 
float2 iTileCount;
float2 iWaterInfoTexel;
float2 iAtlasTexel;
float2 iAtlasOffset;
float2 iTileUVSize;
float iExpectedHeight;
float iDistortIntensity;
float iIntensity;

float4 tex2DSafe(sampler2D s, float2 loc)
{
    if (loc.x < 0 || loc.x > 1 || loc.y < 0 || loc.y > 1)
        return float4(1.0, 1.0, 1.0, 1.0);
    return tex2D(s, loc); 
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float3 e = float3(-1., 0., 1.); 
    float2 infoLoc = (input.WorldPosition % iTileCount) / iTileCount;
    if (infoLoc.x < 0.0)
        infoLoc.x += 1.0;
    if (infoLoc.y < 0.0)
        infoLoc.y += 1.0;
    float2 dat = tex2D(WaterInfoTextureSampler, infoLoc).ra;
    if (dat.y > 0.5)
        return tex2D(WaterTextureSampler, input.TexCoord);
        
    float h = dat.x;
    float2 sampleLoc;
  //  sampleLoc = input.TexCoord +
  //      lerp(e.xx, e.zz, 
  //          smoothstep(e.xx, e.zz, tex2D(WaterInfoTextureSampler, infoLoc).gb)
  //      ) * iDistortIntensity;
    float2 hl = tex2DSafe(WaterInfoTextureSampler, infoLoc + e.xy * iWaterInfoTexel).ra,
           hr = tex2DSafe(WaterInfoTextureSampler, infoLoc + e.zy * iWaterInfoTexel).ra,
           ht = tex2DSafe(WaterInfoTextureSampler, infoLoc + e.yx * iWaterInfoTexel).ra,
           hb = tex2DSafe(WaterInfoTextureSampler, infoLoc + e.yz * iWaterInfoTexel).ra;
    if (hl.y > 0.5) hl.x = 2 * h - hr.x;
    if (hr.y > 0.5) hr.x = 2 * h - hl.x;
    if (ht.y > 0.5) ht.x = 2 * h - hb.x;
    if (hb.y > 0.5) hb.x = 2 * h - ht.x;
    float dx = (hr.x - hl.x) * 0.5 / iWaterInfoTexel.x;
    float dz = (hb.x - ht.x) * 0.5 / iWaterInfoTexel.y;
    float3 n = normalize(float3(-dx, 1.0, -dz));
    float specular = pow(max(0.0, dot(n, normalize(float3(0.1, 0.9, 0.1)))), 4096.0) * iIntensity;
    
    float2 atlasId = floor((input.TexCoord - iAtlasOffset) / iTileUVSize);
    sampleLoc = input.TexCoord - float2(dx, dz) * iDistortIntensity * iIntensity * iAtlasTexel;
    float2 atlasId2 = floor((sampleLoc - iAtlasOffset) / iTileUVSize);
    sampleLoc += (atlasId - atlasId2) * iTileUVSize;

    return tex2D(WaterTextureSampler, sampleLoc) * 1.00001 +
        specular * float4(1.0, 1.0, 1.0, 1.0) * iIntensity +
        (h - iExpectedHeight) * iIntensity * float4(1.0, 1.0, 1.0, 1.0) * 1.0 +
        float4(tex2D(WaterInfoTextureSampler, infoLoc).rgb * 0.5 + 0.5, 1.0) * 0.0;

}

technique SpriteDrawing
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};
#if OPENGL
#define SV_POSITION POSITION
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_4_0_level_9_1
#define PS_SHADERMODEL ps_4_0_level_9_1
#endif 

Texture2D SpriteTexture;
sampler2D SpriteTextureSampler = sampler_state
{
    Texture = <SpriteTexture>;
};

// Fixed uniform variables
float iTime;
float2 iResolution;

// Custom uniform variables
float2 iCoordTL;
float2 iCoordBR;
float2 iPieces;

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
}; 

float hash(float2 p)
{
    return frac(
        sin(dot(p, float2(127.1, 311.7))) * 43758.5453
    );
}

float3 offset(float2 blkId)
{
    float2 dir = blkId + float2(0.01, -0.01);
    float rad = atan2(dir.y, dir.x);
    rad += (hash(blkId) * 2.0 - 1.0) * 0.45;
    float st = hash(blkId + float2(0.443, 0.332)) * 0.5;
    float v = sqrt(length(dir)) * (0.4 + 0.6 * hash(blkId + float2(0.102, 0.203)));
    float dep = hash(blkId + float2(0.332, 0.443));
    return float3(float2(cos(rad), sin(rad)) * v * max(0.0, iTime - st), dep);
}

float3 fade(float2 blkId)
{
    float st = hash(blkId + float2(0.123, 0.456)) * 0.5;
    float3 i = float3(
        hash(blkId + float2(0.998, 0.244)) * 0.5 + 0.5,
        hash(blkId + float2(0.353, 0.131)) * 0.5 + 0.5,
        hash(blkId + float2(0.137, 0.666)) * 0.5 + 0.5
    ) * float3(0.5, 0.3, 0.2);
    return max(iTime - st, 0.0) * i;
}

float4 safeSample(sampler2D src, float2 uv)
{
    if (uv.x < iCoordTL.x || uv.y < iCoordTL.y)
        return 0.0.xxxx;
    if (uv.x >= iCoordBR.x || uv.y >= iCoordBR.y)
        return 0.0.xxxx;
    return tex2D(src, uv);
}

float4 MainPS(VertexShaderOutput input) : COLOR
{ 
    float2 fragCoord = (input.TextureCoordinates - iCoordTL) / (iCoordBR - iCoordTL);
    float2 xy = fragCoord * iPieces;  
    float2 blkTexel = (iCoordBR - iCoordTL) / iPieces;
    
    float2 id = floor(xy);
    float z = 0.0;
    float4 col = float4(0.0, 0.0, 0.0, 0.0);
    float2 idOffset = -0.5 * iPieces;
     
    [unroll]
    for (float dx = -2.0; dx <= 2.0; dx += 1.0)
    {
        [unroll]
        for (float dy = -2.0; dy <= 2.0; dy += 1.0)
        {
            float2 tar = id + float2(dx, dy);
            float3 tl = float3(tar, 0.0) + offset(tar + idOffset);
            float2 loc = xy - tl.xy;
            float select = 1.0;
            if (loc.x < 0.0 || loc.x >= 1.0 || loc.y < 0.0 || loc.y >= 1.0)
            {
                select = 0.0;
            }
            float curZ = tl.z;
            if (curZ < z)
            {
                select = 0.0;
            }
            float4 g = safeSample(SpriteTextureSampler, lerp(iCoordTL, iCoordBR, (tar + loc) * blkTexel));
            if (g.w < 0.01)
            {
                select = 0.0;
            }
            g = g - float4(fade(tar) * 4.0, 0.0);
            col = lerp(col, g, select);
            z = lerp(z, curZ, select);
        }
    }

    return col;
}

technique SpriteDrawing
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};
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
    float v = 0.25 * pow(length(dir), 0.667) * (0.4 + 0.6 * hash(blkId + float2(0.102, 0.203)));
    float dep = hash(blkId + float2(0.332, 0.443));
    return float3(float2(cos(rad), sin(rad)) * v * max(0.0, iTime - st), dep);
}

float4 fade(float2 blkId)
{
    float st = hash(blkId + float2(0.123, 0.456)) * 0.5;
    float4 i = float4(
        hash(blkId + float2(0.998, 0.244)) * 0.5 + 0.5,
        0.0,
        0.0,
        1.0
    ) * float4(0.2, 0.0, 0.0, 0.3);
    return max(iTime - st, 0.0) * i;
}

float4 MainPS(VertexShaderOutput input) : COLOR
{ 
    float2 fragCoord = (input.TextureCoordinates - iCoordTL) / (iCoordBR - iCoordTL);
    float2 xy = fragCoord * iPieces;  
    float2 blkTexel = (iCoordBR - iCoordTL) / iPieces;
    
    float2 id = floor(xy);
    float z = iTime * 1.6 - hash(xy + float2(0.233, 0.666));
    float4 col = float4(0.0, 0.0, 0.0, 0.0);
    float2 idOffset = -0.5 * iPieces;
    float2 tar, loc;
    float3 tl;
    float select, curZ;
    
    float2 addGB =
    float2(
        hash(xy + float2(0.353, 0.131)) * 0.5 + 0.5,
        hash(xy + float2(0.137, 0.666)) * 0.5 + 0.5
    ) * float2(0.15, 0.6) * max(iTime - hash(xy - float2(1.111, 2.222)), 0.0);
    
    [unroll]
    for (float dx = -2.0; dx <= 2.0; dx += 1.0)
    {
        [unroll]
        for (float dy = -2.0; dy <= 2.0; dy += 1.0)
        {
            tar = id + float2(dx, dy);
            tl = float3(tar, 0.0) + offset(tar + idOffset);
            loc = xy - tl.xy;
            select = step(0.0, loc.x) * step(loc.x, 1.0)
                   * step(0.0, loc.y) * step(loc.y, 1.0);
            curZ = tl.z;
            if (curZ < z)
            {
                select = 0.0;
            }
            float2 uv = iCoordTL + (tar + loc) * blkTexel;
            float4 g = tex2D(SpriteTextureSampler, uv);
            g = g - float4(fade(tar) * 4.0);
            select *= step(iCoordTL.x, uv.x) * step(iCoordTL.y, uv.y) * step(uv.x, iCoordBR.x) * step(uv.y, iCoordBR.y);
            col = lerp(col, g, select);
            z = lerp(z, curZ, select);
        }
    }

    return float4(col.xyz * smoothstep(0., 1., col.w), col.w) + float4(0., addGB * smoothstep(0., 1., col.w), 0.);
}

technique SpriteDrawing
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};
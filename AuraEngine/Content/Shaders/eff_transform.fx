#if OPENGL
#define SV_POSITION POSITION
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_4_0_level_9_1
#define PS_SHADERMODEL ps_4_0_level_9_1
#endif

// Uniform variables
float iScale;
float iRotate;
float2 iOffset;
float iAlpha;
float iBrimFade;
float2 iCentreUV; 
float2 iResolution;

Texture2D SpriteTexture;

sampler2D SpriteTextureSampler = sampler_state
{
    Texture = <SpriteTexture>;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
};

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float2 texCoord = input.TextureCoordinates;
    float2 cxy = iCentreUV * iResolution;
    float2 xy = texCoord * iResolution;
    float len = length(xy - cxy);
    float dir = atan2(xy.y - cxy.y, xy.x - cxy.x);  
    dir += iRotate;
    len *= iScale;
    float2 pos = cxy + iOffset * iResolution + float2(cos(dir) * len, sin(dir) * len);
    float4 col = tex2D(SpriteTextureSampler, pos / iResolution);
    float dist = length((texCoord - float2(0.5, 0.5)) * float2(1, 0.667));
    dist = max(dist - 0.633 + iBrimFade, 0.0);

    col.rgb *= iAlpha; 
    col.rgb -= float3(dist, dist, dist);
    
    return col;
}

technique SpriteDrawing
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};
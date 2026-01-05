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
float3 iMagicColor1;
float3 iMagicColor2;
float iWidth;
float2 iSeed;
float iIntensity;

float hash(float2 p)
{
    return frac(sin(dot(p, float2(12.71, 31.79))) * 43758.5453);
}

float noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    
    float2 u = f * f * (3.0 - 2.0 * f);
    
    return lerp(lerp(hash(i + float2(0.0, 0.0)),
                     hash(i + float2(1.0, 0.0)), u.x),
                lerp(hash(i + float2(0.0, 1.0)),
                     hash(i + float2(1.0, 1.0)), u.x), u.y);
}

float fbm(float2 pos)
{
    float ret = 0.0;
    float a = 0.5;
    float2x2 m = float2x2(1.6, 1.2, -1.2, 1.6);
    
    for (int i = 0; i < 4; i++)
    {
        ret += noise(pos) * a;
        pos = mul(m, pos) + float2(2.34, -4.56);
        a *= 0.5;
    }
    
    return ret;
}

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
};

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float2 uv = input.TextureCoordinates;
    float2 fragCoord = uv * iResolution;
    float2 test = fragCoord % 2.0;
    int st =
        (step(0.95, test.x) * 2. - 1.) *
        (step(0.95, test.y) * 2. - 1.);
    if (st < 0)
        discard;
    
    float t = iTime;
    t = frac(t / 1.3) * 1.3;
    t = smoothstep(0.0, 1.3, t) * 1.3;
    
    float2 xy = fragCoord / iResolution.y;
    float2 xyorigin = xy;
    xy += float2(fbm(xy + iSeed) * 0.7,
                (fbm(xy - iSeed + float2(3.45, -8.76)) - 0.5) * sin(uv.x * 3.14159));
    
    float3 col = lerp(iMagicColor1, iMagicColor2,
                     smoothstep(0.3, 0.7, fbm(xy * 4.0 + iSeed + float2(0.4, 0.7))));
    
    float r = iResolution.x / iResolution.y;
    float l = 0.0;
    float curx = lerp(l - iWidth * 0.5, r + iWidth, t);
    float delx = abs(xy.x - curx);
    
    float h = smoothstep(0.0, 0.15, xyorigin.x) *
              smoothstep(sin(uv.x * 3.14159) * 0.04 + 0.07, 0.0, abs(lerp(xyorigin.y, xy.y, 0.5) - 0.5));
    float v = smoothstep(iWidth, 0.0, delx);
    float g = v * v * iIntensity;
    
    float tot = 0.0;
    
    for (float dx = -1.0; dx <= 1.0; dx += 1.0)
    {
        for (float dy = -1.0; dy <= 1.0; dy += 1.0)
        {
            float2 blk = floor(xy * 50.0) + float2(dx, dy);
            float2 offset = frac(xy * 50.0) - float2(dx, dy);
            float2 c = float2(hash(blk + iSeed + float2(-1.2, 3.4)),
                             hash(blk + iSeed + float2(-3.7, 1.9)));
            tot += step(0.8, hash(blk)) * (0.05 / dot(c - offset, c - offset));
        }
    }
    
    g *= pow(max(0.0, tot), 0.75);
    g = min(h * iIntensity, g * h);
    
    return float4(col * g, g);
}

technique SpriteDrawing
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};
#if OPENGL
#define SV_POSITION POSITION
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_4_0_level_9_1
#define PS_SHADERMODEL ps_4_0_level_9_1
#endif 

// Fixed uniform variables
float iTime;
float2 iResolution;

// Custom uniform variables  
float iCloudScale;
float iCloudCover;
float iCloudAlpha;
float iIntensity;
float3 iCloudColor;
float4 iWorldArea;

static const float2x2 M = float2x2(1.6, 1.2, -1.2, 1.6);
static const float2 DIR = float2(0.75, 0.5);

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
};

float2 hash(float2 p)
{
    p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
    return -1.0 + 2.0 * frac(sin(p) * 43758.5453123);
}

float noise(float2 p)
{
    const float K1 = 0.366025404;
    const float K2 = 0.211324865;
    
    float2 i = floor(p + (p.x + p.y) * K1);
    float2 a = p - i + (i.x + i.y) * K2;
    float2 o = (a.x > a.y) ? float2(1.0, 0.0) : float2(0.0, 1.0);
    float2 b = a - o + K2;
    float2 c = a - 1.0 + 2.0 * K2;
    
    float3 h = max(0.5 - float3(dot(a, a), dot(b, b), dot(c, c)), 0.0);
    float3 n = h * h * h * h * 
         float3(dot(a, hash(i + 0.0)),
                dot(b, hash(i + o)),
                dot(c, hash(i + 1.0)));
    
    float ret = dot(n, float3(70.0, 70.0, 70.0));
    return ret * sqrt(abs(ret));
} 

float fbm(float2 n)
{
    float total = 0.0;
    float amplitude = 0.1;
    
    for (int i = 0; i < 6; i++)
    {
        total += noise(n) * amplitude;
        n = mul(M, n);
        amplitude *= 0.4;
    }
    return total;
}

float3 colorRemap(float3 v)
{
    // y = 0.5 / (1. - x) 
    // x = 1. - .5 / y
    float3 mask = step(1.0.rrr, v);
     
    float3 branch1 = v * 0.5; 
    float3 branch2 = 1.0 - 0.5 / v; 
     
    return lerp(branch1, branch2, mask);
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float2 p = lerp(iWorldArea.xy, iWorldArea.zw, input.TextureCoordinates);
    float2 uv = p * float2(iResolution.x / iResolution.y, 1.0);
    
    float2 time = iTime * DIR;
    float q = fbm(uv * iCloudScale * 0.5);
    
    // ridged noise shape
    float r = 0.0;
    uv *= iCloudScale;
    uv -= q - time;
    float weight = 0.8;
    
    for (int i = 0; i < 8; i++)
    {
        r += abs(weight * noise(uv));
        uv = mul(M, uv) + time;
        weight *= 0.7;
    }
    
    // noise shape
    float f = 0.0;
    uv = p * float2(iResolution.x / iResolution.y, 1.0);
    uv *= iCloudScale;
    uv -= q - time;
    weight = 0.7;
    
    for (int j = 0; j < 7; j++)
    {
        f += weight * noise(uv);
        uv = mul(M, uv) + time;
        weight *= 0.6;
    }
    
    f *= r;
    
    // noise colour
    float c = 0.0;
    time = iTime * 2.0 * DIR;
    uv = p * float2(iResolution.x / iResolution.y, 1.0);
    uv *= iCloudScale * 2.0;
    uv -= q - time;
    weight = 0.4;
    
    for (int k = 0; k < 4; k++)
    {
        c += weight * noise(uv);
        uv = mul(M, uv) + time;
        weight *= 0.6;
    }
    
    // noise ridge colour
    float c1 = 0.0;
    time = iTime * 3.0 * DIR;
    uv = p * float2(iResolution.x / iResolution.y, 1.0);
    uv *= iCloudScale * 3.0;
    uv -= q - time;
    weight = 0.4;
    
    for (int l = 0; l < 7; l++)
    {
        c1 += abs(weight * noise(uv));
        uv = mul(M, uv) + time;
        weight *= 0.6;
    }
    
    c += c1;
    
    float cloud_density = iCloudCover + iCloudAlpha * f * r;
    cloud_density += c;
    
    float final_density = smoothstep(0.2, 1.2, cloud_density) * iIntensity;
    return float4(final_density * iCloudColor, final_density);
}

technique SpriteDrawing
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};
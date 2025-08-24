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

uniform float iTime;
uniform float2 iResolution;

float hash(float2 p)
{
    float3 p3 = frac(sin(float3(p.xyx) * 9.9) * 202.51741);
    p3 += dot(p3, p3.yzx + 42.42);
    return frac((p3.x + p3.y) * p3.z);
}
float2 hash2(float2 p)
{
    return frac(
        sin(float2(dot(p, float2(12.71, 31.17)), dot(p, float2(26.95, 18.33))))
        * 4375.5453
    );
}
float noise(float2 p)
{
    return (sin(dot(p, float2(1.34, 1.64)) * 1.818) + sin(dot(p, float2(-0.45, 1.1258)) + 43.535)) * .25 + .5;
}

float f2(float x)
{
    return pow(x * 3.5, 0.87);
}
 
float fbm(float2 uv)
{
    float f = 0.01;
    uv *= 1.0;
    float2x2 m = float2x2(1.6, 1.2, -1.2, 1.6);
    
    f += f2(0.300 * smoothstep(0.73, 1., noise(uv)));
    uv = mul(m, uv);
    f += f2(0.2500 * smoothstep(0.63, 1., noise(uv)));
    uv = mul(m, uv);
    f += f2(0.2250 * smoothstep(0.53, 1., noise(uv)));
    uv = mul(m, uv);
    f += f2(0.2000 * smoothstep(0.43, 1., noise(uv)));
    uv = mul(m, uv);
     
    return f;
}

 
float voronoi(float2 p)
{
    float2 i = floor(p);
    float dist = 1.0;
    
    for (float dx = -1.0; dx <= 1.0; dx += 1.0)
    {
        for (float dy = -1.0; dy <= 1.0; dy += 1.0)
        {
            float2 id = i + float2(dx, dy);
            float2 h = hash2(id);
            float2 pos = id + 0.5 + sin(h * 6.2831 + iTime * 0.3) * 0.5;
            dist = min(dist, length(pos - p));
        }
    }
    return dist;
}
 
float f(float x)
{
    return x * 0.15 + 0.3;
}
 
float sharp(float v)
{
    return pow(abs(v), 0.75) * sign(v);
}

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
};
float starGen(float2 uv0)
{
    float ret = smoothstep(0.9985, 1.0, sin(hash(uv0) * 6.28 + iTime * 0.1));
    return ret * clamp(-uv0.y * 3. + 1.4, 0.0, sin(hash(uv0 + 11.514) * 6.28 + iTime * 0.1) * .2 + .5);
}

float rayGen(float2 uv)
{ 
    float i = fbm(float2(uv.x, iTime * 0.1));
    float h = clamp(lerp(0.4, 0.6, i), 0.4, 0.6);
    return max(1.0 - uv.y / h, 0.0) * lerp(0.12, 1.0, i);
}
 
float4 MainPS(VertexShaderOutput input) : COLOR
{ 
    float2 xy = input.TextureCoordinates * iResolution.xy; 
    float2 uv = (xy - iResolution.xy * 0.5) / iResolution.y + 0.5;
     
    float3 col1 = f(voronoi(uv * 4.0)) * float3(1.0, 0.8, 0.2) + 
        float3(1.0, 0.8, 0.2) * rayGen(uv + float2(0.5, 0.0)) * max(cos(iTime + 1.57 * 2.55) * 1.2 - .2, 0.0);
    float3 col2 = f(voronoi(uv * 4.0 + 59.5)) * float3(0.12, 0.45, 0.9) +
        float3(.77, .84, .9) * starGen(floor(uv * 80.0) / 80.0) * max(cos(iTime + 1.57 * 0.55) * 1.3 - .3, 0.0);
     
    float blendFactor = sharp(cos(iTime + 1.57 * 0.55)) * 0.5 + 0.5;
     
    float3 finalColor = lerp(col1, col2, blendFactor);
    return float4(finalColor, 1.0);
}

technique SpriteDrawing
{
	pass P0
	{
		PixelShader = compile PS_SHADERMODEL MainPS();
	}
};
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

struct VertexShaderOutput
{
	float4 Position : SV_POSITION;
	float4 Color : COLOR0;
	float2 TextureCoordinates : TEXCOORD0;
};

float2 uvTransform(float2 xy)
{
    return (xy - iResolution.xy * 0.5) / iResolution.y;
}

float noiseA(float x)
{
    return 1.0 - 1.0 / (1.0 +
        0.5 * max(0.0, sin(x * 11.5893 + iTime * 0.8583 + 8.5) - 0.3) +
        0.7 * max(0.0, sin(x * 8.5893 + iTime * 1.1583 + 31.53) - 0.3) +
        0.9 * max(0.0, sin(x * 4.5893 + iTime * 1.3583 + 11.53) - 0.3)
    );
}
 
float hash(float2 p)
{ 
    float3 p3 = frac(sin(float3(p.xyx) * 9.9) * 2025.1741);
    p3 += dot(p3, p3.yzx + 42.42); 
    return frac((p3.x + p3.y) * p3.z);
}

float dir(float2 v)
{
    return atan2(v.y, v.x);
}
float starGen(float2 uv0)
{
    float ret = smoothstep(0.9875, 1.0, sin(hash(uv0) * 6.28 + iTime * 0.1));
    return ret * clamp(-uv0.y * 3. + 1.4, 0.0, 1.0);
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float star = starGen(floor(input.TextureCoordinates * 32.0) / 32.0);
    float2 xy = input.TextureCoordinates * iResolution.xy;
    xy.y = iResolution.y - xy.y;
    float2 uv = uvTransform(xy) * 0.85;
    
    float2 p1 = uvTransform(float2(0.0, iResolution.y));
    float2 p2 = uvTransform(float2(iResolution.x, iResolution.y));
    
    float theta1 = dir(uv - p1);
    float theta2 = dir(uv - p2);
    
    float i0 = noiseA(theta1);
    float i1 = noiseA(theta2 + 45.32);
    
    float3 col0 = float3(1.0, 0.5, 0.2);
    float3 col1 = float3(0.2, 0.5, 1.0);
    float3 colStar = float3(1.0, 1.0, 1.0);
    
    float timeFactor0 = max(sin(iTime - 1.571 * 0.5) * 0.8 - 0.2, 0.0);
    float timeFactor1 = max(-sin(iTime - 1.571 * 0.5) * 0.8 - 0.2, 0.0);
    
    float3 col = col0 * i0 * timeFactor0 + (col1 * i1 + colStar * star * sqrt(timeFactor1)) * timeFactor1;
     
    return tex2D(SpriteTextureSampler, input.TextureCoordinates) + float4(col, 1.0);
}

technique SpriteDrawing
{
	pass P0
	{
		PixelShader = compile PS_SHADERMODEL MainPS();
	}
};
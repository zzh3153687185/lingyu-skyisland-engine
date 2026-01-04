#if OPENGL
	#define SV_POSITION POSITION
	#define VS_SHADERMODEL vs_3_0
	#define PS_SHADERMODEL ps_3_0
#else
	#define VS_SHADERMODEL vs_4_0_level_9_1
	#define PS_SHADERMODEL ps_4_0_level_9_1
#endif

uniform float iTime;
uniform float2 iResolution;

struct VertexShaderOutput
{
	float4 Position : SV_POSITION;
	float4 Color : COLOR0;
	float2 TextureCoordinates : TEXCOORD0;
};
 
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
    float2 uv = input.TextureCoordinates; 
	
    return float4(uv, iTime, 1.0);
}

technique SpriteDrawing
{
	pass P0
	{
		PixelShader = compile PS_SHADERMODEL MainPS();
	}
};
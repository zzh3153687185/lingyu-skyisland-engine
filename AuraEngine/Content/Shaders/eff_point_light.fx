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

// Custom uniform variables
uniform float iOutIntensity;
uniform float iIntensity;
uniform float2 iRadius;
uniform float iGamma;
uniform float4 iColor;

struct VertexShaderOutput
{
	float4 Position : SV_POSITION;
	float4 Color : COLOR0;
	float2 TextureCoordinates : TEXCOORD0;
};

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float2 uv = input.TextureCoordinates;
    float light = lerp(iIntensity, iOutIntensity, clamp(
		pow(length((uv - float2(0.5, 0.5)) / iRadius), iGamma), 
		0., 1.
	));
	return tex2D(SpriteTextureSampler, uv) * input.Color * light * iColor;
}

technique SpriteDrawing
{
	pass P0
	{
		PixelShader = compile PS_SHADERMODEL MainPS();
	}
};
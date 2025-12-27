#if OPENGL
	#define SV_POSITION POSITION
	#define VS_SHADERMODEL vs_3_0
	#define PS_SHADERMODEL ps_3_0
#else
	#define VS_SHADERMODEL vs_4_0_level_9_1
	#define PS_SHADERMODEL ps_4_0_level_9_1
#endif

float iShape;
float iRadius;
float iWidth;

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

float circleSDF(float2 p)
{
    p -= 0.5;
    return length(p) - iRadius;
}
 
float squareSDF(float2 p)
{
    p -= 0.5;
    float2 d = abs(p) - iRadius;
    return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float p = lerp(squareSDF(input.TextureCoordinates), circleSDF(input.TextureCoordinates), iShape);
    if (p >= -iWidth)
    {
        if (p >= 0)
            discard;
        return input.Color;
    }
    float4 tex = tex2D(SpriteTextureSampler, input.TextureCoordinates);
    return tex * input.Color;
}

technique SpriteDrawing
{
	pass P0
	{
		PixelShader = compile PS_SHADERMODEL MainPS();
	}
};
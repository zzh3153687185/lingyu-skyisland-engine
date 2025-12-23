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
float iIntensity;
float iRadius;
float2 iCentreUV;

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
};

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float2 fragTexCoord = input.TextureCoordinates;
	
    float2 center_vector = iResolution * (fragTexCoord - iCentreUV);
    float vector_length = length(center_vector);
    float sus_radius = (vector_length - (iTime * iRadius * length(iResolution))) / 84.9294;
    float rate = iIntensity * max(0.0, 28.6983 * log(sus_radius * (5.4373 - iTime * 5.4372)) / (sus_radius / (smoothstep(0.0001, 1.0, iTime) * 1.5966)));
    float2 place = fragTexCoord * iResolution + normalize(center_vector) * rate * smoothstep(1.0, 0.0, iTime);

    float4 fragColor = tex2D(SpriteTextureSampler, place / iResolution); 
	
    return fragColor;
}

technique SpriteDrawing
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};
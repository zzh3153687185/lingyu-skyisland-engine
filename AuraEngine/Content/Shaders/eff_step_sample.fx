#if OPENGL
#define SV_POSITION POSITION
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_4_0_level_9_1
#define PS_SHADERMODEL ps_4_0_level_9_1
#endif

// Uniforms
float2 iResolution;
float iTime;
float2 iLightPosUV;
float iFromIn;
float iIntensity;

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

float4 col_local(float2 pos_xy)
{
    return tex2D(SpriteTextureSampler, pos_xy / iResolution);
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float2 xy = input.TextureCoordinates * iResolution;
    float2 lightPos = iLightPosUV * iResolution;
    float2 step_vec = normalize(lightPos - xy) * min(iIntensity * length(iResolution) * 1e-3, 12 * length((lightPos - xy) / iResolution));
    float2 cur = xy;
    float3 resColor = float3(0.0, 0.0, 0.0);
    const int amount = 17;
    cur -= step_vec * iFromIn * amount;
    
    for (int i = 0; i < amount; i++)
    {
        resColor += col_local(cur).xyz;
        cur += step_vec;
    }
    resColor /= amount;
    
    /*
    // 注释掉的GLSL代码对应的HLSL版本
    float4 original = col_local(xy);
    float3 over = float3(pow(original.x, 0.5), pow(original.y, 0.5), pow(original.z, 0.5));
    resColor = lerp(original.xyz, over, resColor * 2.0);
    */
    
    return float4(resColor, 1.0);
}

technique SpriteDrawing
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};
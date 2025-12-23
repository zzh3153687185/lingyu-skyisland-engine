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

// Uniform variables
float iTime;
float2 iResolution;
float4 iHighlightColor; // Custom highlight color (RGBA)

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
};

// Helper function to sample texture with correct coordinates
float4 SampleTexture(float2 uv)
{
    return tex2D(SpriteTextureSampler, uv);
}

// Check if a pixel at given UV coordinate has alpha > 0.5
bool HasSolidAlpha(float2 uv)
{
    float4 color = SampleTexture(uv);
    return color.a > 0.5;
}

// Main pixel shader for edge highlighting
float4 MainPS(VertexShaderOutput input) : COLOR
{
    float2 fragCoord = input.TextureCoordinates;
    
    // Get current pixel color and alpha
    float4 currentColor = SampleTexture(fragCoord);
    float currentAlpha = currentColor.a;
    
    // If current pixel is already solid (alpha > 0.5), just return it
    if (currentAlpha > 0.5)
    {
        return currentColor;
    }
    
    // Calculate one pixel size in UV space
    float2 pixelSize = 1.0 / iResolution;
    
    // Check 5x5 grid around current pixel (radius 2 pixels)
    bool hasNearbySolidPixel = false;
    
    // Check all pixels in 5x5 grid centered on current pixel
    [unroll]
    for (int dx = -2; dx <= 2; dx++)
    {
        [unroll]
        for (int dy = -2; dy <= 2; dy++)
        {
            // Skip the center pixel itself
            if (dx == 0 && dy == 0)
                continue;
                
            // Calculate neighbor UV coordinate
            float2 neighborUV = fragCoord + float2(dx, dy) * pixelSize;
            
            // Ensure we don't sample outside texture bounds
            if (neighborUV.x >= 0.0 && neighborUV.x <= 1.0 &&
                neighborUV.y >= 0.0 && neighborUV.y <= 1.0 && 
                HasSolidAlpha(neighborUV))
            { 
                hasNearbySolidPixel = true;
            }
        }
    }
    
    // If we found a nearby solid pixel
    if (hasNearbySolidPixel)
    { 
        return iHighlightColor; 
    }
    
    // Otherwise return original color
    return currentColor;
}

technique SpriteDrawing
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};
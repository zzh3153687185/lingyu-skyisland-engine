using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenTK.Mathematics;
using System;

namespace AuraEngine.Framework.Render;

public class DefaultTransformShader : Shader
{
    private DefaultTransformShader(Effect effect) : base(effect)
    {
    } 

    public static DefaultTransformShader NewVPCT()
    {
        return new(Shaders.EffEmptyVPCT);
    } 

    public static DefaultTransformShader NewVPT()
    {
        return new(Shaders.EffEmptyVPT);
    }

    public override void ApplyParameters()
    {
        base.ApplyParameters();
        this.InnerEffect.Parameters["WorldViewProjection"].SetValue(World * View * Projection);
        if(Texture != null)
            this.InnerEffect.Parameters["SpriteTexture"].SetValue(Texture);
    }

    // Uniform variables 
    // matrix WorldViewProjection

    public Matrix World { get; set; } = Matrix.Identity;
    public Matrix View { get; set;  } = Matrix.Identity;
    public Matrix Projection { get; set;  } = Matrix.Identity;

    public Texture? Texture { get; set; }
}

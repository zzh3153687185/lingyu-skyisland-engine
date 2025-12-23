using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenTK.Mathematics;
using System;

namespace AuraEngine.Framework.Render;

public class DefaultTransformShader : MGShader
{
    private DefaultTransformShader(Effect effect) : base(effect)
    {
    } 

    public static DefaultTransformShader NewVP2CT()
    {
        return new(Shaders.EffEmptyVP2CT);
    } 

    public static DefaultTransformShader NewVP2T()
    {
        return new(Shaders.EffEmptyV2PT);
    }

    public static DefaultTransformShader NewVP4CT()
    {
        return new(Shaders.EffEmptyVP4CT);
    }

    public static DefaultTransformShader NewVP4T()
    {
        return new(Shaders.EffEmptyVP4T);
    }

    public static DefaultTransformShader NewVP3CT()
    {
        return new(Shaders.EffEmptyVP3CT);
    }

    public static DefaultTransformShader NewVP3T()
    {
        return new(Shaders.EffEmptyVP3T);
    }

    public override void ApplyParameters()
    {
        base.ApplyParameters();
        this.InnerEffect.Parameters["WorldViewProjection"].SetValue(World * View * Projection);　　
    }

    // Uniform variables 
    // matrix WorldViewProjection

    public Matrix World { get; set; } = Matrix.Identity;
    public Matrix View { get; set;  } = Matrix.Identity;
    public Matrix Projection { get; set;  } = Matrix.Identity;　
}

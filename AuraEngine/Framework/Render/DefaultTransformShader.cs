using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Render;

public class MatrixTransformShader : IShader
{
    private readonly Effect _effect;
    private MatrixTransformShader(Effect effect)
    {
        this._effect = effect;
    }

    public static MatrixTransformShader NewVP2CT()
    {
        return new(Shaders.EffEmptyVP2CT);
    }

    public static MatrixTransformShader NewVP2T()
    {
        return new(Shaders.EffEmptyVP2T);
    }

    public static MatrixTransformShader NewVP4CT()
    {
        return new(Shaders.EffEmptyVP4CT);
    }

    public static MatrixTransformShader NewVP4T()
    {
        return new(Shaders.EffEmptyVP4T);
    }

    public static MatrixTransformShader NewVP3CT()
    {
        return new(Shaders.EffEmptyVP3CT);
    }

    public static MatrixTransformShader NewVP3T()
    {
        return new(Shaders.EffEmptyVP3T);
    }

    public void ApplyParameters()
    {
        this._effect.Parameters["WorldViewProjection"].SetValue(this.World * this.View * this.Projection);
        if (this.Discard)
            this._effect.Parameters["iDiscardThreshold"].SetValue(this.DiscardThreshold);
    }

    public void ApplyEffect()
    {
        if (this.Discard)
            this._effect.Techniques["DiscardColorDrawing"].Passes[0].Apply();
        else
            this._effect.Techniques["BasicColorDrawing"].Passes[0].Apply();
    }

    public void ApplyTextures(int offset)
    {
        // do nothing. Transform shader only accept 1 texture.
    }

    // Uniform variables 
    // matrix WorldViewProjection

    public Matrix World { get; set; } = Matrix.Identity;
    public Matrix View { get; set; } = Matrix.Identity;
    public Matrix Projection { get; set; } = Matrix.Identity;

    public bool Discard { get; set; } = false;
    public float DiscardThreshold { get; set; } = 0.01f;

    public bool Disposed => this._effect.IsDisposed;

    public EffectParameter? this[string name] => this._effect.Parameters[name];
}

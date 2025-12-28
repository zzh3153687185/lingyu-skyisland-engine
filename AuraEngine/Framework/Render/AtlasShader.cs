using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Render;

public class AtlasShader : IShader
{
    private readonly Effect _effect;
    public AtlasShader()
    {
        this._effect = Shaders.EffAtlas;
    } 

    public void ApplyParameters()
    {
        this._effect.Parameters["WorldViewProjection"].SetValue(this.World * this.View * this.Projection); 
    }

    public void ApplyEffect()
    {
        this._effect.CurrentTechnique.Passes[0].Apply();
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

    public bool Disposed => this._effect.IsDisposed;

    public EffectParameter? this[string name] => this._effect.Parameters[name];
}

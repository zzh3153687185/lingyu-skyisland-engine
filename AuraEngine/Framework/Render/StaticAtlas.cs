using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace AuraEngine.Framework.Render;

public class StaticAtlas : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly HashSet<Texture2D> _textures;
    private readonly Dictionary<Texture2D, rect> _texturePositions;
    private RenderTarget2D? _atlasTexture;
    private bool _isBuilt;
    private static AtlasShader _shader = null!;

    public Texture2D AtlasTexture => this._atlasTexture ?? throw new NotInitializeException("You must build this atlas after using the texture");

    public int Width => this._atlasTexture?.Width ?? 0;

    public int Height => this._atlasTexture?.Height ?? 0;

    public StaticAtlas()
    {
        this._device = GameStates.Global.Device ?? throw new NotInitializeException("You cannot create atlas before engine initialization");
        this._textures = [];
        this._texturePositions = [];
        _shader ??= new AtlasShader();
        this._isBuilt = false;
    }

    public bool Add(Texture2D texture)
    {
        if (this._isBuilt)
            throw new InvalidOperationException("Cannot add textures after atlas has been built.");

        ArgumentNullException.ThrowIfNull(texture);

        return this._textures.Add(texture);
    }
     
    public void Build(int padding = 0, bool mipmap = false)
    {
        if (this._isBuilt)
            throw new InvalidOperationException("Atlas has already been built.");

        if (this._textures.Count == 0)
            throw new InvalidOperationException("No textures to build atlas.");
         
        int totalWidth = 0;
        int maxHeight = 0;

        foreach (var texture in this._textures)
        {
            totalWidth += texture.Width + padding;
            if (texture.Height > maxHeight)
                maxHeight = texture.Height;
        }
         
        if (this._textures.Count > 0)
            totalWidth -= padding;
         
        this._atlasTexture = new RenderTarget2D(
                this._device,
                totalWidth,
                maxHeight,
                mipmap,
                SurfaceFormat.Color,
                DepthFormat.None
            );
         
        RenderTargetBinding[] previousTargets = this._device.GetRenderTargets();

        Vp2t[] vertices = new Vp2t[4];
        int[] indices = [0, 1, 2, 0, 3, 2];

        try
        {
            this._device.SetRenderTarget(this._atlasTexture);
            this._device.Clear(Color.Transparent);

            _shader.Projection = Matrix.CreateOrthographicOffCenter(
                0, totalWidth,
                maxHeight, 0,
                0, 1
            );
            int currentX = 0;
             
            foreach (var texture in this._textures)
            {
                rect position = new(currentX, 0, texture.Width, texture.Height);
                vertices[0] = new(position[0], vec2.Zero);
                vertices[1] = new(position[1], vec2.UnitX);
                vertices[2] = new(position[2], vec2.One);
                vertices[3] = new(position[3], vec2.UnitY);

                _shader.ApplyParameters();
                _shader.ApplyEffect();
                this._device.Textures[0] = texture;
                this._device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, vertices, 0, 4, indices, 0, 2);
                 
                this._texturePositions[texture] = position;

                currentX += texture.Width + padding;
            }
             
        }
        finally
        { 
            this._device.SetRenderTargets(previousTargets);
        }

        this._isBuilt = true;
    }
     
    public rect GetXY(Texture2D texture, rect sourceXY)
    {
        if (!this._isBuilt)
            throw new InvalidOperationException("Atlas has not been built yet.");

        if (!this._texturePositions.TryGetValue(texture, out rect atlasPosition))
            throw new ArgumentException("Texture not found in atlas", nameof(texture));

        float atlasX = atlasPosition.X + sourceXY.X;
        float atlasY = atlasPosition.Y + sourceXY.Y;

        return new rect(
            atlasX,
            atlasY,
            sourceXY.Width,
            sourceXY.Height
        );
    }
    public rect GetUV(Texture2D texture, rect sourceXY)
    {
        if (!this._isBuilt)
            throw new InvalidOperationException("Atlas has not been built yet.");

        if (!this._texturePositions.TryGetValue(texture, out rect atlasPosition))
            throw new ArgumentException("Texture not found in atlas", nameof(texture));
         
        float atlasX = atlasPosition.X + sourceXY.X;
        float atlasY = atlasPosition.Y + sourceXY.Y;
        float atlasRight = atlasX + sourceXY.Width;
        float atlasBottom = atlasY + sourceXY.Height;
         
        float invWidth = 1.0f / this._atlasTexture!.Width;
        float invHeight = 1.0f / this._atlasTexture.Height;

        float left = atlasX * invWidth;
        float top = atlasY * invHeight;
        float right = atlasRight * invWidth;
        float bottom = atlasBottom * invHeight;

        return new rect(left, top, right - left, bottom - top);
    }
     
    public rect GetUV(Texture2D texture)
    { 
        return this.GetUV(texture, new Rectangle(0, 0, texture.Width, texture.Height));
    }
     
    public rect GetAtlasPosition(Texture2D texture)
    {
        if (!this._isBuilt)
            throw new InvalidOperationException("Atlas has not been built yet.");

        if (this._texturePositions.TryGetValue(texture, out rect position))
            return position;

        throw new ArgumentException("Texture not found in atlas", nameof(texture));
    }
     
    public void Dispose()
    {
        GC.SuppressFinalize(this);
        this._atlasTexture?.Dispose();
        this._atlasTexture = null;
        this._textures.Clear();
        this._texturePositions.Clear();
        this._isBuilt = false;
    }

    public bool IsBuilt => this._isBuilt;

    public int TextureCount => this._textures.Count;
}
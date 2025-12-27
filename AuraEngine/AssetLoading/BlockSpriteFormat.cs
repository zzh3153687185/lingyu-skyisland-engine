using AuraEngine.Framework;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Drawing;
using System.IO;

namespace AuraEngine.AssetLoading;

public enum BlockSpriteFormat
{
    SingleBlock = 0,
    PixelExtend = 1,
    NineCellGrid = 2,
    NineCellArray = 3,
    IndependentArray = 4
}

public sealed class BlockSprite : ILoadableResources
{
    public BlockSpriteFormat Format { get; private set; }

    public rect NeutralSourceRect { get; private set; }
    public Texture2D NeutralTile { get => field ?? throw new NotInitializeException(); private set; }

    private Texture2D[] _textures = null!;

    public Texture2D this[int index] => _textures[index];

    public void Load(ContentManager content, string relativePath)
    {
        Texture2D[] textures = FindPossibleResources(content, ref relativePath);
        this.AnalysisFormat(textures);
    }

    private static Texture2D[] FindPossibleResources(ContentManager content, ref string relativePath)
    {
        Texture2D[] textures;
        string extension = Path.GetExtension(relativePath).ReplaceIfEmpty(".png");
        relativePath = relativePath.TrimEnd(extension);

        int sizeA = 0, sizeB = 0;

        if (File.Exists(
            Path.Combine(content.RootDirectory, relativePath  + ".xnb")
        )) sizeA++;
        if (File.Exists(
            Path.Combine(content.RootDirectory, relativePath + extension)
        )) sizeB++;

        while (File.Exists(
            Path.Combine(content.RootDirectory, relativePath + sizeA.ToString() + ".xnb")
        )) sizeA++;
        while (File.Exists(
            Path.Combine(content.RootDirectory, relativePath + sizeB.ToString() + extension)
        )) sizeB++;
        if (sizeA == 0 && sizeB == 0)
            throw new ContentLoadException($"Cannot find any resource at path {relativePath} with supported formats.");
        if (sizeA > sizeB)
        {
            textures = new Texture2D[sizeA];
            for (int i = 0; i < sizeA; i++)
            {
                textures[i] = content.Load<Texture2D>(relativePath + i.ToString());
            }
        }
        else
        {
            textures = new Texture2D[sizeB];
            for (int i = 0; i < sizeB; i++)
            {
                textures[i] = Texture2D.FromStream(
                    GameStates.Global.Device,
                    File.OpenRead(Path.Combine(content.RootDirectory, relativePath + i.ToString() + extension))
                );
            }
        }

        return textures;
    }

    private void AnalysisFormat(Texture2D[] textures)
    {
        if (textures.Length == 1)
        {
            this.NeutralTile = textures[0];
            vec2i size = this.NeutralTile.Bounds.Size;
            if (
                (size.X & (-size.X)) == size.X &&
                (size.Y & (-size.Y)) == size.Y
            )
            {
                this.Format = BlockSpriteFormat.SingleBlock;
            }
            else if (size.X % 96 == 0 && size.Y % 96 == 0)
            {
                this.Format = BlockSpriteFormat.NineCellGrid;
            }
            else
            {
                this.Format = BlockSpriteFormat.PixelExtend;
            }
        }
        else if (textures.Length == 9)
        {
            this.Format = BlockSpriteFormat.NineCellArray;
            this.NeutralTile = textures[4];
            vec2i size = this.NeutralTile.Bounds.Size;
            if (
                (size.X & (-size.X)) != size.X ||
                (size.Y & (-size.Y)) != size.Y
            )
                this.Format = BlockSpriteFormat.IndependentArray;
        }
        else
        {
            this.Format = BlockSpriteFormat.IndependentArray;
            this.NeutralTile = textures[0];
        }

        this._textures = textures; 
        this.NeutralSourceRect = this.Format.SourceRect;
    }
}
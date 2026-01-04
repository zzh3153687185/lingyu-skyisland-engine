using AuraEngine.Framework;
using AuraEngine.Framework.Initialize;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AuraEngine.AssetLoading;

public sealed class SpriteSet : ILoadableResources, IReadOnlyList<Texture2D>
{
    private static List<BlockSpriteFormatResolver> _resolvers = [];

    [GameInitializer]
    public static void Initialize()
    {
        foreach (Type spriteResolver in GameStates.InitializeData.LoadedAssemblies!.SelectMany(x => x.GetTypes()))
        {
            if (!spriteResolver.IsAssignableTo(typeof(BlockSpriteFormatResolver))) continue;
            if (spriteResolver.IsAbstract) continue;
            BlockSpriteFormatResolver resolver = Activator.CreateInstance(spriteResolver) as BlockSpriteFormatResolver
                ?? throw new InvalidImplementationException("The BlockSpriteFormatResolver must have parameterless constructor.");
            _resolvers.Add(resolver);
        }
        _resolvers.Sort((x, y) => x.Format - y.Format);
    }

    public BlockSpriteFormat Format { get; private set; }

    public rect NeutralSourceRect { get; private set; }
    public Texture2D NeutralTile { get => field ?? throw new NotInitializeException(); private set; }

    public int Count => this._textures.Length;

    private Texture2D[] _textures = null!;
    private int[] _semanticMap = new int[42];
    private rect[] _sources = new rect[42];

    StaticAtlas? _mipmapAtlas;
     
    /// <summary>
    /// Get the atlas with mipmap. First call of this property will load the atlas.
    /// </summary>
    public StaticAtlas MippedAtlas
    {
        get
        {
            if (_mipmapAtlas is not null)
                return _mipmapAtlas;
            _mipmapAtlas = new();
            foreach (var texture in this._textures)
                _mipmapAtlas.Add(texture);
            _mipmapAtlas.Build(mipmap: true);
            return _mipmapAtlas;
        }
    }

    public bool MipmapAtlasGenerated => _mipmapAtlas is not null;

    public (Texture2D texture, rect source) GetAt(BlockTextureSemantic semantic)
    {
        int idx = this._semanticMap[(int)semantic];
        return (this._textures[idx], this._sources[(int)semantic]);
    }
    public Texture2D this[int index] => this._textures[index];

    public void Load(ContentManager content, string relativePath)
      {
        Texture2D[] textures = FindPossibleResources(content, ref relativePath);
        this.ResolveFormat(textures);
    }

    private static Texture2D[] FindPossibleResources(ContentManager content, ref string relativePath)
    {
        Texture2D[] textures;
        string extension = Path.GetExtension(relativePath).ReplaceIfEmpty(".png");
        relativePath = relativePath.TrimEnd(extension);

        int sizeA = 0, sizeB = 0;
        int stA = 0, stB = 0;

        if (sizeA == 0 && File.Exists(
            Path.Combine(content.RootDirectory, relativePath + ".xnb")
        )) { sizeA++; stA = 1; }
        if (sizeB == 0 && File.Exists(
            Path.Combine(content.RootDirectory, relativePath + extension)
        )) { sizeB++; stB = 1; }

        while (File.Exists(
            Path.Combine(content.RootDirectory, relativePath + sizeA.ToString() + ".xnb")
        ))
            sizeA++;
            
        while (File.Exists(
            Path.Combine(content.RootDirectory, relativePath + sizeB.ToString() + extension)
        ))
            sizeB++;
        
        if (sizeA == 0 && sizeB == 0)
            throw new ContentLoadException($"Cannot find any resource at path {relativePath} with supported formats.");
        if (sizeA > sizeB)
        {
            textures = new Texture2D[sizeA];
            for (int i = 0; i < stA; i++)
            {
                textures[i] = content.Load<Texture2D>(relativePath);
            }
            for (int i = stA; i < sizeA; i++)
            {
                textures[i] = content.Load<Texture2D>(relativePath + i.ToString());
            }
        }
        else
        {
            textures = new Texture2D[sizeB];
            for (int i = 0; i < stB; i++)
            {
                using var fs = File.OpenRead(Path.Combine(content.RootDirectory, relativePath + extension));
                textures[i] = Texture2D.FromStream(GameStates.Global.Device, fs);
            }
            for (int i = stB; i < sizeB; i++)
            {
                using var fs = File.OpenRead(Path.Combine(content.RootDirectory, relativePath + i.ToString() + extension));
                textures[i] = Texture2D.FromStream(GameStates.Global.Device, fs);
            }
        }

        return textures;
    }

    private void ResolveFormat(Texture2D[] textures)
    {
        this._textures = textures;
        foreach (var resolver in _resolvers)
        {
            if(resolver.IsTexturesMatch(textures))
            {
                this.Format = resolver.Format;
                var (semanticMap, sourceRects) = resolver.GenerateMap(textures);
                this._semanticMap = semanticMap;
                this._sources = sourceRects;
                this.NeutralTile = textures[this._semanticMap[(int)BlockTextureSemantic.Neutral]];
                this.NeutralSourceRect = this._sources[this._semanticMap[(int)BlockTextureSemantic.Neutral]];
                this._textures = textures;
                return;
            }
        }
        this.Format = BlockSpriteFormat.IndependentArray;
        this.NeutralTile = textures[0];
        this.NeutralSourceRect = new rect(0, 0, this.NeutralTile.Width, this.NeutralTile.Height);
    }

    private class BlockSpriteEnumerator(SpriteSet blockSprite) : IEnumerator<Texture2D>
    {
        private readonly SpriteSet _blockSprite = blockSprite;
        private int _index = -1;

        public Texture2D Current => this._blockSprite._textures[this._index];
        object IEnumerator.Current => this.Current;
        public void Dispose()
        {
        }
        public bool MoveNext()
        {
            this._index++;
            return this._index < this._blockSprite._textures.Length;
        }
        public void Reset()
        {
            this._index = -1;
        }
    }

    public IEnumerator<Texture2D> GetEnumerator()
    {
        return new BlockSpriteEnumerator(this);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return this.GetEnumerator();
    }
}
using AuraEngine.Profile;
using System;
using System.Runtime.CompilerServices;


namespace AuraEngine.Sandbox;

/// <summary>
/// A chunk of blocks in the world. <br/>
/// A chunk with coordinate (s, t) will keep the blocks with x in range [128*s, 128*(s+1)) and y in range [128*t, 128*(t+1)). <br/>
/// To make chunk load faster, we do not use json deserailize. We just store the id of blocks in every place.
/// </summary>
public class BlockChunk
{
    private readonly int _s, _t;
    public vec2i ChunkCoord => new(this._s, this._t);

    public const int CHUNK_SIZE_BIT = 7;
    public const int CHUNK_SIZE = 1 << CHUNK_SIZE_BIT;
    public const int RENDER_SPLIT_SIZE_BIT = 2;
    public const int RENDER_SPLIT_SIZE = 1 << RENDER_SPLIT_SIZE_BIT;

    private readonly IDType[,] _blockIds = new IDType[CHUNK_SIZE, CHUNK_SIZE];
    private readonly IDType[,] _decorateIds = new IDType[CHUNK_SIZE, CHUNK_SIZE];
    private readonly IBlockChunkDrawer?[,] _drawers = new IBlockChunkDrawer[RENDER_SPLIT_SIZE, RENDER_SPLIT_SIZE];
    private bool _dirty = false;

    /// <summary>
    /// Directly get or set the block id at local chunk coordinate (x, y). <br/>
    /// No other update event will be triggered.
    /// Relative drawing component will receive an update
    /// </summary>
    /// <param name="x"></param>
    /// <param name="y"></param>
    /// <returns></returns>
    public IDType this[int x, int y]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get { return this._blockIds[x, y]; }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set { this._blockIds[x, y] = value; }
    }

    private byte[] BlockIdDeserailized
    {
        get
        {
            int areaSize = CHUNK_SIZE * CHUNK_SIZE * sizeof(IDType);
            byte[] bytes = new byte[areaSize * 2];
            Buffer.BlockCopy(this._blockIds, 0, bytes, 0, areaSize);
            Buffer.BlockCopy(this._decorateIds, 0, bytes, areaSize, areaSize);
            return bytes;
        }
    }

    private readonly IProfileEntry _profile;

    private readonly World _world;

    public const string CHUNK_DIRECTORY = "Chunks";
    public const string CHUNK_EXTENSION = "chk";

    private string Path => System.IO.Path.Combine(
        FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
        CHUNK_DIRECTORY, $"_{this._s}_{this._t}.{CHUNK_EXTENSION}");

    public BlockChunk(World world, vec2i st)
    {
        this._world = world;
        this._s = st.X; this._t = st.Y;
        string path = this.Path;
        this._profile = world.Files.Load(path);
        this._profile.BeforeSave += () =>
        {
            if (!this._dirty) return;
            this._dirty = false;
            this.Save(false);
        };
        if (!this._profile.LoadSuccessful)
        {
            // ungenerated chunk. 
            this._blockIds = world.GeneratingBuffers.Terrain.GenerateGround(world, st.X, st.Y);
            this._profile.Save(this.BlockIdDeserailized, writeFile: false);
            this._dirty = true;
        }
        else
        {
            this.Load();
        }
        // no need to deserailize
    }

    public void Load()
    {
        unsafe
        {
            fixed (byte* src = this._profile.Data)
            {
                int areaSize = CHUNK_SIZE * CHUNK_SIZE * sizeof(ushort);
                fixed (ushort* dst = this._blockIds)
                {
                    Buffer.MemoryCopy(src, dst, areaSize, areaSize);
                }
                fixed (ushort* dst = this._decorateIds)
                {
                    Buffer.MemoryCopy(src + areaSize, dst, areaSize, areaSize);
                }
                this._profile.MarkDirty();
            }
        }
    }

    public void AttachDrawer(int locS, int locT, IBlockChunkDrawer drawer)
    {
        var old = this._drawers[locS, locT];
        old?.Dispose();
        this._drawers[locS, locT] = drawer;
    }

    public bool ExistDrawer(int locS, int locT)
    {
        var cur = this._drawers[locS, locT];
        if (cur == null) return false;
        if (cur.Disposed)
        {
            this._drawers[locS, locT] = null;
            return false;
        }
        return true;
    }

    public void DrawInLocalArea(recti localUV)
    {
        int renderBlockSize = BlockChunk.CHUNK_SIZE / BlockChunk.RENDER_SPLIT_SIZE;
        int l = localUV.Left / renderBlockSize;
        int r = (localUV.Right + renderBlockSize - 1) / renderBlockSize;
        int t = localUV.Top / renderBlockSize;
        int b = (localUV.Bottom + renderBlockSize - 1) / renderBlockSize;
        for (int locS = l; locS < r; locS++)
            for (int locT = t; locT < b; locT++)
            {
                if (this.ExistDrawer(locS, locT)) this._drawers[locS, locT]!.Draw();
            }
    }

    private void Save(bool writeFile = false)
    {
        if (this._profile.LoadSuccessful)
        {
            this._profile.Save(this.BlockIdDeserailized, writeFile);
        }
        else
        {
            throw new InvalidOperationException("Cannot save an ungenerated chunk.");
        }
    }

    public void Dispose()
    {
        this.Save(true);
        foreach (IBlockChunkDrawer? drawer in this._drawers)
        {
            drawer?.Dispose();
        }
        this._profile.Dispose();
    }
}

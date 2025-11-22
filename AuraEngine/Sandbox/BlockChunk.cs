using AuraEngine.Profile;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static System.Runtime.InteropServices.JavaScript.JSType;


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

    private ushort[] _blockCounts;
    public ReadOnlySpan<ushort> BlockCounts => this._blockCounts;
    private HashSet<ushort> _existedBlock;
    public IReadOnlyCollection<ushort> ExistedBlock => _existedBlock;

    [MemberNotNull(nameof(_blockCounts), nameof(_existedBlock))]
    private void MakeBlockStatistic()
    {
        this._blockCounts = new ushort[IDType.MaxValue + 1];
        this._existedBlock = new(16);
        foreach (IDType id in this._blockIds)
        {
            if (this._blockCounts[id] == 0) this._existedBlock.Add(id);
            this._blockCounts[id]++;
        }
    }

    private readonly IDType[] _blockIds;
    private readonly IDType[] _decorateIds = new IDType[CHUNK_SIZE * CHUNK_SIZE];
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
        get { return this._blockIds[x | (y << CHUNK_SIZE_BIT)]; }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set
        {
            int idx = x | (y << CHUNK_SIZE_BIT);
            IDType old = this._blockIds[idx];
            if (old == value) return;
            this._blockCounts[old]--;
            if (this._blockCounts[old] == 0) this._existedBlock.Remove(old);
            this._blockIds[idx] = value;
            if (this._blockCounts[value] == 0) this._existedBlock.Add(value);
            this._blockCounts[value]++;
            this._dirty = true;
            int locS = (x << RENDER_SPLIT_SIZE_BIT) >> CHUNK_SIZE_BIT,
                locT = (y << RENDER_SPLIT_SIZE_BIT) >> CHUNK_SIZE_BIT;

            var curDrawer = this._drawers[locS, locT];
            if (curDrawer != null)
            {
                if (curDrawer.Disposed)
                {
                    this._drawers[locS, locT] = null;
                }
                else
                {
                    curDrawer.OnBlockUpdate(locS, locT, value);
                }
            }
        }
    }

    private byte[]? _serializationBuffer; 
    private byte[] BlockIdSerailized
    {
        get
        {
            int areaSize = CHUNK_SIZE * CHUNK_SIZE * sizeof(IDType); 
            _serializationBuffer ??= new byte[areaSize * 2];
            Buffer.BlockCopy(this._blockIds, 0, _serializationBuffer, 0, areaSize);
            Buffer.BlockCopy(this._decorateIds, 0, _serializationBuffer, areaSize, areaSize);
            return _serializationBuffer;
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
            this.FlushToProfile(false);
        };
        if (!this._profile.LoadSuccessful)
        {
            // ungenerated chunk. 
            this._blockIds = world.GeneratingBuffers.Terrain.GenerateGround(world, st.X, st.Y);
            this._profile.Save(this.BlockIdSerailized, writeFile: false);
            this._dirty = true;
        }
        else
        {
            this._blockIds = new IDType[CHUNK_SIZE * CHUNK_SIZE]; 
            this.Load();
        }
        this.MakeBlockStatistic();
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

    private void FlushToProfile(bool writeFile = false)
    {
        if (this._profile.LoadSuccessful)
        {
            this._profile.Save(this.BlockIdSerailized, writeFile);
        }
        else
        {
            throw new InvalidOperationException("Cannot save an ungenerated chunk.");
        }
    }

    public void Dispose()
    {
        this.FlushToProfile(true);
        foreach (IBlockChunkDrawer? drawer in this._drawers)
        {
            drawer?.Dispose();
        }
        this._profile.Dispose();
    }
}

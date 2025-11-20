using AuraEngine.Profile;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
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
    public vec2i ChunkCoord => new(_s, _t);

    public const int CHUNK_SIZE_BIT = 7;
    public const int CHUNK_SIZE = 1 << CHUNK_SIZE_BIT;

    private readonly IDType[,] _blockIds = new IDType[CHUNK_SIZE, CHUNK_SIZE];
    private readonly IDType[,] _decorateIds = new IDType[CHUNK_SIZE, CHUNK_SIZE];
    private bool _dirty = false;

    /// <summary>
    /// Directly get or set the block id at local chunk coordinate (x, y). <br/>
    /// No other event will be triggered.
    /// </summary>
    /// <param name="x"></param>
    /// <param name="y"></param>
    /// <returns></returns>
    public IDType this[int x, int y]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get { return _blockIds[x, y]; }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set { _blockIds[x, y] = value; }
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
        this._profile.Dispose();
    }
}

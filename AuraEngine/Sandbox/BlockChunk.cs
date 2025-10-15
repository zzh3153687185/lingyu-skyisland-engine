using AuraEngine.Profile;
using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace AuraEngine.Sandbox;

/// <summary>
/// A chunk of blocks in the world. <br/>
/// A chunk with coordinate (s, t) will keep the blocks with x in range [128*s, 128*(s+1)) and y in range [128*t, 128*(t+1)). <br/>
/// To make chunk load faster, we do not use json deserailize. We just store the id of blocks in every place.
/// </summary>
public class BlockChunk
{
    private readonly int _s, _t;

    public const int CHUNK_SIZE = 128;

    private readonly IDType[,] _blockIds = new IDType[CHUNK_SIZE, CHUNK_SIZE];

    private byte[] BlockIdDeserailized
    {
        get
        {
            IDType[,] array = this._blockIds;
            int width = array.GetLength(0);
            int height = array.GetLength(1);
            byte[] bytes = new byte[width * height * sizeof(IDType)];
            System.Buffer.BlockCopy(array, 0, bytes, 0, bytes.Length);
            return bytes;
        }
    }

    private readonly IProfileEntry _profile;

    private readonly World _world;

    private static readonly string ChunkDirectory = "Chunks";
    private static readonly string ChunkExtension = "chk";

    private string Path => System.IO.Path.Combine(
        ProfileManager.WorldDirectory, this._world.Settings.DirectoryName,
        ChunkDirectory, $"_{this._s}_{this._t}.{ChunkExtension}");

    public BlockChunk(World world, int s, int t)
    {
        this._world = world;
        this._s = s; this._t = t;
        string path = this.Path;
        this._profile = ProfileManager.Load(path);
        if (!this._profile.LoadSuccessful)
        {
            // ungenerated chunk. 
            this._blockIds = world.GeneratingBuffers.Terrain.GenerateGround(world, s, t);
            this._profile.Save(this.BlockIdDeserailized, writeFile: false);
        } 
        // no need to deserailize
    }

}

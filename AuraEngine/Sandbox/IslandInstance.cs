using AuraEngine.Framework;
using AuraEngine.Profile;
using System.Threading.Tasks;

namespace AuraEngine.Sandbox;

public class IslandInstance
{
    private readonly IslandTemplate _template;
    public IslandTemplate Template => this._template;
    private readonly World _world;

    private readonly int _s, _t;
    public vec2i IslandChunkCoord => new vec2i(this._s, this._t);
    private readonly IProfileEntry _profile;
    private IIslandData _data;

    public IslandInstance(World world, IslandTemplate template, vec2i st)
    {
        this._s = st.X; this._t = st.Y;
        this._world = world;
        this._template = template;
        string path = this.Path;
        SeedType islandSeed;

        unchecked
        {
            islandSeed = world.Settings.Seeds.ChunkSeed ^ (ulong)st.X * 73856093L ^ (ulong)st.Y * 19349663L;
        }

        this._profile = world.Files.LoadOrCreate(path, () => this._data = this._template.CreateIslandData(world, islandSeed));

        if (this._data == null)
        {
            if (this._profile.TryDeseralize(template.IslandDataType, out var data))
                this._data = (IIslandData)data;
            else
                throw new ResourceFaultException($"Island data at ({st.X}, {st.Y}) is corrupted.");
        }
    }

    private static readonly string IslandDirectory = "Islands";
    private static readonly string IslandExtension = "dat";

    private string Path => System.IO.Path.Combine(
        FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
        IslandDirectory, $"island_{this._s}_{this._t}.{IslandExtension}");

    public IDType[] GenerateGround(int s, int t)
    {
        return this._template.GenerateGround(this._world.WorldTable, this._data, s - this._s, t - this._t);
    }

    public void Unload()
    {
        Task.Run(() =>
        {
            this._profile.Save(this._data, true);
            this._profile.Dispose();
        });
    }
}

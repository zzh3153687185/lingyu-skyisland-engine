using AuraEngine.Profile;
using System;

namespace AuraEngine.Sandbox;

public class IslandInstance
{
    IslandTemplate _template;
    World _world;

    int _s, _t; 
    private readonly IProfileEntry _profile;
    IIslandData _data;

    public IslandInstance(World world, IslandTemplate template, int s, int t)
    {
        _s = s; _t = t;
        _world = world;
        _template = template;
        string path = this.Path;
        SeedType islandSeed;
        
        unchecked
        {
            islandSeed = world.Settings.Seeds.ChunkSeed ^ s * 73856093L ^ t * 19349663L;
        }

        this._profile = ProfileManager.LoadOrCreate(path, () => _data = _template.CreateIslandData(islandSeed));
        
        if(_data == null)
        {
            // data exist in file.

            if (this._profile.TryDeseralize<IIslandData>(out var data))
            {
                // data is successfully loaded
                _data = data;
            }
            else
            {
                // data exist but deserailize failed. Create new data.
                _data = _template.CreateIslandData(islandSeed);
                this._profile.Save(_data, false);
            }
        }
    }

    private static readonly string IslandDirectory = "Islands";
    private static readonly string IslandExtension = "dat";

    private string Path => System.IO.Path.Combine(
        ProfileManager.WorldDirectory, this._world.Settings.DirectoryName,
        IslandDirectory, $"island_{this._s}_{this._t}.{IslandExtension}");

    internal IDType[,] GenerateGround(int s, int t)
    {
        return _template.GenerateGround(this._world.WorldTable, _data, s - _s, t - _t);
    }


}

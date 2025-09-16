using AuraEngine.Profile;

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
        this._profile = ProfileManager.LoadOrCreate(path, () => _data = _template.CreateIslandData());
        if(_data == null)
        {
            if (this._profile.TryDeseralize<IIslandData>(out var data))
            {
                _data = data;
            }
            else
            {
                _data = _template.CreateIslandData();
                this._profile.Save(_data, false);
            }
        }
    }

    private static readonly string IslandDirectory = "Islands";
    private static readonly string IslandExtension = "dat";

    private string Path => System.IO.Path.Combine(
        ProfileManager.WorldDirectory, this._world.Settings.DirectoryName,
        IslandDirectory, $"_{this._s}_{this._t}.{IslandExtension}");

}

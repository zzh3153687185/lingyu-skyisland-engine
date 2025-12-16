using AuraEngine.Profile;
using System.IO;

namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{
    public partial class ContainerBuffer
    {
        World _world;

        private string Path => System.IO.Path.Combine(
            FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
            ItemContainer.CONTAINER_DIRECTORY);

        public ContainerBuffer(World world)
        {
            this._world = world;
            Directory.CreateDirectory(System.IO.Path.Combine(FileBuffer.ProfileDirectory, this.Path));
        }
    }
}
using AuraEngine.Sandbox;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IAtlasManager
    {
        IDType TryGetIndex(IDType blkId); 
        IDType Insert(IDType blkId);
        IEnumerable<IDType> FetchDirtyBlockIds();
    }
}

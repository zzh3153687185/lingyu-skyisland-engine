using AuraEngine.Sandbox;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IAtlasManager
    {
        /// <summary>
        /// Get the index of the block in the atlas, or 0 if the block is not in the atlas.
        /// </summary>
        /// <param name="blk"></param>
        /// <returns></returns> 
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        IDType TryGetIndex(IDType blkId); 
        IDType Insert(IDType blkId);
        IEnumerable<IDType> FetchDirtyBlockIds();
    }
}

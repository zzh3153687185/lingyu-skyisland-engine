using AuraEngine.AssetLoading;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Sandbox.Blocks;

public sealed class GrassBlock : BlockTemplate
{ 
    public GrassBlock() : base(Textures.BlockSet1, new(324, 227, 425, 425))
    {
    }
}
public sealed class AirBlock : BlockTemplate
{ 
    public AirBlock() : base(null, null)
    {
    }
}
public sealed class LakeBlock : BlockTemplate
{ 
    public LakeBlock() : base(Textures.PixUnit, null)
    {
    }
} 
public sealed class DuneBlock : BlockTemplate
{ 
    public DuneBlock() : base(Textures.PixUnit, null)
    {
    }
}

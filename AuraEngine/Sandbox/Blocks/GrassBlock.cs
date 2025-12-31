using AuraEngine.AssetLoading;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Sandbox.Blocks;

public sealed class GrassBlock : BlockTemplate
{ 
    public GrassBlock() : base(Textures.BlockGrass, renderConfig: new() { FluidErodableProportion = 0.1f })
    {
    }
}

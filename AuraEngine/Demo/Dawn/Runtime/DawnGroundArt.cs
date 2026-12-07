using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Scenes.Worlds;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.IO;

namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>
/// Dawn-only, stateless ground dressing. It never registers world entities, changes cells,
/// edits saves, or supplies collision. Terrain is at depth .5 and actors near .0714;
/// these opaque meshes stay between them, independent of object draw order.
/// </summary>
public sealed class DawnGroundArt : GameEntity<IWorldSceneData>
{
    private const int TilePixels = 32;
    private const int BucketSize = 8;
    private const float RegionDepth = .48f;
    private const float PathDepth = .47f;
    private const float LandmarkDepth = .46f;

    private readonly List<Texture2D> _textures = new();
    private readonly List<GroundMesh> _meshes = new();
    private MatrixTransformShader? _effect;
    private bool _disposed;

    private readonly record struct GroundPoint(double X, double Y);
    private readonly record struct MeshKey(int X, int Y, int Texture, bool Path);
    private readonly record struct PathSegment(GroundPoint A, GroundPoint B, double Width, bool HaulRoad = false);
    private sealed record PaintedTile(int X, int Y, bool Path, col[] Pixels);

    // Visual guides only. All physics and mining still use DawnMap and DawnSession.
    private static readonly GroundPoint[][] Paths =
    {
        new GroundPoint[] { new(-18,-12), new(-14,-9), new(-9,-5), new(-4,-1), new(0,0) },
        new GroundPoint[] { new(0,0), new(4,-1), new(8,-3), new(11,-3) },
        new GroundPoint[] { new(11,-3), new(16,-1), new(22,0), new(27,0) },
        new GroundPoint[] { new(11,-3), new(12,-8), new(15,-13), new(18,-18) },
        new GroundPoint[] { new(0,0), new(-1,6), new(1,11), new(3,15), new(7,20), new(4,25), new(-4,29), new(-14,32), new(-21,29) },
        new GroundPoint[] { new(60,0), new(63,1), new(67,0), new(73,-1) },
        new GroundPoint[] { new(145,1), new(150,0), new(156,-2) }
    };
    private static readonly GroundPoint[][] TerracePaths =
    {
        [new(-9,4), new(-17,6), new(-25,9), new(-34,13), new(-45,15), new(-53,17)],
        [new(-53,17), new(-49,22), new(-41,27), new(-36,34), new(-34,38), new(-30,44)],
        [new(-21,29), new(-25,32), new(-31,35), new(-34,38)],
        [new(-30,44), new(-33,48), new(-42,52), new(-48,53)],
        [new(-30,44), new(-23,49), new(-17,54), new(-12,52), new(-7,46), new(-6,40), new(-9,35), new(-14,32)]
    };
    private static readonly PathSegment[] OldSegments = MakeSegments(Paths, []);
    private static readonly PathSegment[] TerraceSegments = MakeSegments(Paths, TerracePaths);

    private sealed class MeshBuilder
    {
        public readonly List<Vp3ct> Vertices = new();
        public readonly List<int> Indices = new();

        public void Tile(int x, int y, float depth, vec2 uv0, vec2 uv1)
            => Quad(x,y,1,1,depth,uv0,uv1);

        public void Quad(float x, float y, float width, float height, float depth, vec2 uv0, vec2 uv1)
        {
            int i = Vertices.Count;
            // Each tile has a one-pixel replicated gutter in the owned atlas. Point sampling
            // retains the existing 32 logical pixels per cell at both integer and fractional zoom.
            Vertices.Add(new(new(x,y,depth),col.White,uv0));
            Vertices.Add(new(new(x+width,y,depth),col.White,new(uv1.X,uv0.Y)));
            Vertices.Add(new(new(x+width,y+height,depth),col.White,uv1));
            Vertices.Add(new(new(x,y+height,depth),col.White,new(uv0.X,uv1.Y)));
            Indices.Add(i); Indices.Add(i+1); Indices.Add(i+2);
            Indices.Add(i); Indices.Add(i+2); Indices.Add(i+3);
        }
    }

    private sealed class GroundMesh
    {
        public readonly int X, Y, Right, Bottom, Texture, PrimitiveCount;
        public readonly Vp3ct[] Vertices;
        public readonly int[] Indices;

        public GroundMesh(MeshKey key, MeshBuilder builder)
        {
            X = key.X * BucketSize; Y = key.Y * BucketSize; Texture = key.Texture;
            Right = X + BucketSize; Bottom = Y + BucketSize;
            PrimitiveCount = builder.Indices.Count / 3;
            Vertices = builder.Vertices.ToArray();
            Indices = builder.Indices.ToArray();
        }

        public GroundMesh(float x, float y, float width, float height, int texture, MeshBuilder builder)
        {
            X=(int)MathF.Floor(x);Y=(int)MathF.Floor(y);
            Right=(int)MathF.Ceiling(x+width);Bottom=(int)MathF.Ceiling(y+height);Texture=texture;
            PrimitiveCount=builder.Indices.Count/3;
            Vertices=builder.Vertices.ToArray();Indices=builder.Indices.ToArray();
        }
    }

    public override void Initialize(ISceneData data)
    {
        base.Initialize(data);
        Destroy += (_,_) => DisposeResources();
        try
        {
            // NewVP3CT wraps the engine-owned cached Effect; do not dispose that shared Effect.
            _effect = MatrixTransformShader.NewVP3CT();
            _effect.Discard = true;
            _effect.DiscardThreshold = .5f;
            BuildMeshes();
            BuildLandmarks();
        }
        catch { DisposeResources(); throw; }
    }

    private void BuildLandmarks()
    {
        foreach(var landmark in DawnGroundLandmarks.All)
        {
            using var stream=File.OpenRead(Path.Combine("Content",landmark.Texture));
            Texture2D texture=Texture2D.FromStream(GameStates.Global.Device,stream);
            try
            {
                var pixels=new col[texture.Width*texture.Height];texture.GetData(pixels);
                int left=texture.Width,top=texture.Height,right=-1,bottom=-1;
                for(int i=0;i<pixels.Length;i++)
                {
                    // Same runtime import policy as DawnWorldArt: reject generated faint halos,
                    // retain hard opaque pixels, and leave the original transparent PNG untouched.
                    col p=pixels[i];pixels[i]=p.A<220?col.Transparent:new col(p.R,p.G,p.B,(byte)255);
                    if(pixels[i].A==0)continue;
                    left=Math.Min(left,i%texture.Width);right=Math.Max(right,i%texture.Width);
                    top=Math.Min(top,i/texture.Width);bottom=Math.Max(bottom,i/texture.Width);
                }
                if(right<left)throw new InvalidDataException("Dawn landmark has no opaque pixels: "+landmark.Texture);
                texture.SetData(pixels);
                int index=_textures.Count;_textures.Add(texture);
                float x=(float)landmark.X-landmark.Width*.5f,y=(float)landmark.Y-landmark.Height*.5f;
                var builder=new MeshBuilder();
                builder.Quad(x,y,landmark.Width,landmark.Height,LandmarkDepth,
                    new((float)left/texture.Width,(float)top/texture.Height),
                    new((float)(right+1)/texture.Width,(float)(bottom+1)/texture.Height));
                _meshes.Add(new GroundMesh(x,y,landmark.Width,landmark.Height,index,builder));
            }
            catch
            {
                // Once registered, Initialize's shared failure cleanup owns this texture.
                if(!_textures.Contains(texture))texture.Dispose();
                throw;
            }
        }
    }

    private static col[] ReadOpaqueTile(SpriteSet sprite, col[]? background, string name)
    {
        // SpriteSet owns the original. PixelExtend's neutral rectangle is (4,4,32,32),
        // whereas Grass's neutral is tile 8. Never stretch the whole 40x40 source onto one cell.
        Texture2D source = sprite.NeutralTile;
        rect crop = sprite.NeutralSourceRect;
        int sx = (int)crop.X, sy = (int)crop.Y;
        if (crop.Width != TilePixels || crop.Height != TilePixels || sx < 0 || sy < 0
            || sx+TilePixels > source.Width || sy+TilePixels > source.Height)
            throw new InvalidOperationException("Dawn ground requires a valid 32x32 neutral tile: "+name);
        var sourcePixels = new col[source.Width*source.Height]; source.GetData(sourcePixels);
        var below = background ?? new col[TilePixels*TilePixels];
        if (background is null) Array.Fill(below,new col(96,117,64));
        var pixels = new col[TilePixels*TilePixels];
        for (int y=0; y<TilePixels; y++) for (int x=0; x<TilePixels; x++)
        {
            col p = sourcePixels[(y+sy)*source.Width+x+sx], b = below[y*TilePixels+x];
            int a = p.A, inverse = 255-a;
            pixels[y*TilePixels+x] = new col(
                (byte)((p.R*a+b.R*inverse+127)/255),
                (byte)((p.G*a+b.G*inverse+127)/255),
                (byte)((p.B*a+b.B*inverse+127)/255),(byte)255);
        }
        return pixels;
    }

    private static col[] ReadDressing(string name,int width,int height)
    {
        using var stream=File.OpenRead(Path.Combine("Content","Demo/Dawn/Art/Terrain",name+".png"));
        using var texture=Texture2D.FromStream(GameStates.Global.Device,stream);
        if(texture.Width!=width||texture.Height!=height)
            throw new InvalidDataException("Unexpected Dawn ground asset dimensions: "+name);
        var pixels=new col[width*height];texture.GetData(pixels);
        return pixels;
    }

    // Stable across saves, sessions, platform and enumeration order; never uses simulation RNG.
    internal static int DressingVariant(int x,int y,int count)
    {
        uint hash=unchecked((uint)x*0x85ebca6bu^(uint)y*0xc2b2ae35u);
        hash^=hash>>16;hash=unchecked(hash*0x7feb352du);hash^=hash>>15;
        return (int)(hash%(uint)count);
    }

    // Remove the weighted mean before tapering at the tile boundary. Blending the
    // source tile's colour here creates dark square centres even when its edges match.
    private static double[] DressingRelief(col[] pixels)
    {
        double sum=0,weight=0;
        var result=new double[TilePixels*TilePixels];
        for(int y=0;y<TilePixels;y++)for(int x=0;x<TilePixels;x++)
        {
            int i=y*TilePixels+x;
            double taper=Math.Clamp(Math.Min(Math.Min(x,31-x),Math.Min(y,31-y))/5.0,0,1);
            result[i]=taper;sum+=Luma(pixels[i])*taper;weight+=taper;
        }
        double mean=sum/weight;
        for(int i=0;i<result.Length;i++)result[i]*=Luma(pixels[i])-mean;
        return result;
    }

    private static col AddRelief(col c,double relief,double scale)
        => Opaque(c.R+relief*scale,c.G+relief*scale,c.B+relief*scale);

    private sealed record GroundPatch(double X,double Y,double Width,double Height,col[] Pixels)
    {
        public col Paint(col below,double px,double py)
        {
            double u=(px-X)/Width+.5,v=(py-Y)/Height+.5;
            if(u<0||u>=1||v<0||v>=1)return below;
            col p=Pixels[(int)(v*48)*64+(int)(u*64)];
            return Mix(below,p,p.A/255.0*.46);
        }
    }

    private void BuildMeshes()
    {
        col[] grass=ReadOpaqueTile(Textures.BlockGrass,null,"grass");
        col[] sand=ReadOpaqueTile(Textures.BlockSand,grass,"sand");
        col[] stone=ReadOpaqueTile(Textures.BlockSandstone,grass,"stone");
        // Preserve actual material detail, but remove the source sand's yellow saturation and
        // the large sandstone pebbles' hard black outline. No source asset is rewritten.
        col[] soil=Palette(sand,new col(119,114,96),.42);
        col[] courtyard=Palette(stone,new col(128,128,114),.36);
        col[] springStone=Palette(stone,new col(121,132,123),.32);
        col[] ancientStone=Palette(stone,new col(114,123,118),.40);
        col[] copperStone=Palette(stone,new col(137,112,84),.42);
        col[] meadow=Palette(grass,new col(124,157,80),.80);
        col[] shade=Palette(grass,new col(99,129,78),.85);
        var grasses=new col[][] { ReadDressing("ground_grass_a",32,32), ReadDressing("ground_grass_b",32,32),
            ReadDressing("ground_grass_c",32,32), ReadDressing("ground_grass_d",32,32) };
        var soils=new col[][] { ReadDressing("ground_dirt_a",32,32), ReadDressing("ground_dirt_b",32,32) };
        var rocks=new col[][] { ReadDressing("ground_rock_a",32,32), ReadDressing("ground_rock_b",32,32) };
        var veins=new col[][] { ReadDressing("ore_vein_surface_sparse",64,32), ReadDressing("ore_vein_surface_cluster",64,32),
            ReadDressing("ore_vein_surface_rich",64,32) };
        var grassReliefs=Array.ConvertAll(grasses,DressingRelief);
        var soilReliefs=Array.ConvertAll(soils,DressingRelief);
        var rockReliefs=Array.ConvertAll(rocks,DressingRelief);
        var dirtA=ReadDressing("patch_dirt_0",64,48);var dirtB=ReadDressing("patch_dirt_1",64,48);
        var rockA=ReadDressing("patch_rock_0",64,48);var rockB=ReadDressing("patch_rock_1",64,48);
        GroundPatch[] patches=
        [
            new(-22.7,-8.7,2.5,1.85,dirtA), new(-15.2,-7.9,2.1,1.58,dirtB),
            new(-20.1,-3.3,2.2,1.65,dirtB), new(-10.9,-9.2,2.5,1.9,dirtA),
            new(-14.3,5.4,2.4,1.8,dirtB), new(-19.6,11.2,2.1,1.55,dirtA),
            new(-8.3,8.9,2.4,1.8,dirtB), new(-15.7,26.2,3,2.25,rockA),
            new(-5.1,23.6,2.5,1.88,rockB), new(7.2,22.1,2.2,1.65,rockA)
        ];
        // A fan of broken stone on the uphill side of the loading turn, and loose
        // soil where the haul road leaves the trees. Exclude these on older islands.
        if (DawnMap.HasWestTerraces)
            patches = [.. patches, new(-39.9,34.5,4.4,2.1,rockA), new(-38,35.5,2.4,1.8,rockB),
                new(-29.4,39.6,3.4,1.7,rockB), new(-47.3,22.7,2.7,1.9,dirtB),
                new(-51.1,19.6,3.8,2.5,dirtA)];
        const int tilesPerPage = 32 * 32;
        var tiles = new List<PaintedTile>(tilesPerPage);
        bool southQuarry = DawnMap.HasSouthQuarry;
        bool westTerraces = DawnMap.HasWestTerraces;
        var routes = westTerraces ? TerraceSegments : OldSegments;

        // Shape boundaries are evaluated in world coordinates at each original logical pixel,
        // not randomized once per tile. This eliminates the old square grass/sand checkerboard.
        for (int y=DawnMap.NorthLimit; y<DawnMap.SouthLimit; y++) for (int x=DawnMap.WestLimit; x<DawnMap.EastLimit; x++)
        {
            if (!InteriorTile(x,y)) continue;
            var nearby=new List<PathSegment>();
            foreach (var segment in routes)
                if (SegmentDistance(x+.5,y+.5,segment)<segment.Width+1) nearby.Add(segment);
            bool oreCell = DawnMap.CopperDepth(x+.5,y+.5,southQuarry,westTerraces)>0;
            bool westBank = westTerraces && x < -23 && y < 27 && y > -1;
            bool cutFace = westTerraces && x < -12 && y >= 27 && y <= 61;
            if (nearby.Count==0 && !NearApron(x+.5,y+.5) && !oreCell && !NearMeadow(x+.5,y+.5) && !westBank && !cutFace) continue;
            var pixels=new col[TilePixels*TilePixels];
            var grassDressing=grassReliefs[DressingVariant(x,y,grassReliefs.Length)];
            var soilDressing=soilReliefs[DressingVariant(x,y,soilReliefs.Length)];
            var rockDressing=rockReliefs[DressingVariant(x,y,rockReliefs.Length)];
            var localPatches=new List<GroundPatch>();
            foreach(var patch in patches)
                if(Math.Abs(x+.5-patch.X)<patch.Width*.5+.5&&Math.Abs(y+.5-patch.Y)<patch.Height*.5+.5)
                    localPatches.Add(patch);
            int veinCell=(int)Math.Floor(x/2.0);
            var vein=veins[DressingVariant(veinCell,y,veins.Length)];
            bool changed=false,pathTouched=false;
            for (int sy=0; sy<TilePixels; sy++) for (int sx=0; sx<TilePixels; sx++)
            {
                int i=sy*TilePixels+sx;
                double px=x+(sx+.5)/TilePixels, py=y+(sy+.5)/TilePixels;
                col color=grass[i];
                double glade=Math.Max(SoftOval(px,py,-18,-6,11,6,2.4),SoftOval(px,py,-12,7,12,7,2.9));
                double undergrowth=Math.Max(SoftOval(px,py,-23,4,5,9,2.2),SoftOval(px,py,-8,-16,8,4,2.2));
                color=Mix(color,meadow[i],glade*.62);
                color=Mix(color,shade[i],undergrowth*.67);
                color=AddRelief(color,grassDressing[i],Math.Max(glade,undergrowth)*.7);
                double home=SoftOval(px,py,-1,.2,5.4,3.6,.65);
                double cave=SoftOval(px,py,-18,-12.1,3.1,2.25,.55);
                double spring=SoftOval(px,py,14,-1.5,9,5.2,.8);
                double relic=SoftOval(px,py,18,-18,4,3,.6);
                double ridge=SoftOval(px,py,67,0,4.2,3.1,.8);
                double arrival=SoftOval(px,py,150,0,5.4,3.3,.7);
                color=Mix(color,AddRelief(courtyard[i],rockDressing[i],.45),Math.Max(home,cave));
                color=Mix(color,springStone[i],spring);
                color=Mix(color,ancientStone[i],Math.Max(relic,arrival));
                color=Mix(color,soil[i],ridge*.6);
                if (westBank)
                {
                    // Dark fern banks frame a lighter fork. Feather into the original meadow.
                    double grove=Math.Max(SoftOval(px,py,-43,8,19,6,4),SoftOval(px,py,-52,20,14,4,3));
                    color=Mix(color,AddRelief(shade[i],grassDressing[i],.7),grove*.84);
                }
                if (cutFace)
                {
                    // Exposed pale benches follow the copper strike; sparse talus breaks up the toe.
                    double strikeY=py+(px+36)*.27;
                    double rockShelf=SoftOval(px,strikeY,-36,43,24,10,4);
                    double band=(1+Math.Cos(strikeY*.95+Math.Sin(px*.23)*.7))*.5;
                    color=Mix(color,AddRelief(courtyard[i],rockDressing[i],.8),rockShelf*(.48+.24*band));
                    double tail=SoftOval(px,py,-25,55,13,6,3);
                    color=Mix(color,AddRelief(soil[i],soilDressing[i],.6),tail*.63);
                }
                if (southQuarry && py>16)
                {
                    double shale=SoftOval(px,py,-13,28,14,6,2.4);
                    double scree=SoftOval(px,py,1,22,16,8,2.0);
                    double bank=Math.Clamp((py-16)/2,0,1);
                    color=Mix(color,AddRelief(courtyard[i],rockDressing[i],.85),bank*Math.Max(shale*.76,scree*.51));
                }
                if (oreCell)
                {
                    double depth=DawnMap.CopperDepth(px,py,southQuarry,westTerraces);
                    color=Mix(color,copperStone[i],CopperCover(px,py,depth));
                    if(southQuarry && y>=11)
                    {
                        // An ore image spans two tiles with a continuous signed coordinate.
                        col mineral=vein[sy*64+(x-veinCell*2)*32+sx];
                        double mask=Math.Clamp(depth/1.9,0,1);
                        color=Mix(color,mineral,mask*mineral.A/255.0);
                    }
                }
                foreach(var patch in localPatches)color=patch.Paint(color,px,py);
                double pathCover=0, haulDistance=double.PositiveInfinity;
                foreach (var segment in nearby)
                {
                    double distance=SegmentDistance(px,py,segment);
                    double width=segment.Width+.055*Math.Sin(px*.46+py*.31);
                    pathCover=Math.Max(pathCover,Math.Clamp((width+.12-distance)/.24,0,1));
                    if (segment.HaulRoad) haulDistance=Math.Min(haulDistance,distance);
                }
                pathCover=PixelWeight(pathCover);
                if (pathCover>0)
                {
                    col tread=AddRelief(soil[i],soilDressing[i],.64);
                    if (haulDistance<1)
                    {
                        // The old cart ruts join continuously at bends. Soil relief
                        // and irregular wear keep them legible as ground, not rails.
                        double groove=haulDistance-.46-.035*Math.Sin(px*.73+py*.38);
                        double wear=.63+.28*Math.Sin(px*.39-py*.28);
                        double shadeBand=Math.Clamp(1-Math.Abs(groove)/.11,0,1);
                        double lip=Math.Clamp(1-Math.Abs(groove-.13)/.08,0,1);
                        tread=AddRelief(tread,lip*14-shadeBand*32,wear);
                    }
                    // Loose material shows through the haul road on real copper.
                    // Keep the trace of the deposit visible all the way across a crossing.
                    double groundCover=oreCell && haulDistance<1.25 ? .70 : 1;
                    color=Mix(color,tread,pathCover*groundCover);
                    pathTouched=true;
                }
                pixels[i]=color;
                changed |= color!=grass[i];
            }
            if (changed) tiles.Add(new(x,y,pathTouched,pixels));
            if (tiles.Count == tilesPerPage)
            {
                UploadAtlasPage(tiles);
                tiles.Clear();
            }
        }
        if (tiles.Count>0) UploadAtlasPage(tiles);
    }

    // Retire each page of CPU tile buffers before painting the next. Map area
    // can grow without growing a texture past 1088 px or retaining all pixels in RAM.
    private void UploadAtlasPage(List<PaintedTile> tiles)
    {
        int textureIndex = _textures.Count;
        const int stride=TilePixels+2;
        int columns=(int)Math.Ceiling(Math.Sqrt(tiles.Count));
        int rows=(tiles.Count+columns-1)/columns;
        int atlasWidth=columns*stride, atlasHeight=rows*stride;
        var atlasPixels=new col[atlasWidth*atlasHeight];
        var builders=new Dictionary<MeshKey,MeshBuilder>();
        for (int index=0; index<tiles.Count; index++)
        {
            var tile=tiles[index]; int ox=index%columns*stride+1,oy=index/columns*stride+1;
            for (int py=-1; py<=TilePixels; py++) for (int px=-1; px<=TilePixels; px++)
                atlasPixels[(oy+py)*atlasWidth+ox+px]=tile.Pixels[Math.Clamp(py,0,TilePixels-1)*TilePixels+Math.Clamp(px,0,TilePixels-1)];
            var key=new MeshKey((int)Math.Floor((double)tile.X/BucketSize),(int)Math.Floor((double)tile.Y/BucketSize),textureIndex,tile.Path);
            if (!builders.TryGetValue(key,out var builder)) builders.Add(key,builder=new());
            builder.Tile(tile.X,tile.Y,tile.Path?PathDepth:RegionDepth,
                new((float)ox/atlasWidth,(float)oy/atlasHeight),
                new((float)(ox+TilePixels)/atlasWidth,(float)(oy+TilePixels)/atlasHeight));
        }
        Texture2D atlas=new(GameStates.Global.Device,atlasWidth,atlasHeight,false,SurfaceFormat.Color){Name="DawnGroundComposition."+textureIndex};
        try { atlas.SetData(atlasPixels); _textures.Add(atlas); }
        catch { atlas.Dispose(); throw; }
        foreach (var pair in builders) _meshes.Add(new GroundMesh(pair.Key,pair.Value));
    }

    private static bool InteriorTile(int x, int y)
        => DawnMap.IsGround(x+.5,y+.5) && DawnMap.IsGround(x,y) && DawnMap.IsGround(x+1,y)
            && DawnMap.IsGround(x,y+1) && DawnMap.IsGround(x+1,y+1);

    private static PathSegment[] MakeSegments(GroundPoint[][] paths, GroundPoint[][] extra)
    {
        var result=new List<PathSegment>();
        for (int p=0; p<paths.Length; p++) for (int i=1; i<paths[p].Length; i++)
            result.Add(new(paths[p][i-1],paths[p][i],p is 3 or 4?.64:.75));
        for (int p=0; p<extra.Length; p++)
        {
            // The grove switchback continues from the loading turn to the deepest
            // western face. The eastern return and home shortcuts are footpaths.
            bool haulRoad=p is 1 or 3;
            for (int i=1; i<extra[p].Length; i++)
                result.Add(new(extra[p][i-1],extra[p][i],haulRoad ? 1.08 : .68,haulRoad));
        }
        return result.ToArray();
    }

    internal static double GuidePathDistance(double x,double y,bool westTerraces)
    {
        double result=double.PositiveInfinity;
        foreach (var segment in westTerraces ? TerraceSegments : OldSegments) result=Math.Min(result,SegmentDistance(x,y,segment));
        return result;
    }

    private static double SegmentDistance(double x,double y,PathSegment segment)
    {
        var a=segment.A; var b=segment.B; double dx=b.X-a.X,dy=b.Y-a.Y;
        double t=Math.Clamp(((x-a.X)*dx+(y-a.Y)*dy)/(dx*dx+dy*dy),0,1);
        double ox=x-a.X-t*dx,oy=y-a.Y-t*dy;
        return Math.Sqrt(ox*ox+oy*oy);
    }

    private static double OvalDistance(double x,double y,double cx,double cy,double rx,double ry)
        => (1-Math.Sqrt((x-cx)*(x-cx)/(rx*rx)+(y-cy)*(y-cy)/(ry*ry)))*Math.Min(rx,ry);

    private static double SoftOval(double x,double y,double cx,double cy,double rx,double ry,double feather)
    {
        double edge=OvalDistance(x,y,cx,cy,rx,ry)+.11*Math.Sin(x*.71+y*.29)*Math.Cos(y*.53);
        return PixelWeight(Math.Clamp((edge+feather*.5)/feather,0,1));
    }

    private static bool NearMeadow(double x,double y)
        => OvalDistance(x,y,-18,-6,11,6)>-2.2 || OvalDistance(x,y,-12,7,12,7)>-2.5
            || OvalDistance(x,y,-23,4,5,9)>-2 || OvalDistance(x,y,-8,-16,8,4)>-2;

    private static bool NearApron(double x,double y)
        => (DawnMap.HasSouthQuarry && y>16 && (OvalDistance(x,y,-13,28,14,6)>-1.5 || OvalDistance(x,y,1,22,16,8)>-1.5))
            || OvalDistance(x,y,-1,.2,5.4,3.6)>-1.5 || OvalDistance(x,y,-18,-12.1,3.1,2.25)>-1.5
            || OvalDistance(x,y,14,-1.5,9,5.2)>-1.5 || OvalDistance(x,y,18,-18,4,3)>-1.5
            || OvalDistance(x,y,67,0,4.2,3.1)>-1.5 || OvalDistance(x,y,150,0,5.4,3.3)>-1.5;

    private static double CopperCover(double x,double y,double edge)
    {
        double veins=(y>8?.58:.30)+.13*Math.Sin(x*1.1+Math.Sin(y*.51));
        // Only colour the real bed, but feather its interior far enough to avoid
        // a rectangular painted slab around the original south deposit.
        double feather=Math.Clamp(edge/2.1,0,1);
        feather=feather*feather*(3-2*feather);
        return PixelWeight(feather*veins);
    }

    private static double PixelWeight(double value) => Math.Round(value*6)/6;

    private static col[] Palette(col[] source,col target,double contrast)
    {
        double mean=0;
        foreach (col pixel in source) mean+=Luma(pixel);
        mean/=source.Length;
        var result=new col[source.Length];
        for (int i=0; i<source.Length; i++)
        {
            double relief=(Luma(source[i])-mean)*contrast;
            result[i]=Opaque(target.R+relief,target.G+relief,target.B+relief);
        }
        return result;
    }

    private static double Luma(col c) => c.R*.2126+c.G*.7152+c.B*.0722;

    private static col Opaque(double r,double g,double b)
        => new((byte)Math.Clamp(Math.Round(r),0,255),(byte)Math.Clamp(Math.Round(g),0,255),(byte)Math.Clamp(Math.Round(b),0,255),(byte)255);

    private static col Mix(col a,col b,double weight)
        => Opaque(a.R+(b.R-a.R)*weight,a.G+(b.G-a.G)*weight,a.B+(b.B-a.B)*weight);

    public override void Update(IFrameEventArgs args) { }

    // Actual drawing belongs before solid-shadow compositing, whose transparent quads
    // still write depth. The ordinary object pass deliberately submits no geometry.
    public override void Draw(IFrameEventArgs args) { }
    public void DrawGround(IFrameEventArgs args)
    {
        if (_disposed || _effect is null || _meshes.Count==0) return;
        var world=SceneData.SurfaceManager.World;
        int width=world.Size.Width,height=world.Size.Height;
        if (width<=0 || height<=0) return;
        Matrix inverse=Matrix.Invert(world.ViewTransform);
        vec2 p0=new vec2(0,0)*inverse, p1=new vec2(width,0)*inverse;
        vec2 p2=new vec2(width,height)*inverse, p3=new vec2(0,height)*inverse;
        float left=MathF.Min(MathF.Min(p0.X,p1.X),MathF.Min(p2.X,p3.X));
        float right=MathF.Max(MathF.Max(p0.X,p1.X),MathF.Max(p2.X,p3.X));
        float top=MathF.Min(MathF.Min(p0.Y,p1.Y),MathF.Min(p2.Y,p3.Y));
        float bottom=MathF.Max(MathF.Max(p0.Y,p1.Y),MathF.Max(p2.Y,p3.Y));
        if (!float.IsFinite(left) || !float.IsFinite(right) || !float.IsFinite(top) || !float.IsFinite(bottom)) return;

        GraphicsDevice device=GameStates.Global.Device;
        var blend=device.BlendState; var depth=device.DepthStencilState;
        var rasterizer=device.RasterizerState; var sampler=device.SamplerStates[0];
        var texture=device.Textures[0];
        try
        {
            // Do not use AuraSpriteBatch here: its deferred surface batch disables depth at End().
            device.BlendState=BlendState.Opaque;
            device.DepthStencilState=DepthStencilState.Default;
            device.RasterizerState=RasterizerState.CullNone;
            device.SamplerStates[0]=SamplerState.PointClamp;
            _effect.World=Matrix.Identity;
            _effect.View=world.ViewTransform; // camera has M33=-1, matching terrain's true depth convention
            _effect.Projection=Matrix.CreateOrthographicOffCenter(0,width,height,0,0,1);
            _effect.ApplyParameters(); _effect.ApplyEffect();
            foreach (var mesh in _meshes)
            {
                if (mesh.X>right || mesh.Right<left || mesh.Y>bottom || mesh.Bottom<top) continue;
                device.Textures[0]=_textures[mesh.Texture];
                // Use MonoGame's public user-primitive path, as the existing overlay renderer
                // does. Geometry arrays are cached; no per-frame meshes or private API access.
                device.DrawUserIndexedPrimitives<Vp3ct>(PrimitiveType.TriangleList,
                    mesh.Vertices,0,mesh.Vertices.Length,mesh.Indices,0,mesh.PrimitiveCount);
            }
        }
        finally
        {
            device.BlendState=blend; device.DepthStencilState=depth;
            device.RasterizerState=rasterizer; device.SamplerStates[0]=sampler;
            device.Textures[0]=texture;
        }
    }

    private void DisposeResources()
    {
        if (_disposed) return;
        _disposed=true;
        _meshes.Clear();
        foreach (var texture in _textures) texture.Dispose(); _textures.Clear();
        _effect=null;
    }
}

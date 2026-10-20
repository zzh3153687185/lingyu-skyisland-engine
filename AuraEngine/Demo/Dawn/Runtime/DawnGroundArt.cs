using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Scenes.Worlds;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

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

    private readonly List<Texture2D> _textures = new();
    private readonly List<GroundMesh> _meshes = new();
    private MatrixTransformShader? _effect;
    private bool _disposed;

    private readonly record struct GroundPoint(double X, double Y);
    private readonly record struct MeshKey(int X, int Y, int Texture, bool Path);

    // Visual guides only. All physics and mining still use DawnMap and DawnSession.
    private static readonly GroundPoint[][] Paths =
    {
        new GroundPoint[] { new(-18,-12), new(-14,-9), new(-9,-5), new(-4,-1), new(0,0) },
        new GroundPoint[] { new(0,0), new(4,-1), new(8,-3), new(11,-3) },
        new GroundPoint[] { new(11,-3), new(16,-1), new(22,0), new(27,0) },
        new GroundPoint[] { new(11,-3), new(12,-8), new(15,-13), new(18,-18) },
        new GroundPoint[] { new(0,0), new(-1,6), new(1,11), new(3,15) },
        new GroundPoint[] { new(60,0), new(63,1), new(67,0), new(73,-1) },
        new GroundPoint[] { new(145,1), new(150,0), new(156,-2) }
    };

    private sealed class MeshBuilder
    {
        public readonly List<Vp3ct> Vertices = new();
        public readonly List<int> Indices = new();

        public void Tile(int x, int y, float depth, col tint)
        {
            int i = Vertices.Count;
            // This is an owned, cropped 32px texture, not an atlas subrectangle. Full UVs
            // preserve integer pixel density; PointClamp cannot bleed into a source border.
            const float lo = 0, hi = 1;
            Vertices.Add(new(new(x,y,depth),tint,new(lo,lo)));
            Vertices.Add(new(new(x+1,y,depth),tint,new(hi,lo)));
            Vertices.Add(new(new(x+1,y+1,depth),tint,new(hi,hi)));
            Vertices.Add(new(new(x,y+1,depth),tint,new(lo,hi)));
            Indices.Add(i); Indices.Add(i+1); Indices.Add(i+2);
            Indices.Add(i); Indices.Add(i+2); Indices.Add(i+3);
        }
    }

    private sealed class GroundMesh
    {
        public readonly int X, Y, Texture, PrimitiveCount;
        public readonly Vp3ct[] Vertices;
        public readonly int[] Indices;

        public GroundMesh(MeshKey key, MeshBuilder builder)
        {
            X = key.X * BucketSize; Y = key.Y * BucketSize; Texture = key.Texture;
            PrimitiveCount = builder.Indices.Count / 3;
            Vertices = builder.Vertices.ToArray();
            Indices = builder.Indices.ToArray();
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
            _textures.Add(CopyOpaqueTile(Textures.BlockGrass,null,"DawnGroundGrass"));
            _textures.Add(CopyOpaqueTile(Textures.BlockSand,_textures[0],"DawnGroundSand"));
            _textures.Add(CopyOpaqueTile(Textures.BlockSandstone,_textures[0],"DawnGroundStone"));
            BuildMeshes();
        }
        catch { DisposeResources(); throw; }
    }

    private static Texture2D CopyOpaqueTile(SpriteSet sprite, Texture2D? background, string name)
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
        var below = new col[TilePixels*TilePixels];
        if (background is not null) background.GetData(below);
        else Array.Fill(below,new col(96,117,64));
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
        Texture2D result = new(GameStates.Global.Device,TilePixels,TilePixels,false,SurfaceFormat.Color) { Name=name };
        try { result.SetData(pixels); return result; }
        catch { result.Dispose(); throw; }
    }

    private void BuildMeshes()
    {
        var builders = new Dictionary<MeshKey,MeshBuilder>();
        void Add(int x, int y, int texture, bool path, col tint)
        {
            var key = new MeshKey((int)Math.Floor((double)x/BucketSize),(int)Math.Floor((double)y/BucketSize),texture,path);
            if (!builders.TryGetValue(key,out var builder)) builders.Add(key,builder=new());
            builder.Tile(x,y,path?PathDepth:RegionDepth,tint);
        }

        // Finite bounds enclose all three dawn-0.1 islands; no terrain or save is generated here.
        for (int y=-30; y<30; y++) for (int x=-40; x<170; x++)
        {
            if (!InteriorTile(x,y)) continue;
            double px=x+.5, py=y+.5;
            uint h=Hash(x,y);
            bool copper=DawnMap.CopperDeposit(x,y);
            bool home=Oval(px,py,-1,0,5.5,3.8,h);
            bool spring=Oval(px,py,11,-3,6.2,4.6,h);
            bool cave=Oval(px,py,-18,-12,3.4,2.5,h);
            bool relic=Oval(px,py,18,-18,4,3.1,h);
            bool ridge=Oval(px,py,67,0,4.4,3.2,h);
            bool arrival=Oval(px,py,150,0,5.5,3.2,h);
            int variation=(int)(h%13)-6;
            if (copper)
                Add(x,y,2,false,Tint(202+variation,158+variation,108+variation));
            else if (spring)
                Add(x,y,2,false,Tint(166+variation,193+variation,176+variation));
            else if (home || cave || relic || ridge || arrival)
                Add(x,y,2,false,Tint(188+variation,183+variation,159+variation));
            else if (Hash((int)Math.Floor(x/3d),(int)Math.Floor(y/3d))%11==0 && h%5!=0)
                Add(x,y,0,false,Tint(221+variation,238+variation,211+variation));

            double width=.83+(h%7)*.055;
            if (PathDistance(px,py)<width)
                Add(x,y,1,true,Tint(194+variation,178+variation,139+variation));
        }
        foreach (var pair in builders)
            _meshes.Add(new GroundMesh(pair.Key,pair.Value));
    }

    private static bool InteriorTile(int x, int y)
        => DawnMap.IsGround(x+.5,y+.5) && DawnMap.IsGround(x,y) && DawnMap.IsGround(x+1,y)
            && DawnMap.IsGround(x,y+1) && DawnMap.IsGround(x+1,y+1);

    private static bool Oval(double x, double y, double cx, double cy, double rx, double ry, uint hash)
        => (x-cx)*(x-cx)/(rx*rx)+(y-cy)*(y-cy)/(ry*ry) < .90+(hash%7)*.025;

    private static double PathDistance(double x, double y)
    {
        double best=double.PositiveInfinity;
        foreach (var path in Paths) for (int i=1; i<path.Length; i++)
        {
            var a=path[i-1]; var b=path[i]; double dx=b.X-a.X,dy=b.Y-a.Y;
            double t=Math.Clamp(((x-a.X)*dx+(y-a.Y)*dy)/(dx*dx+dy*dy),0,1);
            double ox=x-a.X-t*dx, oy=y-a.Y-t*dy;
            best=Math.Min(best,Math.Sqrt(ox*ox+oy*oy));
        }
        return best;
    }

    private static uint Hash(int x, int y)
    {
        unchecked
        {
            uint h=(uint)x*374761393u+(uint)y*668265263u+73091u;
            h=(h^(h>>13))*1274126177u; return h^(h>>16);
        }
    }

    private static col Tint(int r,int g,int b)
        => new((byte)Math.Clamp(r,0,255),(byte)Math.Clamp(g,0,255),(byte)Math.Clamp(b,0,255),(byte)255);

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
                if (mesh.X>right || mesh.X+BucketSize<left || mesh.Y>bottom || mesh.Y+BucketSize<top) continue;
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

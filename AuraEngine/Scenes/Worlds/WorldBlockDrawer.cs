using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Physics;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldBlockDrawer : GameEntity<WorldSceneData>, IVisibleAreaProvider, IWorldBlockDrawer
    {
        public IAtlasManager BlockAtlasManager => this._blockAtlasManager;

        private AtlasManager _blockAtlasManager = null!;
        private AtlasDrawer _blockAtlasDrawer = null!;
        private VisibleChunkManager _visibleChunkManager = null!;
        private VisibleChunkDrawer _visibleChunkDrawer = null!;
        private RenderGroupManager _blockRenderGroupManager = null!;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);

            this._blockAtlasManager = new AtlasManager();
            // first to update atlas
            this.AddInstance(this._blockAtlasManager);

            this._blockRenderGroupManager = new RenderGroupManager(this);
            // then update render groups
            this.AddInstance(this._blockRenderGroupManager);

            this._visibleChunkManager = new VisibleChunkManager(this, this._blockRenderGroupManager);
            // then update visible chunks using the render groups
            this.AddInstance(this._visibleChunkManager);

            this._blockAtlasDrawer = new(this._blockAtlasManager) { Surface = this.SceneData.SurfaceManager.BlockAtlas };
            // in draw stage we first update atlas
            this.AddInstance(this._blockAtlasDrawer);

            this._visibleChunkDrawer = new(this) { Surface = this.SceneData.SurfaceManager.World };
            // finally draw visible chunks
            this.AddInstance(this._visibleChunkDrawer);
        }

        private recti _visCache;
        private rect _visCacheF;
        private bool _visDirty = true;
        private readonly vec2[] _visibleVertices = new vec2[4];
        private readonly vec2[] _vertexDirections = [new(-1, -1), new(1, -1), new(1, 1), new(1, -1)];

        public recti VisibleArea()
        {
            if (!this._visDirty) return this._visCache;
            var cam = this.SceneData.Camera;
            vec2 camLoc = cam.Centre;
            vec2[] vertices = this._visibleVertices;
            vec2[] dirs = this._vertexDirections;
            vec2 reach = this.Surface.XY(0.5f, 0.5f);
            Matrix invTransform = Matrix.Invert(this.SceneData.Camera.ViewTransform);
            int top = int.MaxValue, bottom = int.MinValue, left = int.MaxValue, right = int.MinValue;
            float topF = float.MaxValue, bottomF = float.MinValue, leftF = float.MaxValue, rightF = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                vertices[i] = (dirs[i] * reach * invTransform).Translation.XY;
                top = Math.Min(top, (int)vertices[i].Y - 1);
                bottom = Math.Max(bottom, (int)vertices[i].Y + 2);
                left = Math.Min(left, (int)vertices[i].X - 1);
                right = Math.Max(right, (int)vertices[i].X + 2);
                topF = MathF.Min(topF, vertices[i].Y - 1);
                bottomF = MathF.Max(bottomF, vertices[i].Y + 2);
                leftF = MathF.Min(leftF, vertices[i].X - 1);
                rightF = MathF.Max(rightF, vertices[i].X + 2);
            }
            this._visDirty = false;
            this._visCacheF = new(leftF, topF, rightF - leftF, bottomF - topF);
            return this._visCache = new(left, top, right - left, bottom - top);
        }
        public rect VisibleAreaF()
        {
            if (!this._visDirty)
                this.VisibleArea();
            return this._visCacheF;
        }

        public override void Draw(IFrameEventArgs args)
        {
            this._visDirty = true;
            int left, right, top, bottom;
            recti viewport = this.VisibleArea();
            left = viewport.Left; right = viewport.Right; top = viewport.Top; bottom = viewport.Bottom;

            int sleft = left >> BlockChunk.CHUNK_SIZE_BIT, sright = right >> BlockChunk.CHUNK_SIZE_BIT,
                ttop = top >> BlockChunk.CHUNK_SIZE_BIT, tbottom = bottom >> BlockChunk.CHUNK_SIZE_BIT;

            if (this._drawBlockInfo)
                for (int x = left; x <= right; x++)
                {
                    for (int y = top; y <= bottom; y++)
                    {
                        {
                            var area = new rect(x, y, 1f, 1f);
                            // spb.Draw(Textures.PixUnit, area, null, col.Silver * ((s + t & 1) * 0.25f + 0.25f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.0f);
                            for (int i = 0; i < 4; i++)
                            {
                                DrawingUtil.DrawLine(area[i], area[i + 1], 0.05f, col.White, 0.15f, Textures.PixUnit);
                            }
                        }
                    }
                }
            var spb = GameStates.Global.SpriteBatch;
            if (this._drawChunkInfo)
                for (int s = sleft; s <= sright; s++)
                {
                    for (int t = ttop; t <= tbottom; t++)
                    {
                        rect area = new(s << BlockChunk.CHUNK_SIZE_BIT, t << BlockChunk.CHUNK_SIZE_BIT, BlockChunk.CHUNK_SIZE, BlockChunk.CHUNK_SIZE);
                        // spb.Draw(Textures.PixUnit, area, null, col.Silver * ((s + t & 1) * 0.25f + 0.25f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.0f);
                        for (int i = 0; i < 4; i++)
                        {
                            DrawingUtil.DrawLine(area[i], area[i + 1], 0.1f, col.Red, 0.5f, Textures.PixUnit);
                        }
                        var centre = area.Centre;
                        string text = $"({s}, {t})";
                        spb.DrawString(Fonts.Unifont, text, centre, col.Gold, 0.0f, Fonts.Unifont.MeasureString(text) * 0.5f, 0.25f, SpriteEffects.None, 0.1f, null);
                    }
                }
        }

        private bool _drawBlockInfo = false;
        private bool _drawChunkInfo = false;

        public override void Update(IFrameEventArgs args)
        {
            this._visDirty = true;
            if (GameStates.KeyInput.OnPress(Keys.B) && GameStates.KeyInput.Hold(Keys.LeftControl))
            {
                this._drawChunkInfo ^= true;
            }
            if (GameStates.KeyInput.OnPress(Keys.L) && GameStates.KeyInput.Hold(Keys.LeftControl))
            {
                this._drawBlockInfo ^= true;
            }
        }

        public GroupRenderStepManager GetStepManager<TStep>() where TStep : IRenderGroupStep
        {
            return this._blockRenderGroupManager.GetStepManager<TStep>();
        }

        public void AcceptMomentum(MomentumDistribution momentum)
        {
            this._blockRenderGroupManager.AcceptMomentum(momentum);
        }
    }
}

using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Profile;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System.Threading.Tasks;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class PlayerController(string playerName) : GameEntity<IWorldSceneData>, IPlayerController, IWorldController
    { 
        private readonly string _playerName = playerName;
        public IWorldEntity<IPlayerEntityData> Entity { get; private set; } = null!;

        UICollection _uiCollection = new();
        public UICollection ControlCollection => _uiCollection;

        private Task? _uiSetupTask;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);

            this.Entity = this.SceneData.SyncInteractManager.EntityBuffer.GetPlayer(new() { Name = GlobalProfile.Instance.PlayerName ?? string.Empty });
            this.AddInstance(this._uiCollection);

            this._mouseHandler = new(this) { Surface = this.SceneData.SurfaceManager.WorldUI };
            this.AddInstance(this._mouseHandler);

            this._overlayHighlight = new() { Surface = this.SceneData.SurfaceManager.World };
            this.AddInstance(this._overlayHighlight);

            this._uiSetupTask = this.SetupUIAsync();
        }

        public PlayerInventoryView? InventoryView => _playerInventoryView;

        private PlayerInventoryView? _playerInventoryView;
        private MouseHandler? _mouseHandler;
        private OverlayHighlight? _overlayHighlight;

        IWorldMouseHandler IPlayerController.MouseHandler => _mouseHandler ?? throw new NotInitializeException();

        private async Task SetupUIAsync()
        {
            var cbuf = this.SceneData.SyncInteractManager.ContainerBuffer;
            var surfaces = this.SceneData.SurfaceManager;

            this._uiCollection.AddInstance(
                this._playerInventoryView = new PlayerInventoryView(this.Entity) 
                { 
                    Surface = surfaces.WorldUI 
                }
            );
        }

        public override void Draw(IFrameEventArgs args)
        {
            var data = Entity.Data;
            if (data.UITexture == null) return;
            var spb = GameStates.Global.SpriteBatch;
        }

        private void UpdateUI(IFrameEventArgs args)
        {
            var surf = this.SceneData.SurfaceManager.WorldUI;
            var player = this._playerInventoryView!;
            int count = PlayerEntityTemplate.PlayerInventory.REAL_SLOT_COUNT;
            vec2 size1 = player.SlotSize * new vec2(count, 1) + new vec2(9, 0) * (count - 1);
            player.Area = new(
                new vec2(surf.Size.Width * 0.5f, surf.Size.Height - 15f) - size1 * new vec2(0.5f, 1.0f),
                size1
            );
        }

        public override void Update(IFrameEventArgs args)
        {
            if (this._uiSetupTask is not null && this._uiSetupTask.IsCompleted) this.UpdateUI(args);
            if (this.SceneData.PlayState.EnabledController != this) return;

            float speed = 1.0f;
            if (GameStates.KeyInput.Hold(Keys.Right))
            {
                this.Entity.Data.Location += vec2.UnitX * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.Hold(Keys.Left))
            {
                this.Entity.Data.Location -= vec2.UnitX * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.Hold(Keys.Down))
            {
                this.Entity.Data.Location += vec2.UnitY * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.Hold(Keys.Up))
            {
                this.Entity.Data.Location -= vec2.UnitY * speed * args.TimeElapsed;
            }
        }

        public IWorldController? NextStateController(IFrameEventArgs args)
        {
            if (GameStates.KeyInput.OnPress(Keys.Escape))
            {
                return this.SceneData.EscapeMenuController;
            }
            return null;
        }

        private class OverlayHighlight : GameEntity<IWorldSceneData>
        {
            BrimHighlightShader _shader = null!;
            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                _shader = this.SceneData.ShaderManager.Create<BrimHighlightShader>();
            }

            public override void Draw(IFrameEventArgs args)
            {
                var mouseHandler = this.SceneData.PlayerController.MouseHandler;
                rect area = new(vec2.Floor(mouseHandler.WorldPosition), vec2.One);
                vec2i chkLoc = vec2.Floor(mouseHandler.WorldPosition) / BlockChunk.CHUNK_SIZE;
                BlockChunk? chk = this.SceneData.SyncInteractManager.ChunkBuffer.GetChunkAt(chkLoc);
                if (chk == null) return;
                CellData blk = chk[chkLoc];
                var spb = GameStates.Global.SpriteBatch;
                if (blk.Overlay == BlockTemplate.AIR_ID)
                {
                    // highlight the terrain by adding a semi-transparent white block
                    spb.Draw(Textures.PixUnit, area, col.White * 0.15f);
                    
                    for(int i = 0; i < 4; i++)
                    {
                        DrawingUtil.DrawLine(area[i], area[i + 1], 0.04f, new col(0.1f, 0.1f, 0.1f), -0.01f, Textures.PixUnit, 0.0f);
                    }
                }
                else
                {
                    var template = this.SceneData.SyncInteractManager.IdTable.TryGetBlock(blk.Overlay);
                    if (template == null) return;
                    var atlasMng = this.SceneData.BlockDrawer.BlockAtlasManager;
                    IDType atlasIdx = atlasMng.TryGetIndex(blk.Overlay);
                    if (atlasIdx == 0) return;
                    var atlasSurf = this.SceneData.SurfaceManager.BlockAtlas;
                    if (atlasSurf.RenderTarget is not Texture2D texture) return;
                    rect atlasSrc = atlasSurf.Read(atlasIdx);
                    vec2 offset = template.Config.GetOffset((vec2i)mouseHandler.WorldPosition);
                    // use shader to highlight the overlay
                    spb.Draw(
                        texture, offset + area, atlasSrc, 
                        col.White, 0.0f, vec2.Zero, vec2.One, 
                        SpriteEffects.None, 0.0f, _shader
                    );
                }
            }

            public override void Update(IFrameEventArgs args)
            {

            }
        }
    }
}

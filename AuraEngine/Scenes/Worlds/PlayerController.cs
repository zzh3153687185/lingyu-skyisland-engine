using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Profile;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;
using AuraEngine.Sandbox.Items;
using Microsoft.Xna.Framework.Input;
using System.Threading.Tasks;
using static System.Runtime.InteropServices.JavaScript.JSType;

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
            this.Entity.Data.SetHandSlot(this.SceneData.SyncInteractManager.ContainerBuffer, 0); 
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
        private SynthesisOverlay? _synthesisOverlay;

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

            this._uiCollection.AddInstance(
                this._synthesisOverlay = new SynthesisOverlay(this.Entity)
                {
                    Surface = surfaces.WorldUI
                }
            );
        }

        public override void Draw(IFrameEventArgs args)
        {
            var data = Entity.Data.UIData;
            if (data.UITexture is null) return;
            var spb = GameStates.Global.SpriteBatch;
        }

        private void UpdateUI(IFrameEventArgs args)
        {
            var surf = this.SceneData.SurfaceManager.WorldUI;
            var playerInventory = this._playerInventoryView!;
            int count = PlayerEntityTemplate.PlayerInventory.REAL_SLOT_COUNT;
            vec2 size1 = playerInventory.SlotSize * new vec2(count, 1) + new vec2(9, 0) * (count - 1);

            // Calculate inventory position - slide DOWN out of screen when synthesis is visible
            float slideOffset = 0f;
            if (this._synthesisOverlay != null)
            {
                // Use slide progress to smoothly animate inventory down
                // When synthesis is fully visible, inventory should be completely off screen
                float inventoryHeight = size1.Y + 30f; // slot height + margins
                slideOffset = inventoryHeight * this._synthesisOverlay.SlideProgress;
            }

            playerInventory.Area = new(
                new vec2(surf.Size.Width * 0.5f, surf.Size.Height - 15f + slideOffset) - size1 * new vec2(0.5f, 1.0f),
                size1
            );
            for (int i = 0; i < 9; i++)
            {
                playerInventory.SetSlotDisplay(
                    i,
                    i == HandSlotId ? SlotDisplayState.Highlight : SlotDisplayState.Normal
                );
            }
        }
        private static KeyIdentity[] _switchItemKeys = [
            KeyIdentity.ItemBar1,
            KeyIdentity.ItemBar2,
            KeyIdentity.ItemBar3,
            KeyIdentity.ItemBar4,
            KeyIdentity.ItemBar5,
            KeyIdentity.ItemBar6,
            KeyIdentity.ItemBar7,
            KeyIdentity.ItemBar8,
            KeyIdentity.ItemBar9,
        ];   

        public int HandSlotId { get; private set; } = 0;

        public override void Update(IFrameEventArgs args)
        {
            if (this._uiSetupTask is not null && this._uiSetupTask.IsCompleted) this.UpdateUI(args);
            if (this.SceneData.PlayState.EnabledController != this) return;

            var playerInventory = this._playerInventoryView!;

            float speed = 0.04f;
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
            for (int i = 0; i < _switchItemKeys.Length; i++)
            {
                if (GameStates.KeyInput.OnPress(_switchItemKeys[i]))
                {
                    HandSlotId = i;
                    this.Entity.Data.SetHandSlot(this.SceneData.SyncInteractManager.ContainerBuffer, i); 
                }
            }
        }

        public IWorldController? NextStateController(IFrameEventArgs args)
        {
            if (GameStates.KeyInput.OnPress(Keys.Escape))
            {
                return this.SceneData.EscapeMenuController;
            }
            if (GameStates.KeyInput.OnPress(Keys.Enter))
            {
                // Toggle synthesis overlay
                if (this._synthesisOverlay != null)
                {
                    this._synthesisOverlay.IsVisible = !this._synthesisOverlay.IsVisible;
                }
            }
            return null;
        }
    }
}

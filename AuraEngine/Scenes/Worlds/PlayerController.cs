using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Profile;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Threading.Tasks;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class PlayerController(string playerName) : GameEntity<IWorldSceneData>, IPlayerController, IWorldController
    {
        private readonly string _playerName = playerName;
        public IWorldEntity<IPlayerEntityData> Entity { get; private set; } = null!;

        private readonly UICollection _uiCollection = new();
        public UICollection ControlCollection => this._uiCollection;

        private Task? _uiSetupTask;

        public class HandItemVisualizer : GameEntity<IWorldSceneData>
        {
            private vec2 _centre;
            bool _visible = false;

            public override void Draw(IFrameEventArgs args)
            {
                if (!_visible) return;
                var spb = GameStates.Global.SpriteBatch;
                var player = this.SceneData.PlayerController;
                var dat = player.Entity.Data;
                var itemId = dat.HandSlotItemId;
                var item = this.SceneData.SyncInteractManager.IdTable.GetItem(itemId);
                var tex = item.ItemConfig.Icon;
                if (tex is null) return;
                float size = 0.4f * item.HoldDisplayConfig.Scale;
                spb.Draw(tex, new rect(this._centre + item.HoldDisplayConfig.Offset - vec2.One * size * 0.5f, vec2.One * size), null,
                        col.White, (item.HoldDisplayConfig.Rotation / 180f * MathF.PI) * (dat.MoveDirection switch { 0 => 1, 2 => -1, _ => 0}),
                        vec2.One * size * 0.5f, vec2.One, SpriteEffects.None, 0.0f
                    );
            }

            public override void Update(IFrameEventArgs args)
            {
                var player = this.SceneData.PlayerController;
                var dat = player.Entity.Data;

                if (dat.MoveDirection == 1)
                    this._centre = dat.Location + new vec2(0.3f, -0.63f - dat.JumpHeight);
                else if (dat.MoveDirection == 3)
                    this._centre = dat.Location + new vec2(-0.3f, -0.63f - dat.JumpHeight);
                else
                    this._centre = dat.Location + new vec2(0f, -0.55f - dat.JumpHeight);

                this._visible = dat.Status == PlayerEntityTemplate.PlayerStatus.Idle;
            }
        }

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

            this._handItemVisualizer = new() { Surface = this.SceneData.SurfaceManager.World };
            this.AddInstance(this._handItemVisualizer);

            this._uiSetupTask = this.SetupUIAsync();
        }

        public PlayerInventoryView? InventoryView => this._playerInventoryView;

        private PlayerInventoryView? _playerInventoryView;
        private HandItemVisualizer? _handItemVisualizer;
        private MouseHandler? _mouseHandler;
        private OverlayHighlight? _overlayHighlight;
        private SynthesisOverlay? _synthesisOverlay;

        IWorldMouseHandler IPlayerController.MouseHandler => this._mouseHandler ?? throw new NotInitializeException();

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
            var data = this.Entity.Data.UIData;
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
                    i == this.HandSlotId ? SlotDisplayState.Highlight : SlotDisplayState.Normal
                );
            }
        }
        private static readonly KeyIdentity[] _switchItemKeys = [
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

            var settings = GlobalSettings.Instance;
            float speed = 0.04f;
            if (GameStates.KeyInput.Hold(settings.MoveRightKey) || GameStates.KeyInput.Hold(Keys.Right))
            {
                this.Entity.Data.Location += vec2.UnitX * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.Hold(settings.MoveLeftKey) || GameStates.KeyInput.Hold(Keys.Left))
            {
                this.Entity.Data.Location -= vec2.UnitX * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.Hold(settings.MoveDownKey) || GameStates.KeyInput.Hold(Keys.Down))
            {
                this.Entity.Data.Location += vec2.UnitY * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.Hold(settings.MoveUpKey) || GameStates.KeyInput.Hold(Keys.Up))
            {
                this.Entity.Data.Location -= vec2.UnitY * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.OnPress(settings.JumpKey) || GameStates.KeyInput.OnPress(KeyIdentity.Jump))
            {
                this.Entity.Data.TriggerJump();
            }
            for (int i = 0; i < _switchItemKeys.Length; i++)
            {
                if (GameStates.KeyInput.OnPress(_switchItemKeys[i]))
                {
                    this.HandSlotId = i;
                }
            }
            int clickedSlot = playerInventory.GetClickedSlotIndex();
            if (clickedSlot >= 0 && clickedSlot < PlayerEntityTemplate.PlayerInventory.REAL_SLOT_COUNT)
            {
                this.HandSlotId = clickedSlot;
            }
            this.Entity.Data.SetHandSlot(this.SceneData.SyncInteractManager.ContainerBuffer, this.HandSlotId);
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

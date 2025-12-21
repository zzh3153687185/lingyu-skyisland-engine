using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Physics;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class PlayerController
    {
        private class MouseHandler(IPlayerController controller) : GameEntity<IWorldSceneData>
        {
            private enum MouseState
            {
                OnWorld = 0,
                OnEntity = 1,
                OnUI = 2,
                CatchingItem = 3
            }

            private readonly IPlayerController _controller = controller;
            private ItemRegistery _handItem = ItemRegistery.None;
            private MouseState _mouseState = MouseState.OnWorld;

            public vec2 WorldPosition { get; private set; }

            public override void Draw(IFrameEventArgs args)
            {
            }

            private void CalcMouseState()
            {
                this._mouseState = MouseState.OnWorld;

                if (this._controller.InventoryView is PlayerInventoryView view)
                {
                    if (view.ExtraSlot != null)
                    {
                        ItemRegistery item = view.ExtraSlot.Stored;
                        if (item != ItemRegistery.None)
                        {
                            this._handItem = item;
                            this._mouseState = MouseState.CatchingItem;
                            return;
                        }
                    }
                    this._handItem = view.HandSlot?.Stored ?? ItemRegistery.None; 
                }

                if(this._controller.ControlCollection.MouseOnTarget != null)
                {
                    this._mouseState = MouseState.OnUI;
                }
            }

            private void TriggerLeftClick()
            {
                if(this._mouseState == MouseState.OnEntity)
                {
                    throw new NotImplementedException();
                }
                if (this._mouseState != MouseState.OnWorld) 
                    return;

                vec2i clkLoc = (vec2i)this.WorldPosition;
                ItemRegistery item = _handItem;
                var idt = this.SceneData.SyncInteractManager.IdTable;
                ItemConfig? config = idt.TryGetItem(item.ItemId)?.ItemConfig;
                BlockLeftClickBehave behave = 
                    config?.BlockLeftClick ?? 
                    BlockLeftClickBehave.None;

                if(behave == BlockLeftClickBehave.None)
                {
                    this.SceneData.BlockDrawer.AcceptMomentum(
                        new DownwardMomentum(this.WorldPosition, config?.Mass ?? 0.5f, 0.3f)
                  //      new DownwardMomentum(this.WorldPosition, 2.1f, 0.3f)
                    );
                }
            }

            public override void Update(IFrameEventArgs args)
            {
                if (this.SceneData.PlayState.EnabledController != this._controller) return;

                vec2 loc = MouseSystem.RawPosition;
                vec2 uv = loc - vec2.One * 0.5f * GameStates.Global.Window.Size;
                Matrix mat = this.SceneData.Camera.ViewTransform;
                vec2 g = uv * Matrix.Invert(mat);
                this.WorldPosition = g;

                this.CalcMouseState();

                if (MouseSystem.IsLeftClick())
                {
                    this.TriggerLeftClick();
                }
            }
        }
    }
}

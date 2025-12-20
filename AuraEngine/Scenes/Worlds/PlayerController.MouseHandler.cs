using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;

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
                    if (view.HandSlot != null)
                    {
                        ItemRegistery item = view.HandSlot.Stored;
                        this._handItem = item;
                    }
                }
            }

            public override void Update(IFrameEventArgs args)
            {
                vec2 loc = MouseSystem.RawPosition;
                vec2 uv = loc / GameStates.Global.Window.Size;
                uv -= vec2.One * 0.5f;
                Matrix mat = this.SceneData.Camera.ViewTransform;
                vec2 g = (uv * Matrix.Invert(mat)).Translation.XY;
                this.WorldPosition = g;

                this.CalcMouseState();
            }
        }
    }
}

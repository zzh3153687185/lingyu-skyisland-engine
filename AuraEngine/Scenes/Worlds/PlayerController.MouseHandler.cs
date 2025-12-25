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
        private class MouseHandler(IPlayerController controller) : GameEntity<IWorldSceneData>, IWorldMouseHandler
        {
            private readonly IPlayerController _controller = controller;
            private ItemRegistery _handItem = ItemRegistery.None;
            private WorldMouseState _mouseState = WorldMouseState.OnBlock;
            public WorldMouseState MouseState => this._mouseState;

            public vec2 WorldPosition { get; private set; }
            public vec2i ChunkCoord { get; set; }
            public vec2i LocalCoord { get; set; }

            public override void Draw(IFrameEventArgs args)
            {
            }

            private void CalcMouseState()
            {
                this._mouseState = WorldMouseState.OnBlock;

                if (this._controller.InventoryView is PlayerInventoryView view)
                {
                    if (view.ExtraSlot != null)
                    {
                        ItemRegistery item = view.ExtraSlot.Stored;
                        if (item != ItemRegistery.None)
                        {
                            this._handItem = item;
                            this._mouseState = WorldMouseState.CatchingItem;
                            return;
                        }
                    }
                    this._handItem = view.HandSlot?.Stored ?? ItemRegistery.None;
                }

                if (this._controller.ControlCollection.MouseOnTarget != null)
                {
                    this._mouseState = WorldMouseState.OnUI;
                }
            }

            private void TriggerLeftClick()
            {
                if (this._mouseState == WorldMouseState.OnEntity)
                {
                    throw new NotImplementedException();
                }
                if (this._mouseState != WorldMouseState.OnBlock)
                    return;
                 
                ItemRegistery item = this._handItem;
                var idt = this.SceneData.SyncInteractManager.IdTable;
                ItemConfig? itemConfig = idt.TryGetItem(item.ItemId)?.ItemConfig;
                BlockLeftClickBehave behave =
                    itemConfig?.BlockLeftClick ??
                    BlockLeftClickBehave.None;

                if (behave == BlockLeftClickBehave.None)
                {
                    this.SceneData.BlockDrawer.AcceptMomentum(
                        new DownwardMomentum(this.WorldPosition, itemConfig?.Mass ?? 0.5f, 0.3f)
                    //      new DownwardMomentum(this.WorldPosition, 2.1f, 0.3f)
                    );
                }
                else if(behave == BlockLeftClickBehave.Dig)
                {
                    this.SceneData.BlockDrawer.AcceptMomentum(
                        new DownwardMomentum(this.WorldPosition, itemConfig?.Mass ?? 0.5f, 0.3f)
                    //      new DownwardMomentum(this.WorldPosition, 2.1f, 0.3f)
                    );
                    var player = this.SceneData.PlayerController.Entity;
                    this.SceneData.SyncInteractManager.InitiativeInteracter.Dig(player, vec2.Floor(this.WorldPosition));
                }
            }

            public override void Update(IFrameEventArgs args)
            {
                if (this.SceneData.PlayState.EnabledController != this._controller) return;

                this.CalcMouseLocation();

                this.CalcMouseState();

                if (this._mouseState == WorldMouseState.OnBlock)
                {
                    this.LeftClickValidity = this.ValidateBlockLeftInteract();
                }

                if (MouseSystem.IsLeftClick())
                {
                    this.TriggerLeftClick();
                }
            }

            public InteractValidityState LeftClickValidity { get; private set; }

            private InteractValidityState ValidateBlockLeftInteract()
            {
                IReadonlyBlockChunk? chk = this.SceneData.SyncInteractManager.ChunkBuffer.GetChunkAt(this.ChunkCoord);
                if (chk == null) return InteractValidityState.Unknown;

                ItemRegistery hand = this._handItem;
                ItemTemplate? item = this.SceneData.SyncInteractManager.IdTable.TryGetItem(hand.ItemId);
                if (item == null) return InteractValidityState.Unknown; 

                CellData blk = chk[this.LocalCoord]; 
                return item.LeftInteractState(this.SceneData.SyncInteractManager.IdTable, blk);
            }

            private void CalcMouseLocation()
            {
                vec2 loc = MouseSystem.RawPosition;
                vec2 uv = loc - vec2.One * 0.5f * GameStates.Global.Window.Size;
                Matrix mat = this.SceneData.Camera.ViewTransform;
                vec2 g = uv * Matrix.Invert(mat);
                this.WorldPosition = g;
                vec2i chkCoord = vec2.Floor(this.WorldPosition / BlockChunk.CHUNK_SIZE);
                vec2i localCoord = vec2.Floor(this.WorldPosition) - chkCoord * BlockChunk.CHUNK_SIZE;
                this.ChunkCoord = chkCoord;
                this.LocalCoord = localCoord;
            }
        }
    }
}

using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Sandbox.Slots;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox.Entities;

public sealed class PlayerEntityTemplate : InitiativeEntityTemplate
{
    public enum PlayerStatus
    {
        Idle = 0,
        Walk = 1,
        DiggingPrepare = 2,
        Digging = 3,
        Jump = 4
    }
    private sealed class PlayerEntityData : InitiativeEntityData, IPlayerEntityData
    {
        [JsonIgnore]
        public vec2 OldLocation { get; set; }
        [JsonIgnore]
        public int MoveDirection { get; set; }
        [JsonIgnore]
        public float MoveFrame { get; set; } = 0;
        [JsonIgnore]
        public PlayerStatus Status { get; set; } = PlayerStatus.Idle;
        [JsonIgnore]
        public float JumpHeight { get; set; } = 0f;
        [JsonIgnore]
        public float VerticalVelocity { get; set; } = 0f;
        [JsonIgnore]
        public bool IsJumping => this.JumpHeight > 0f || this.VerticalVelocity > 0f;
        [JsonIgnore]
        public float DiggingCountdown { get; set; }
        [JsonIgnore]
        public vec2 SpellTarget { get; set; }

        public int InventoryId { get; set; }
        public int EquipmentId { get; set; }
        public IDType HandSlotItemId { get; set; } 
        public PlayerGamemode Gamemode { get; set; }

        public PlayerEntityData() { }

        public PlayerEntityData(World world)
        {
            this.InventoryId = world.DataBuffers.Container.Create<PlayerInventory>();
            this.EquipmentId = world.DataBuffers.Container.Create<PlayerEquipments>();
        }
         
        public vec2 SpellAnimationSource(vec2 tar)
        {
            if (this.MoveDirection == 1)
                return Location + new vec2(tar.X > this.Location.X ? 0.3f : -0.3f, -0.63f);
            else if(this.MoveDirection == 3)
                return Location + new vec2(tar.X > this.Location.X ? 0.3f : -0.3f, -0.63f);
            return Location + new vec2(0, -0.63f);
        }

        public DigActionResult DigAt(vec2 tar)
        {
            if(DiggingCountdown > 0)
            {
                return new DigActionResult
                {
                    Success = false,
                    Intensity = 0,
                    DelayFr = 0,
                    ErrorInfo = GameContentLocalization.SpellCastFailWaitCooldown
                };
            }
            vec2 src = this.Location;
            vec2 dst = vec2.Floor(tar) + vec2.One * 0.5f;
            if((src - dst).Length() > 4.0f)
            {
                return new DigActionResult
                {
                    Success = false,
                    Intensity = 0,
                    DelayFr = 0,
                    ErrorInfo = GameContentLocalization.SpellCastFailDestTooFar
                };
            }
            DiggingCountdown = 20.0f;
            this.SpellTarget = tar;
            this.Status = PlayerStatus.DiggingPrepare;
            return new DigActionResult
            {
                Success = true,
                Intensity = 1.0f,
                DelayFr = 10.0f
            };
        } 

        public void TriggerJump()
        {
            if (this.IsJumping || this.Status == PlayerStatus.Digging || this.Status == PlayerStatus.DiggingPrepare)
                return;
            this.VerticalVelocity = 0.14f;
            this.Status = PlayerStatus.Jump;
        }

        public void SetHandSlot(IContainerBuffer containerBuffer, int slotId)
        {
            this.HandSlotItemId = containerBuffer.Access<PlayerInventory>(this.InventoryId).Slots[slotId].Stored.ItemId;
        }
    }

    public PlayerEntityTemplate()
    {
        this.EntityDataType = typeof(PlayerEntityData);
    }

    public override EntityData CreateEntityData(World world)
    {
        world.WorldTables.Register(this);
        return new PlayerEntityData(world) { 
            EffectCollection = new(), 
            TemplateId = this.GetId(world.WorldTables) 
        };
    }

    private BreakMagicTemplate template = new BreakMagicTemplate();

    public override void UIUpdate(IWorldEntity self, IUIUpdateArgs args)
    {
        var data = self.Data as PlayerEntityData
            ?? throw new InvalidImplementationException("Player template updated an entity which is not player instance.");
         
        vec2 velocity = data.Location - data.OldLocation;
        var entities = args.WorldBufferProvider.EntityBuffer;

        const float gravity = 0.011f;
        if (data.IsJumping)
        {
            data.JumpHeight += data.VerticalVelocity * args.TimeElapsed;
            data.VerticalVelocity -= gravity * args.TimeElapsed;
            if (data.JumpHeight <= 0f)
            {
                data.JumpHeight = 0f;
                data.VerticalVelocity = 0f;
            }
        }

        if (data.Status == PlayerStatus.DiggingPrepare)
        {
            vec2 end = data.SpellTarget;
            vec2 start = data.SpellAnimationSource(end);
            entities.Create<IEntityData>(
                template, 
                start, 
                (end - start).DirectionDeg, 
                new vec2((end - start).Length(), 
                1.0f)
            );
            data.Status = PlayerStatus.Digging;
        }

        if(data.Status == PlayerStatus.Digging)
        {
            data.Location = data.OldLocation;
            velocity = vec2.Zero;
            data.DiggingCountdown -= args.TimeElapsed;
            if(data.DiggingCountdown <= 0)
            {
                data.DiggingCountdown = 0;
                data.Status = PlayerStatus.Idle;
            }
        }
        else if (velocity != vec2.Zero)
        {
            int dir = ((velocity.DirectionDeg + 360.0f) % 360.0f) switch
            {
                > 45.01f and < 134.99f => 1,
                >= 134.99f and < 225.01f => 2,
                >= 225.01f and < 314.99f => 3,
                _ => 0
            };
            if (data.MoveDirection != dir)
            {
                data.MoveDirection = dir;
                data.MoveFrame = 0;
            }
            else
            {
                data.MoveFrame += args.TimeElapsed * 0.13f;
            }
            data.OldLocation = data.Location;
            data.Status = data.IsJumping ? PlayerStatus.Jump : PlayerStatus.Walk;
        }
        else
        {
            data.Status = data.IsJumping ? PlayerStatus.Jump : PlayerStatus.Idle;
        }

        var uiData = data.UIData;
        Texture2D rawTexture = Textures.EntityYunZhu[data.MoveDirection];
        uiData.UITexture = rawTexture;
        if (data.Status is PlayerStatus.Idle or PlayerStatus.Digging)
        {
            data.MoveFrame = 0.0f;
            uiData.UICoordSourceXY = new RectangleF(0, 0, 32, 64);
        }
        else if (data.Status == PlayerStatus.Jump)
        {
            uiData.UICoordSourceXY = new RectangleF(64f, 0f, 32f, 64f);
        }
        else
        {
            uiData.UICoordSourceXY = new RectangleF(32f + 32f * MathF.Floor(data.MoveFrame % 4.0f), 0f, 32f, 64f);
        }
        if (Textures.EntityYunZhu.MipmapAtlasGenerated)
        {
            var atlas = Textures.EntityYunZhu.MippedAtlas;
            uiData.UITexture = atlas.AtlasTexture;
            uiData.UICoordSourceXY = atlas.GetXY(rawTexture, uiData.UICoordSourceXY);
        }
        else
        {
            var offlineQueue = args.OfflineRenderQueue;
            offlineQueue.InsertTaskNoRepeat(this._atlasMipRender ??= CreateRenderTask());
        }
        uiData.UISize = new(1, 2);
        uiData.UVAnchor = new(0.5f, 1.0f + data.JumpHeight * 0.5f);
        uiData.ZOffset = -0.35f;
        uiData.ZMode = ZMode.Vertical;
        data.RotationDeg = 0.0f;
    }

    private OfflineRenderTask? _atlasMipRender;
    private static OfflineRenderTask CreateRenderTask()
    {
        return new OfflineRenderTask(args =>
        {
            _ = Textures.EntityYunZhu.MippedAtlas;
        });
    }
    public override void Behave(IWorldEntity self, World world)
    {
        base.Behave(self, world);
        var data = self.Data as PlayerEntityData
            ?? throw new InvalidImplementationException("Player template updated an entity which is not player instance.");
    }
    public override void Delete(IWorldEntity worldEntity)
    {
        throw new NotImplementedException();
    }
    public class PlayerInventory : ItemContainer
    {
        public const int REAL_SLOT_COUNT = 9;
        public const int SLOT_CAPACITY = 256;

        public PlayerInventory() : base(REAL_SLOT_COUNT + 1)
        {
            for (int i = 0; i < REAL_SLOT_COUNT; i++)
            {
                this.Slots[i] = new SolidItemSlot(0, i, SLOT_CAPACITY);
            }
            this.Slots[REAL_SLOT_COUNT] = new SolidItemSlot(1, REAL_SLOT_COUNT, SLOT_CAPACITY);
        }
    }
    public class PlayerEquipments : ItemContainer
    {
        private static readonly SortedDictionary<EquipmentType, int> _slotCounts = new()
        {
            [EquipmentType.Helmet] = 1,
            [EquipmentType.Chestplate] = 1,
            [EquipmentType.Leggings] = 1,
            [EquipmentType.Boots] = 1,
            [EquipmentType.SpatialStorage] = 2
        };

        private readonly EquipmentSlotReader? _equipReader;

        public PlayerEquipments() : base(_slotCounts.Values.Sum())
        {
            this._equipReader = new(this);
        }

        public override void BeforeInitialize(IdTables idt)
        {
            int i = 0;
            foreach (var (type, count) in _slotCounts)
            {
                for (int c = 0; c < count; c++)
                {
                    this.Slots[i] = new EquipmentItemSlot(idt, 0, count, type);
                    i++;
                }
            }
        }
    }
}

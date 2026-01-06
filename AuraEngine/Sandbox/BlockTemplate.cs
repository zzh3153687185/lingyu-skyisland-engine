using AuraEngine.AssetLoading;
using AuraEngine.Sandbox.Lootings;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

[WorldTemplate]
public abstract class BlockTemplate : ISandboxTemplate
{ 
    public LootGenerater? LootGenerater { get; init; }
    public BlockConfig Config { get; private init; }  
    public BlockRenderConfig RenderConfig { get; private init; }  
    public BlockBreakConfig BreakConfig { get; private init; }

    /// <summary>
    /// The ID of the block. Only set this when loading the world id table.
    /// </summary>
    private IDType _blockId { get; set; } = IDType.MaxValue;
     
    [JsonIgnore]
    public SpriteSet? Sprite { get; protected set; }
     
    public string NamespaceIdentifier { 
        get => field ??= this.GetType().SandboxName!; 
        protected set => field = value; 
    }
     

    public BlockTemplate(SpriteSet? sprite, BlockConfig? config = null, BlockRenderConfig? renderConfig = null, BlockBreakConfig? breakConfig = null) 
    { 
        this.Sprite = sprite;
        this.Config = config ?? new BlockConfig();
        this.RenderConfig = renderConfig ?? new BlockRenderConfig();
        this.BreakConfig = breakConfig ?? new BlockBreakConfig();
        AfterReload += this.OnWorldReload;
    }

    protected virtual void OnWorldReload()
    {
        var ins = (BlockTemplate)Activator.CreateInstance(this.GetType())!;
        this.Sprite = ins.Sprite;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IDType GetId(IdTables table)
    {
        if (this._blockId != IDType.MaxValue) return this._blockId;
        return this._blockId = table.Register(this);
    }
}

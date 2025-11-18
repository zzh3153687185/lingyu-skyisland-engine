using Microsoft.Xna.Framework.Graphics;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public abstract class BlockTemplate : ISandboxTemplate
{
    /// <summary>
    /// The ID of the block. Only set this when loading the world id table.
    /// </summary>
    public IDType BlockId { get; internal set; } = IDType.MaxValue;

    [JsonIgnore]
    public Texture2D? Texture { get; protected set; }

    [JsonIgnore]
    public rect? SourceRect { get; protected set; }

    public BlockTemplate(Texture2D? texture, rect? sourceRect)
    { 
        this.Texture = texture;
        this.SourceRect = sourceRect;
    }

    public IDType GetId(IdTables table)
    {
        if(this.BlockId != IDType.MaxValue) return this.BlockId;
        return this.BlockId = table.Register(this);
    }
}

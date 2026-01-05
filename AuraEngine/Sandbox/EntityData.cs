using AuraEngine.Framework;
using AuraEngine.Framework.Physics;
using Microsoft.Xna.Framework.Graphics;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public class EntityUIData
{
    [JsonIgnore]
    public Texture2D? UITexture { get; set; }

    [JsonIgnore]
    public rect UICoordSourceXY { get; set; }

    [JsonIgnore]
    public Collider2D? Collider { get; set; }

    [JsonIgnore]
    public vec2 UISize { get; set; }

    [JsonIgnore]
    public vec2 UVAnchor { get; set; } = new vec2(0.5f, 1.0f);

    public float ZOffset { get; set; }
    public ZMode ZMode { get; internal set; }
}

public abstract class EntityData : IEntityData
{
    [JsonConverter(typeof(Vector2JsonConverter))]
    public vec2 Location { get; set; }
    public float RotationDeg { get; set; }
    public vec2 Scale { get; set; }

    public required IDType TemplateId { get; init; }
    public EntityUIData UIData { get; set; } = new();
}

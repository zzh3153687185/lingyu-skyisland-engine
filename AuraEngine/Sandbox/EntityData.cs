using AuraEngine.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public abstract class EntityData : IEntityData
{
    [JsonConverter(typeof(Vector2JsonConverter))]
    public vec2 Location { get; set; }
    public float Rotation { get; set; }

    public IDType TemplateId { get; set; }

    [JsonIgnore]
    public Texture2D? UITexture { get; set; }

    [JsonIgnore]
    public rect UICoordSource { get; set; }
}

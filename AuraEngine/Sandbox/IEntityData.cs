using AuraEngine.Framework.Physics;
using Microsoft.Xna.Framework.Graphics;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public interface IEntityData
{
    vec2 Location { get; set; }
    vec2 Scale { get; set; }
    float RotationDeg { get; set; }
    ushort TemplateId { get; }
    
    EntityUIData UIData { get; }
}

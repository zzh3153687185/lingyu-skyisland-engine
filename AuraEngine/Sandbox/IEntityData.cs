using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Sandbox;

public interface IEntityData
{
    vec2 Location { get; set; }
    float Rotation { get; set; }
    ushort TemplateId { get; }
    rect UICoordSource { get; }
    Texture2D? UITexture { get; }  
}
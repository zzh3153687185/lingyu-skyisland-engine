using AuraEngine.Demo.Dawn.Runtime.State;
using System.Collections.Generic;

namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>Opaque-cropped PNGs laid flat behind actors; these are never colliders or interaction points.</summary>
public sealed record DawnGroundLandmark(string Id, string Texture, double X, double Y, float Width, float Height);

public static class DawnGroundLandmarks
{
    // The spring region remains the existing radius-12 area centred at (11,-3).
    // Its shallow visual eye is north of the production apron, between (not on) the crystal nodes.
    public static IReadOnlyList<DawnGroundLandmark> All { get; } = new[]
    {
        new DawnGroundLandmark("spring.eye", "Demo/Dawn/Art/spirit-spring-v1.png", 11, -8.5, 3.6f, 2.4f),
        Platform("home.takeoff"),
        Platform("ridge.landing")
    };

    private static DawnGroundLandmark Platform(string anchorId)
    {
        var anchor = DawnMapAnchors.Get(anchorId);
        return new(anchorId, "Demo/Dawn/Art/takeoff-platform-v1.png", anchor.X, anchor.Y, 3.8f, 2.4f);
    }
}

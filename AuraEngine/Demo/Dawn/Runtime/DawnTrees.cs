using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

internal static class DawnTrees
{
    internal const string WoodItemId = "dawn.wood";
    internal const string Texture = "Textures/over_oak_tree.png";

    // Keep the visible trees at their original anchors and sizes. These IDs and
    // positions now belong to the saved resource layout.
    internal static IReadOnlyDictionary<string, DawnSceneryProp> Placements { get; } =
        new ReadOnlyDictionary<string, DawnSceneryProp>(new[]
        {
            Tree("cave.north", -23, -18, 2.3f, 3.6f),
            Tree("cave.east", -12.5, -16.5, 2.2f, 3.5f),
            Tree("cave.grove.north.01", -10, -17.5, 2.6f, 4f),
            Tree("cave.grove.north.02", -8, -15.5, 2.3f, 3.7f),
            Tree("cave.grove.west.01", -28, -7.5, 2.45f, 3.8f),
            Tree("cave.grove.west.02", -27, -4.2, 2.25f, 3.55f),
            Tree("home.grove.01", -16, 3, 2.5f, 3.8f),
            Tree("home.grove.02", -16, 7, 2.2f, 3.6f),
            Tree("home.grove.03", -13, 10, 2.4f, 3.7f),
            Tree("spring.grove.01", -1, -15, 2.3f, 3.6f),
            Tree("spring.grove.02", 3, -16, 2.5f, 3.8f),
            Tree("spring.grove.03", 5, -17, 2.2f, 3.5f),
            Tree("ridge.north.01", 63, -6, 2.3f, 3.6f),
            Tree("ridge.north.02", 72, -6, 2.5f, 3.8f),
            Tree("arrival.west", 141, -6, 2.4f, 3.8f),
            Tree("arrival.east", 159, 5, 2.4f, 3.7f)
        }.ToDictionary(tree => tree.Id, StringComparer.Ordinal));

    private static DawnSceneryProp Tree(string id, double x, double y, float width, float height)
        => new("dawn.resource.tree." + id, Texture, x, y, width, height);

    internal static (float Width, float Height) Size(string id)
        => Placements.TryGetValue(id, out var tree) ? (tree.Width, tree.Height) : (2f, 3f);

    // Preserve the existing behavior when a device occupies a former scenery location.
    internal static bool CoveredByDevice(string id, IEnumerable<DawnDeviceState> devices, DawnCatalog catalog)
    {
        if (!Placements.TryGetValue(id, out var tree)) return false;
        return devices.Any(device =>
        {
            var type = catalog.Devices[device.TypeId];
            return DawnScenery.OverlapsFootprint(tree, device.X, device.Y, type.Width, type.Height);
        });
    }
}

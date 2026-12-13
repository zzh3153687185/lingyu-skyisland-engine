using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

internal static class DawnHerbs
{
    internal const string ItemId = "dawn.herb";
    internal const string Texture = "Textures/over_flower_blue.png";

    internal static IReadOnlyDictionary<string, DawnSceneryProp> Placements { get; } =
        new ReadOnlyDictionary<string, DawnSceneryProp>(new[]
        {
            Plant("home.flowers.01", -13.7, 5.8, .65f),
            Plant("home.flowers.02", -14.4, 6.4, .55f),
            Plant("spring.flowers.01", .3, -13.5, .65f),
            Plant("relic.flowers.01", 22, -18.5, .65f)
        }.ToDictionary(plant => plant.Id, StringComparer.Ordinal));

    private static DawnSceneryProp Plant(string id, double x, double y, float size)
        => new("dawn.resource.herb." + id, Texture, x, y, size, size);
}

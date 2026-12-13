using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>Presentation only: an existing texture and a foot anchor, with no item or collider.</summary>
public readonly record struct DawnSceneryProp(
    string Id, string Texture, double X, double Y, float Width, float Height,
    bool MatchesExistingCollision = false);

/// <summary>
/// A small, hand-composed set of landmark frames. WorldArt may render these as transient props;
/// this class never attaches itself to a session, creates resources, or modifies the map.
/// Hide a prop when OverlapsFootprint finds a player-built device, and reserve resource points
/// even while their nodes are depleted. Harvestable plants are registered separately.
/// </summary>
public static class DawnScenery
{
    private static readonly DawnSceneryProp[] Candidates =
    {
        // An asymmetric frame around the opening: leave the book, elder, door and exit in light.
        Small("cave.moss.01","over_grass1.png",-24,-15.4,.8f,.5f),
        Small("cave.moss.02","over_grass0.png",-22.7,-16.3,.8f,.5f),

        // Short grass tufts form loose natural clusters without adding harvest targets.
        Small("cave.grass.01","over_grass0.png",-24,-20,1.25f,.85f),
        Small("cave.grass.02","over_grass1.png",-21,-20.6,.85f,.65f),
        Small("cave.grass.03","over_grass0.png",-15,-20.2,1.15f,.75f),
        Small("cave.grass.04","over_grass1.png",-27,-5,1.5f,.8f),
        Small("cave.grass.05","over_grass0.png",-24,-3.2,.95f,.65f),
        Small("trail.grass.01","over_grass0.png",-12,-2.6,1.02f,.68f),
        Small("trail.grass.02","over_grass1.png",-14,-1.2,.9f,.7f),
        Small("trail.grass.03","over_grass1.png",-7,-11,1.4f,.85f),
        Small("trail.grass.04","over_grass0.png",-9,-13,1.2f,.7f),
        Small("grove.grass.01","veg_shrub_b.png",-18,2,1.35f,.85f),
        Small("grove.grass.02","over_grass0.png",-21,3.5,1.1f,.8f),
        Small("grove.grass.03","over_grass1.png",-17,11,1.12f,.69f),
        Small("grove.grass.04","over_grass1.png",-15,14,1.1f,.7f),
        Small("ore.grass.01","over_grass0.png",-21,9,1.15f,.7f),
        Small("ore.grass.02","over_grass1.png",-19,15,1.4f,.85f),
        Small("ore.grass.03","over_grass0.png",-23,12.5,.85f,.6f),
        Small("relic.grass.01","over_grass0.png",21,-12,1.3f,.85f),
        Small("relic.grass.02","over_grass1.png",25,-10,1.1f,.8f),
        Small("takeoff.grass.01","over_grass0.png",28,4,1.35f,.85f),
        Small("takeoff.grass.02","over_grass1.png",28,7,1.05f,.65f),

        // Group the opening's vegetation around three open glades: a low bank
        // to the west, a tall border to the northeast and an understory south.
        // The route, all resource nodes and the entrance remain unobstructed.
        Small("cave.bank.01","veg_fern_a.png",-25.6,-7.2,2.0f,1.3f),
        Small("cave.bank.02","over_grass1.png",-25.9,-5.5,1.5f,1.05f),
        Small("cave.bank.03","veg_shrub_b.png",-23.4,-4.5,1.65f,1.2f),
        Small("cave.bank.04","over_grass1.png",-22.3,-5.9,1.1f,.85f),
        Small("cave.bank.05","over_grass0.png",-21.5,-3.2,1.45f,1.0f),
        Small("cave.grove.north.03","veg_fern_a.png",-10.6,-14.1,1.7f,1.2f),
        Small("cave.grove.north.04","over_grass0.png",-9,-12.4,2.0f,1.3f),
        Small("cave.grove.north.05","over_grass1.png",-7.6,-11.7,1.3f,.9f),
        Small("cave.grove.north.06","over_grass0.png",-5.7,-14.3,1.55f,1.05f),
        Small("cave.south.01","veg_shrub_b.png",-19.5,-5.2,1.85f,1.2f),
        Small("cave.south.02","over_grass1.png",-18.1,-3.3,1.4f,.9f),
        Small("cave.south.03","veg_fern_a.png",-19.8,-1.6,1.2f,.79f),
        Small("cave.south.04","over_grass1.png",-21.2,-.6,1.5f,.95f),
        Small("trail.understory.01","veg_fern_a.png",-6.6,-7.7,1.6f,1.1f),
        Small("trail.understory.02","over_grass1.png",-7.1,-9.1,1.15f,.8f),
        Small("trail.understory.03","over_grass0.png",-5.5,-10.4,1.45f,.95f),

        // Understory at the left edge of the home clearing.
        Small("home.understory.01","veg_fern_a.png",-15,8,.9f,.6f),
        Small("home.understory.02","over_grass0.png",-14,9.6,.8f,.5f),

        // The spring's north bank frames the reserved, empty production apron to its south.
        Small("spring.bank.01","veg_reed_e.png",3.8,-14.2,.9f,.55f),
        Small("spring.flowers.02","over_flower_pink.png",1,-14,.55f,.55f),

        // Small outer anchors keep the departure apron open and point along the cliff edge.
        Small("takeoff.stone.01","over_gravel1.png",27,-5,1.1f,.75f),
        Small("takeoff.stone.02","over_gravel0.png",24,7.5,.85f,.65f),
        Small("relic.stone.01","over_gravel1.png",13,-21,1.1f,.8f),
        Small("relic.stone.02","over_gravel0.png",23,-16,.9f,.65f),

        // These two rocks visualize the boulders already present in DawnMap.Walkable.
        // MatchesExistingCollision documents the correspondence; never add another collider.
        new("dawn.scenery.ridge.cover.north","Textures/over_gravel1.png",65,-3,2.4f,1.8f,true),
        new("dawn.scenery.ridge.cover.south","Textures/over_gravel0.png",70,3,2.4f,1.8f,true),

        Small("arrival.flowers.01","over_flower_yellow.png",144,-4,.65f,.65f)
    };

    private static readonly (string Id, double X, double Y, double Width, double Height, int Count)[] MeadowClusters =
    {
        ("cave-bank", -23.7, -5.1, 4.9, 3.8, 25),
        ("cave-grove", -12.4, -16.3, 6.2, 3.2, 28),
        ("trail-west", -13.6, -4.8, 5.1, 2.5, 22),
        ("trail-east", -5.7, -9.6, 4.5, 2.7, 18),
        ("workshop-grove", -16.7, 7.1, 6.3, 5.0, 34),
        ("workshop-south", -1.9, 6.3, 5.8, 3.2, 22),
        ("spring-bank", 1.6, -14.7, 5.2, 2.4, 25)
    };

    // The exact current interaction/resource positions are deliberately reserved. The consumer
    // should additionally filter live device bounds; these reservations do not create collision.
    private static readonly (double X,double Y,double Radius)[] ReservedPoints =
    {
        (-18,-12,2.5),(-16.5,-12,2.1),(-23,-12,2.1),(-2,0,3.5),(27,0,2.2),
        (18,-18,2.6),(60,0,2.2),(67,0,1.7),(150,0,3),
        (-12,0,1.6),(-9,4,1.6),(-7,7,1.6),(-5,3,1.6),
        (-4,-6,1.6),(-8,-4,1.6),(-10,8,1.6),(1,7,1.6),(5,8,1.6),
        (-4,11,1.6),(-1,14,1.6),(5,13,1.6),(12,12,1.6),(18,9,1.6),
        (7,-9,1.6),(9,-10,1.6),(12,-10,1.6),(15,-8,1.6),
        (-5,-4,1.6),(-3,-5,1.6),(2,-7,1.6),(-7,-1,1.6),(-3,5,1.6),(4,6,1.6)
    };

    public static IReadOnlyList<DawnSceneryProp> Props { get; } = Array.AsReadOnly(CreateProps());

    internal static bool TryGetResourcePlacement(string id, out DawnSceneryProp placement)
        => DawnTrees.Placements.TryGetValue(id, out placement) || DawnHerbs.Placements.TryGetValue(id, out placement);

    internal static bool ResourceCoveredByDevice(string id, IEnumerable<DawnDeviceState> devices, DawnCatalog catalog)
    {
        if (!TryGetResourcePlacement(id, out var plant)) return false;
        return devices.Any(device =>
        {
            var type = catalog.Devices[device.TypeId];
            return OverlapsFootprint(plant, device.X, device.Y, type.Width, type.Height);
        });
    }

    private static DawnSceneryProp Small(string id,string texture,double x,double y,float width,float height)
        => new("dawn.scenery."+id,
            texture.StartsWith("veg_",StringComparison.Ordinal)?"Demo/Dawn/Art/Terrain/"+texture:"Textures/"+texture,
            x,y,texture.StartsWith("veg_",StringComparison.Ordinal)?width*.62f:width,
            texture.StartsWith("veg_",StringComparison.Ordinal)?height*.62f:height);

    private static DawnSceneryProp[] CreateProps()
    {
        var result=new List<DawnSceneryProp>();
        foreach (var prop in Candidates)
            if (FitsScenery(prop)) result.Add(prop);

        for (int clusterIndex = 0; clusterIndex < MeadowClusters.Length; clusterIndex++)
        {
            var cluster = MeadowClusters[clusterIndex];
            var random = new Random(73091 + clusterIndex * 89);
            for (int i = 0; i < cluster.Count; i++)
            {
                double angle = i * 2.399963 + random.NextDouble() * .32;
                double radius = Math.Pow((i + .45) / cluster.Count, .68);
                double x = cluster.X + Math.Cos(angle) * radius * cluster.Width;
                double y = cluster.Y + Math.Sin(angle) * radius * cluster.Height;
                int species = random.Next(12);
                string texture = species switch
                {
                    <= 4 => "over_grass0.png",
                    <= 8 => "over_grass1.png",
                    <= 10 => "veg_fern_a.png",
                    _ => "veg_shrub_b.png"
                };
                float size = (float)(.55 + random.NextDouble() * .75);
                var prop = Small($"meadow.{cluster.Id}.{i}", texture, x, y, size, size * .68f);
                if (!FitsScenery(prop) || result.Exists(existing => Distance(existing.X, existing.Y, x, y) < .42)) continue;
                result.Add(prop);
            }
        }
        return result.ToArray();
    }

    private static bool FitsScenery(DawnSceneryProp prop)
    {
        if (!DawnMap.IsGround(prop.X, prop.Y)) return false;
        double radius = Math.Max(.3, prop.Width * .45);
        if (!prop.MatchesExistingCollision && DawnGroundArt.GuidePathDistance(prop.X, prop.Y) < radius + 1.1) return false;
        if (OverlapsFootprint(prop, 5, -11, 20, 17, .7)) return false;
        foreach (var point in ReservedPoints)
            if (Distance(prop.X, prop.Y, point.X, point.Y) < radius + point.Radius) return false;
        return true;
    }

    /// <summary>Caller checks all saved resource nodes, including depleted ones, before drawing.</summary>
    public static bool OverlapsPoint(DawnSceneryProp prop,double x,double y,double clearance=1.6)
        => Distance(prop.X,prop.Y,x,y)<Math.Max(.3,prop.Width*.45)+clearance;

    /// <summary>Caller hides decoration intersecting any live device footprint; this never moves it.</summary>
    public static bool OverlapsFootprint(DawnSceneryProp prop,double x,double y,double width,double height,double margin=.6)
    {
        double radius=Math.Max(.3,prop.Width*.45)+margin;
        double nearestX=Math.Clamp(prop.X,x,x+width),nearestY=Math.Clamp(prop.Y,y,y+height);
        return Distance(prop.X,prop.Y,nearestX,nearestY)<radius;
    }

    private static double Distance(double x,double y,double a,double b)
        => Math.Sqrt((x-a)*(x-a)+(y-b)*(y-b));
}

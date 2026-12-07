using System;
using System.Collections.Generic;

namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>Presentation only: an existing texture and a foot anchor, with no item or collider.</summary>
public readonly record struct DawnSceneryProp(
    string Id, string Texture, double X, double Y, float Width, float Height,
    bool MatchesExistingCollision = false);

/// <summary>
/// A small, hand-composed set of landmark frames. WorldArt may render these as transient props;
/// this class never attaches itself to a session, creates resources, or modifies the map.
/// Hide a prop when OverlapsFootprint finds a player-built device, and reserve resource points
/// even while their nodes are depleted. Decorative trees/flowers are not harvest targets.
/// </summary>
public static class DawnScenery
{
    private static readonly DawnSceneryProp[] Candidates =
    {
        // An asymmetric frame around the opening: leave the book, elder, door and exit in light.
        Tree("cave.west",-26.5,-11,2.4f,3.8f),
        Tree("cave.north",-23,-18,2.3f,3.6f),
        Tree("cave.east",-12.5,-16.5,2.2f,3.5f),
        Small("cave.moss.01","over_grass1.png",-24,-15.4,.8f,.5f),
        Small("cave.moss.02","over_grass0.png",-22.7,-16.3,.8f,.5f),

        // Short grass tufts form loose natural clusters without adding harvest targets.
        Small("cave.grass.01","over_grass0.png",-24,-20,1.25f,.85f),
        Small("cave.grass.02","over_grass1.png",-21,-20.6,.85f,.65f),
        Small("cave.grass.03","over_grass0.png",-15,-20.2,1.15f,.75f),
        Small("cave.grass.04","over_grass1.png",-27,-5,1.5f,.8f),
        Small("cave.grass.05","over_grass0.png",-24,-3.2,.95f,.65f),
        Small("trail.grass.01","veg_clover_c.png",-12,-2.6,1.4f,.88f),
        Small("trail.grass.02","over_grass1.png",-14,-1.2,.9f,.7f),
        Small("trail.grass.03","over_grass1.png",-7,-11,1.4f,.85f),
        Small("trail.grass.04","over_grass0.png",-9,-13,1.2f,.7f),
        Small("grove.grass.01","veg_shrub_b.png",-18,2,1.35f,.85f),
        Small("grove.grass.02","over_grass0.png",-21,3.5,1.1f,.8f),
        Small("grove.grass.03","veg_clover_c.png",-17,11,1.4f,.85f),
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
        Tree("cave.grove.north.01",-10,-17.5,2.6f,4.0f),
        Tree("cave.grove.north.02",-8,-15.5,2.3f,3.7f),
        Tree("cave.grove.west.01",-28,-7.5,2.45f,3.8f),
        Tree("cave.grove.west.02",-27,-4.2,2.25f,3.55f),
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
        Small("cave.south.03","veg_clover_c.png",-19.8,-1.6,1.35f,.95f),
        Small("cave.south.04","over_grass1.png",-21.2,-.6,1.5f,.95f),
        Small("trail.understory.01","veg_fern_a.png",-6.6,-7.7,1.6f,1.1f),
        Small("trail.understory.02","over_grass1.png",-7.1,-9.1,1.15f,.8f),
        Small("trail.understory.03","over_grass0.png",-5.5,-10.4,1.45f,.95f),

        // A grove off the left edge of the home clearing, not random trees across the work yard.
        Tree("home.grove.01",-16,3,2.5f,3.8f),
        Tree("home.grove.02",-16,7,2.2f,3.6f),
        Tree("home.grove.03",-13,10,2.4f,3.7f),
        Small("home.understory.01","veg_fern_a.png",-15,8,.9f,.6f),
        Small("home.understory.02","over_grass0.png",-14,9.6,.8f,.5f),
        Small("home.flowers.01","over_flower_blue.png",-13.7,5.8,.65f,.65f),
        Small("home.flowers.02","over_flower_blue.png",-14.4,6.4,.55f,.55f),

        // The spring's north bank frames the reserved, empty production apron to its south.
        Tree("spring.grove.01",-1,-15,2.3f,3.6f),
        Tree("spring.grove.02",3,-16,2.5f,3.8f),
        Tree("spring.grove.03",5,-17,2.2f,3.5f),
        Small("spring.bank.01","veg_reed_e.png",3.8,-14.2,.9f,.55f),
        Small("spring.flowers.01","over_flower_blue.png",.3,-13.5,.65f,.65f),
        Small("spring.flowers.02","over_flower_pink.png",1,-14,.55f,.55f),

        // Small outer anchors keep the departure apron open and point along the cliff edge.
        Small("takeoff.stone.01","over_gravel1.png",27,-5,1.1f,.75f),
        Small("takeoff.stone.02","over_gravel0.png",24,7.5,.85f,.65f),
        Small("relic.stone.01","over_gravel1.png",13,-21,1.1f,.8f),
        Small("relic.stone.02","over_gravel0.png",23,-16,.9f,.65f),
        Small("relic.flowers.01","over_flower_blue.png",22,-18.5,.65f,.65f),

        // These two rocks visualize the boulders already present in DawnMap.Walkable.
        // MatchesExistingCollision documents the correspondence; never add another collider.
        new("dawn.scenery.ridge.cover.north","Textures/over_gravel1.png",65,-3,2.4f,1.8f,true),
        new("dawn.scenery.ridge.cover.south","Textures/over_gravel0.png",70,3,2.4f,1.8f,true),
        Tree("ridge.north.01",63,-6,2.3f,3.6f),
        Tree("ridge.north.02",72,-6,2.5f,3.8f),

        // Canopy groups frame the productive grove, the switchback and the two
        // extraction faces. The widest space stays between them for player machinery.
        Tree("west.entry.north",-25,5,2.9f,3.4f),
        Tree("west.grove.north",-44,6,3.2f,3.6f),
        Tree("west.grove.rim",-51,5,2.7f,3.4f),
        Tree("west.grove.inner",-46,9,2.4f,3f),
        Tree("west.grove.toe",-60,16,3f,3.6f),
        Tree("west.grove.toe2",-61,20,2.6f,3.1f),
        Tree("west.bend",-46,26,2.6f,3.3f),
        Tree("west.return",-9,49,2.8f,3.5f),
        Small("west.bank.reed","veg_reed_e.png",-36,7,2,1.2f),
        Small("west.bank.fern","veg_fern_a.png",-56,14,2.5f,1.5f),
        Small("west.bank.clover","veg_clover_c.png",-50,8,2.6f,1.6f),
        Small("west.bench.scree","over_gravel0.png",-37,30,1.6f,1f),
        Small("west.bench.strata","over_gravel1.png",-49,39,1.8f,1.1f),
        Small("west.bench.toe","over_gravel1.png",-52,54,1.7f,1f),
        Small("west.bench.east","over_gravel0.png",-27,58,1.5f,.9f),
        // Three different bank silhouettes orient the approach, loading turn and
        // far pocket. The low gravel is the same ground scatter seen at takeoff.
        Small("west.switchback.fern","veg_fern_a.png",-47.4,18.4,2.4f,1.55f),
        Small("west.switchback.clover","veg_clover_c.png",-46.3,18.8,1.45f,.95f),
        Small("west.loading.large","over_gravel1.png",-39.9,34.6,1.75f,1.05f),
        Small("west.loading.small","over_gravel0.png",-38.4,35.6,.75f,.55f),
        Small("west.loading.scrub","veg_shrub_b.png",-40.7,33.9,1.48f,.95f),
        Small("west.pocket.fern","veg_fern_a.png",-45.9,56.7,2.3f,1.5f),
        Small("west.pocket.stone","over_gravel1.png",-47.3,56.4,1.3f,.85f),
        Small("west.return.scrub","veg_shrub_b.png",-13,46,2.2f,1.45f),
        Small("west.return.fern","veg_fern_a.png",-16,56,1.8f,1.3f),

        // Two distant silhouettes leave the arrival gateway and walkable ending scene legible.
        Tree("arrival.west",141,-6,2.4f,3.8f),
        Tree("arrival.east",159,5,2.4f,3.7f),
        Small("arrival.flowers.01","over_flower_yellow.png",144,-4,.65f,.65f)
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

    private static readonly IReadOnlyList<DawnSceneryProp> Original = Array.AsReadOnly(CreateProps(false,false));
    private static readonly IReadOnlyList<DawnSceneryProp> Quarry = Array.AsReadOnly(CreateProps(true,false));
    private static readonly IReadOnlyList<DawnSceneryProp> Terraces = Array.AsReadOnly(CreateProps(true,true));
    public static IReadOnlyList<DawnSceneryProp> Props => DawnMap.HasWestTerraces ? Terraces : DawnMap.HasSouthQuarry ? Quarry : Original;

    private static DawnSceneryProp Tree(string id,double x,double y,float width,float height)
        => new("dawn.scenery."+id,"Textures/over_oak_tree.png",x,y,width,height);

    private static DawnSceneryProp Small(string id,string texture,double x,double y,float width,float height)
        => new("dawn.scenery."+id,
            texture.StartsWith("veg_",StringComparison.Ordinal)?"Demo/Dawn/Art/Terrain/"+texture:"Textures/"+texture,
            x,y,texture.StartsWith("veg_",StringComparison.Ordinal)?width*.62f:width,
            texture.StartsWith("veg_",StringComparison.Ordinal)?height*.62f:height);

    private static DawnSceneryProp[] CreateProps(bool southQuarry,bool westTerraces)
    {
        var result=new List<DawnSceneryProp>();
        foreach (var prop in Candidates)
        {
            if (!westTerraces && prop.Id.StartsWith("dawn.scenery.west.",StringComparison.Ordinal)) continue;
            if (!DawnMap.IsGround(prop.X,prop.Y,southQuarry,westTerraces)) continue;
            double radius=Math.Max(.3,prop.Width*.45);
            if (!prop.MatchesExistingCollision && DawnGroundArt.GuidePathDistance(prop.X,prop.Y,westTerraces)<radius+1.1) continue;
            // Keep this entire zone available for the first production network and later replanning.
            if (OverlapsFootprint(prop,5,-11,20,17,.7)) continue;
            bool reserved=false;
            foreach (var point in ReservedPoints)
                if (Distance(prop.X,prop.Y,point.X,point.Y)<radius+point.Radius) { reserved=true; break; }
            if (!reserved) result.Add(prop);
        }
        return result.ToArray();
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

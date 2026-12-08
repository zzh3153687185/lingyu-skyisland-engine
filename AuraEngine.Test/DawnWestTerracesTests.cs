using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnWestTerracesTests
{
    private static DawnCatalog Catalog() => DawnCatalog.LoadCsvDirectory(
        Path.Combine(DawnLaunchProtocolTests.RepositoryRoot(), "AuraEngine.Test", "Fixtures", "Dawn"));

    [TestMethod]
    public void WestGroveDoesNotCountAsVisitingTheWorkshop()
    {
        Assert.IsFalse(DawnMapAnchors.AtWorkshop(-30,5));
        Assert.IsTrue(DawnMapAnchors.AtWorkshop(0,0));
        Assert.AreEqual("MapWestTrail",DawnMapAnchors.PlaceLabel(-30,5,true));
        Assert.AreEqual("MapTerraceMine",DawnMapAnchors.PlaceLabel(-36,43,true));
        Assert.AreEqual("Region_dawn.homestead",DawnMapAnchors.PlaceLabel(0,0,true));
        Assert.AreEqual("Title", DawnMapAnchors.PlaceLabel(-10, 1, true));
        Assert.AreEqual("Region_" + DawnMap.Region(-30,5),DawnMapAnchors.PlaceLabel(-30,5,false));
    }

    [TestMethod]
    public void SurveyCoversNewLandAndCopperWithoutRemovingOldCellsOrTouchingTheFlightChannel()
    {
        int oldLand=0, newLand=0, oldOre=0, newOre=0;
        for (int y=-35;y<77;y++) for (int x=-82;x<49;x++)
        {
            double px=x+.5, py=y+.5;
            bool before=DawnMap.IsGround(px,py,true,false), after=DawnMap.IsGround(px,py,true,true);
            if (before) { Assert.IsTrue(after); oldLand++; }
            if (after)
            {
                Assert.IsTrue(x>=DawnMap.WestLimit && x<DawnMap.EastLimit && y>=DawnMap.NorthLimit && y<DawnMap.SouthLimit);
                Assert.IsTrue(DawnMapAnchors.IsOnLand(DawnMap.Region(px,py),px,py,true,true));
                newLand++;
            }
            bool wasMine=DawnMap.CopperDepth(px,py,true,false)>0, isMine=DawnMap.CopperDepth(px,py,true,true)>0;
            if (wasMine) { Assert.IsTrue(isMine); oldOre++; }
            if (isMine) { Assert.IsTrue(after); newOre++; }
            if (x>=35) Assert.AreEqual(before,after);
        }
        Assert.AreEqual(3790,oldLand); Assert.AreEqual(6747,newLand);
        Assert.AreEqual(495,oldOre); Assert.AreEqual(1026,newOre);
    }

    [TestMethod]
    public void UnopenedIslandCanWalkTheGroveCutFaceAndReturnLoop()
    {
        DawnPathPoint[] route=[new(0,0),new(-53,17),new(-36,43),new(-48,49),new(-23,55),new(-6,40),new(-6,15),new(0,0)];
        bool Walkable(DawnPathPoint p) => DawnMap.Walkable(p.X,p.Y,false) && DawnMap.Area(p.X)=="dawn.main";
        foreach(var (from,to) in route.Zip(route.Skip(1)))
        {
            Assert.IsTrue(DawnPathfinder.TryFindPath(from,to,Walkable,out var steps));
            for(int i=1;i<steps.Count;i++) Assert.IsTrue(DawnPathfinder.IsSegmentWalkable(steps[i-1],steps[i],Walkable));
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SavesWithoutTerracesRetainTheirMapAndExactDepletedResourceSnapshot(bool southQuarry)
    {
        var catalog=Catalog();
        var state=DawnCheckpoints.CreateNormal(catalog);
        state.SouthQuarry=southQuarry;
        state.ResourceNodes=DawnStateConfiguration.ResourceBaseline(catalog,false);
        state.ResourceNodes["dawn.resource.ore.01"].Remaining=3;
        var oldJson=JsonSerializer.SerializeToNode(state)!.AsObject();
        oldJson.Remove("WestTerraces");
        var loaded=JsonSerializer.Deserialize<DawnPlaythroughState>(oldJson)!;
        DawnPlaythroughValidator.Validate(loaded,catalog);
        Assert.IsFalse(loaded.WestTerraces);
        Assert.AreEqual(24,loaded.ResourceNodes.Count);
        Assert.AreEqual(3L,loaded.ResourceNodes["dawn.resource.ore.01"].Remaining);
        Assert.IsFalse(DawnMapAnchors.IsOnLand("dawn.orefield",-36,43,loaded.SouthQuarry,loaded.WestTerraces));
        loaded.RegionId="dawn.orefield"; loaded.PlayerX=-36; loaded.PlayerY=43;
        Assert.ThrowsException<InvalidDataException>(()=>DawnPlaythroughValidator.Validate(loaded,catalog));
    }

    [TestMethod]
    public void OrdinaryNewRunLoadsWithWorkingGroveAndProspectingNodesAtTheirActualCoordinates()
    {
        var catalog=Catalog();
        var state=DawnCheckpoints.CreateNormal(catalog);
        Assert.IsFalse(state.IsFixture); Assert.IsTrue(state.SouthQuarry && state.WestTerraces);
        var old=DawnStateConfiguration.ResourceBaseline(catalog,false);
        var newNodes=state.ResourceNodes.Values.Where(n=>!old.ContainsKey(n.Id)).ToArray();
        Assert.AreEqual(16,newNodes.Length);
        foreach(var n in newNodes)
        {
            Assert.IsTrue(DawnMap.Walkable(n.X,n.Y,false),n.Id);
            Assert.AreEqual(n.RegionId,DawnMap.Region(n.X,n.Y),n.Id);
            if(n.ItemId=="dawn.copper_ore") Assert.IsTrue(DawnMap.CopperDeposit((int)n.X,(int)n.Y),n.Id);
        }
        var sim=new DawnSimulation(catalog,new DawnInventory(catalog),state.Simulation);
        var wood=state.ResourceNodes["dawn.resource.wood.07"];
        string? target=wood.Id;
        Assert.IsTrue(DawnGatherAction.Attempt(sim,wood,ref target).Result.Success);
        state.RegionId=wood.RegionId; state.PlayerX=wood.X; state.PlayerY=wood.Y;
        state.Simulation=sim.CaptureState();
        DawnPlaythroughValidator.Validate(state,catalog);
        Assert.AreEqual(wood.MaxAmount-wood.YieldPerGather,wood.Remaining);
    }
}

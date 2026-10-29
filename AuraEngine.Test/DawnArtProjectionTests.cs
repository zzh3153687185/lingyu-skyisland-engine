using AuraEngine.Demo.Dawn.Runtime;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnArtProjectionTests
{
    [TestMethod]
    public void RimCoversExactlySouthExposedGeneratedCellsOnAllThreeIslands()
    {
        var actual=DawnIslandRim.SouthEdges.ToHashSet();
        Assert.AreEqual(actual.Count,DawnIslandRim.SouthEdges.Count,"No stacked duplicate cliff sprites.");
        var expected=new HashSet<DawnRimEdge>();
        for(int y=-30;y<=30;y++)for(int x=-40;x<=170;x++)
            if(DawnMap.IsGround(x+.5,y+.5)&&!DawnMap.IsGround(x+.5,y+1.5))expected.Add(new(x,y+1));
        Assert.IsTrue(expected.SetEquals(actual));
        Assert.IsTrue(actual.Any(e=>e.X<35));
        Assert.IsTrue(actual.Any(e=>e.X>48&&e.X<80));
        Assert.IsTrue(actual.Any(e=>e.X>120));
    }

    [TestMethod]
    public void EveryRimStartsAtLandAndEndsAtVoidWithoutAddingWalkableCells()
    {
        foreach(var edge in DawnIslandRim.SouthEdges)
        {
            Assert.IsTrue(DawnMap.IsGround(edge.X+.5,edge.Y-.5));
            Assert.IsFalse(DawnMap.IsGround(edge.X+.5,edge.Y+.5));
            Assert.IsFalse(DawnMap.Walkable(edge.X+.5,edge.Y+.5,true));
        }
    }

    [TestMethod]
    [DataRow("relic.entrance")]
    [DataRow("xuanhuang.gate")]
    public void GroundArraysAreCentredOnExistingInteractionAnchors(string id)
    {
        var anchor=AuraEngine.Demo.Dawn.Runtime.State.DawnMapAnchors.Get(id);
        var ground=DawnGroundLandmarks.All.Single(x=>x.Id==id);
        Assert.AreEqual(anchor.X,ground.X);
        Assert.AreEqual(anchor.Y,ground.Y);
        Assert.IsTrue(ground.Texture.EndsWith("portal-ground-v2.png",StringComparison.Ordinal));
        Assert.AreEqual(ground.Width,ground.Height);
    }

    [TestMethod]
    [DataRow(3f,4f,96f,96f,3f,3f)]
    [DataRow(5f,4f,160f,128f,5f,4f)]
    [DataRow(1f,2f,64f,32f,1f,.5f)]
    public void WorldAndPreviewFitKeepsSourceAspectInsideTheExistingEnvelope(float w,float h,float sw,float sh,float expectedW,float expectedH)
    {
        var fit=DawnArtProjection.Fit(w,h,sw,sh);
        Assert.AreEqual(expectedW,fit.X,.0001f);
        Assert.AreEqual(expectedH,fit.Y,.0001f);
        Assert.AreEqual(sw/sh,fit.X/fit.Y,.0001f);
        Assert.IsTrue(fit.X<=w&&fit.Y<=h);
    }
}

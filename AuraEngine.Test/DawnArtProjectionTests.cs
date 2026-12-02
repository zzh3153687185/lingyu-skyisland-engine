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
        for(int y=-32;y<=76;y++)for(int x=-81;x<=173;x++)
            if(DawnMap.IsGround(x+.5,y+.5)&&!DawnMap.IsGround(x+.5,y+1.5))expected.Add(new(x,y+1));
        Assert.IsTrue(expected.SetEquals(actual));
        Assert.IsTrue(actual.Any(e=>e.X<35));
        Assert.IsTrue(actual.Any(e=>e.X>48&&e.X<80));
        Assert.IsTrue(actual.Any(e=>e.X>120));
    }

    [TestMethod]
    public void SouthernBenchConnectsToLegacyOreAndCanBeSaved()
    {
        for(int y=13;y<=32;y++)
        {
            Assert.IsTrue(DawnMap.Walkable(-6,y,false));
            Assert.IsTrue(StateLand(-6,y));
        }
        Assert.IsTrue(DawnMap.CopperDeposit(12,-4));
        Assert.IsTrue(DawnMap.CopperDeposit(-12,27));
        Assert.IsFalse(DawnMap.CopperDeposit(-12,33));
        Assert.IsFalse(DawnMap.IsGround(43,5));
        Assert.IsTrue(StateLand(-7,43));
        Assert.IsFalse(AuraEngine.Demo.Dawn.Runtime.State.DawnMapAnchors.IsOnLand("dawn.orefield",-7,43,true,false));
        Assert.IsFalse(DawnMap.IsGround(-12,27,false));
        Assert.IsFalse(AuraEngine.Demo.Dawn.Runtime.State.DawnMapAnchors.IsOnLand("dawn.orefield",-12,27,false));
        Assert.IsTrue(DawnMap.CopperDepth(-12,27,false)<0);
        Assert.IsTrue(DawnMap.CopperDepth(12.5,-3.5,false)>0);
        static bool StateLand(double x,double y) =>
            AuraEngine.Demo.Dawn.Runtime.State.DawnMapAnchors.IsOnLand(DawnMap.Region(x,y),x,y);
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

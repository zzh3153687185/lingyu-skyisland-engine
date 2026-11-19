using AuraEngine.Demo.Dawn.Runtime;
using Microsoft.Xna.Framework;

namespace AuraEngine.Test;

[TestClass,TestCategory("CI")]
public sealed class DawnPlacementGeometryFeedbackTests
{
    [TestMethod]
    [DataRow(2,2,7.0f,1.0f)]
    [DataRow(3,3,7.5f,1.5f)]
    public void ExactlySixFromBuildingCentrePassesButTheNextRepresentableFloatDoesNot(int width,int height,float playerX,float playerY)
    {
        Assert.IsNull(DawnSession.PlacementGeometryRejection(0,0,width,height,new Vector2(playerX,playerY),false));
        Assert.AreEqual("placement_center_distance",DawnSession.PlacementGeometryRejection(0,0,width,height,new Vector2(MathF.BitIncrement(playerX),playerY),false));
    }

    [TestMethod]
    public void BetweenFourAndSixFromBuildingCentreIsWithinReach()
    {
        Assert.IsNull(DawnSession.PlacementGeometryRejection(0,0,2,2,new Vector2(5.5f,1),false));
    }

    [TestMethod]
    public void RealIslandEdgeRejectsAnIncompleteFootprintEvenWhenItsCentreIsInReach()
    {
        var player=new Vector2(31,1);
        Assert.IsTrue(DawnMap.Walkable(33.5,.5,false));
        Assert.IsTrue(DawnMap.Walkable(34.5,1.5,false));
        Assert.IsFalse(DawnMap.Walkable(35.5,.5,false));
        Assert.IsNull(DawnSession.PlacementGeometryRejection(33,0,2,2,player,false));
        Assert.AreEqual("placement_ground_incomplete",DawnSession.PlacementGeometryRejection(33,0,3,2,player,false));
    }

    [TestMethod]
    public void FootprintAcrossTheActualSealBoundaryUsesEveryCellAndTheExistingSealFlag()
    {
        var player=new Vector2(-21,-11);
        Assert.IsTrue(DawnMap.Walkable(-22.5,-11.5,false));
        Assert.IsFalse(DawnMap.Walkable(-23.5,-11.5,false));
        Assert.AreEqual("placement_ground_incomplete",DawnSession.PlacementGeometryRejection(-24,-12,2,2,player,false));
        Assert.IsNull(DawnSession.PlacementGeometryRejection(-24,-12,2,2,player,true));
    }

    [TestMethod]
    public void PlayerMarginPreservesTheOriginalStrictComparisonOfFloatCoordinatesToDoublePointThree()
    {
        // -0.3f lies just outside the double -0.3 bound; 2.3f lies just inside 2.3.
        // Do not round the bounds to float or add an epsilon and silently change placement.
        Assert.IsNull(DawnSession.PlacementGeometryRejection(0,0,2,2,new Vector2(-.3f,1),false));
        Assert.AreEqual("placement_player_occupied",DawnSession.PlacementGeometryRejection(0,0,2,2,new Vector2(MathF.BitIncrement(-.3f),1),false));
        Assert.AreEqual("placement_player_occupied",DawnSession.PlacementGeometryRejection(0,0,2,2,new Vector2(2.3f,1),false));
        Assert.IsNull(DawnSession.PlacementGeometryRejection(0,0,2,2,new Vector2(MathF.BitIncrement(2.3f),1),false));
    }

    [TestMethod]
    public void FirstFailureExplainsDistanceBeforeGroundAndGroundBeforeThePlayer()
    {
        Assert.AreEqual("placement_center_distance",DawnSession.PlacementGeometryRejection(-24,-12,2,2,Vector2.Zero,false));
        var player=new Vector2(-23,-11);
        Assert.AreEqual("placement_ground_incomplete",DawnSession.PlacementGeometryRejection(-24,-12,2,2,player,false));
        Assert.AreEqual("placement_player_occupied",DawnSession.PlacementGeometryRejection(-24,-12,2,2,player,true));
    }
}

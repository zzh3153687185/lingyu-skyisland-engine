using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Runtime.State;
using Microsoft.Xna.Framework;
using System.Text.Json;

namespace AuraEngine.Test;

[TestClass,TestCategory("CI")]
public sealed class DawnCombatTargetSelectionTests
{
    private static DawnEnemyState Enemy(string id,double x,double y=0,double hp=30,bool defeated=false)
        =>new(){Id=id,TypeId="dawn.enemy.mossling",X=x,Y=y,HP=hp,Defeated=defeated};

    [TestMethod]
    [DataRow(-1.20)]
    [DataRow(1.20)]
    public void VisibleGuardianFistAtEitherSideCanBeSelected(double offsetX)
    {
        // At the static 2.5-wide candidate projection, both points correspond to
        // opaque pixels (alpha >= 220) in the cropped guardian sprite's fists.
        var guardian = Enemy("guardian", 67);
        guardian.TypeId = "dawn.enemy.guardian";
        Assert.IsTrue(DawnSession.HitsEnemyBody(guardian, new Vector2((float)(guardian.X + offsetX), -.5f)));
    }

    [TestMethod]
    [DataRow(-1.10f, true)]
    [DataRow(1.10f, true)]
    [DataRow(-1.38f, false)]
    [DataRow(1.38f, false)]
    public void GuardianSelectionRemainsBoundedOutsideTheStaticSprite(float x, bool expected)
    {
        var guardian = Enemy("guardian", 0);
        guardian.TypeId = "dawn.enemy.guardian";
        Assert.AreEqual(expected, DawnSession.HitsEnemyBody(guardian, new Vector2(x, -.5f)));
    }

    [TestMethod]
    [DataRow(-2.819f, true)]
    [DataRow(.119f, true)]
    [DataRow(-2.821f, false)]
    [DataRow(.121f, false)]
    public void GuardianVerticalSelectionBoundaryRemainsUnchanged(float y, bool expected)
    {
        var guardian = Enemy("guardian", 0);
        guardian.TypeId = "dawn.enemy.guardian";
        Assert.AreEqual(expected, DawnSession.HitsEnemyBody(guardian, new Vector2(0, y)));
    }

    [TestMethod]
    [DataRow(-.669f, true)]
    [DataRow(.669f, true)]
    [DataRow(-.671f, false)]
    [DataRow(.671f, false)]
    public void MosslingHorizontalSelectionBoundaryRemainsUnchanged(float x, bool expected)
    {
        Assert.AreEqual(expected, DawnSession.HitsEnemyBody(Enemy("mossling", 0), new Vector2(x, -.5f)));
    }

    [TestMethod]
    [DataRow(-.969f, true)]
    [DataRow(.119f, true)]
    [DataRow(-.971f, false)]
    [DataRow(.121f, false)]
    public void MosslingVerticalSelectionBoundaryRemainsUnchanged(float y, bool expected)
    {
        Assert.AreEqual(expected, DawnSession.HitsEnemyBody(Enemy("mossling", 0), new Vector2(0, y)));
    }

    [TestMethod]
    [DataRow(8.0,false,30.0,true)]
    [DataRow(8.0001,false,30.0,false)]
    [DataRow(2.0,true,30.0,false)]
    [DataRow(2.0,false,0.0,false)]
    public void ExistingEightTileBoundaryAndLivingStateAreRespected(double x,bool defeated,double hp,bool eligible)
    {
        var target=Enemy("target",x,hp:hp,defeated:defeated);
        Assert.AreEqual(eligible,DawnSession.FindNearestCombatTarget(new[]{target},Vector2.Zero,_=>true) is not null);
    }

    [TestMethod]
    public void DistanceWinsBeforeIdAndEqualDistancesUseOrdinalIdsIndependentlyOfEnumerationOrder()
    {
        var far=Enemy("a",7);var nearZ=Enemy("z",3);var nearB=Enemy("b",-3);
        Assert.AreSame(nearZ,DawnSession.FindNearestCombatTarget(new[]{far,nearZ},Vector2.Zero,_=>true));
        var targets=new[]{nearZ,far,nearB};
        Assert.AreSame(nearB,DawnSession.FindNearestCombatTarget(targets,Vector2.Zero,_=>true));
        Assert.AreSame(nearB,DawnSession.FindNearestCombatTarget(targets.Reverse(),Vector2.Zero,_=>true));
    }

    [TestMethod]
    public void ExistingVisibilityPredicateCanExcludeTheCloserEnemyWithoutBypassingIt()
    {
        var blocked=Enemy("blocked",2);var visible=Enemy("visible",5);
        Assert.AreSame(visible,DawnSession.FindNearestCombatTarget(new[]{blocked,visible},Vector2.Zero,e=>e.Id=="visible"));
        Assert.IsNull(DawnSession.FindNearestCombatTarget(new[]{blocked,visible},Vector2.Zero,_=>false));
    }

    [TestMethod]
    public void AreaClassificationRejectsAnOtherwiseCloserEnemyAcrossTheBoundary()
    {
        // Pure selector boundary test, not a claim that the void at x47 is walkable.
        var otherArea=Enemy("other",49);var sameArea=Enemy("same",43);
        Assert.AreSame(sameArea,DawnSession.FindNearestCombatTarget(new[]{otherArea,sameArea},new Vector2(47,0),_=>true));
    }

    [TestMethod]
    public void EachQueryUsesCurrentPositionsAndDeathsAndDoesNotMutateEnemyData()
    {
        var first=Enemy("first",2);var second=Enemy("second",4);var targets=new[]{first,second};
        string before=JsonSerializer.Serialize(targets);
        Assert.AreSame(first,DawnSession.FindNearestCombatTarget(targets,Vector2.Zero,_=>true));
        Assert.AreEqual(before,JsonSerializer.Serialize(targets));
        first.X=9;
        Assert.AreSame(second,DawnSession.FindNearestCombatTarget(targets,Vector2.Zero,_=>true),"A later input query must not reuse the draw-time enemy.");
        second.Defeated=true;before=JsonSerializer.Serialize(targets);
        Assert.IsNull(DawnSession.FindNearestCombatTarget(targets,Vector2.Zero,_=>true));
        Assert.AreEqual(before,JsonSerializer.Serialize(targets));
    }
}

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
    [DataRow(false,false,false,"TargetCombatTooFar")]
    [DataRow(true,false,false,"TargetCombatTooFarInterrupted")]
    [DataRow(false,true,false,"TargetCombatTooFarInterrupted")]
    [DataRow(false,false,true,"TargetCombatTooFarInterrupted")]
    [DataRow(true,true,false,"TargetCombatTooFarInterrupted")]
    [DataRow(true,false,true,"TargetCombatTooFarInterrupted")]
    [DataRow(false,true,true,"TargetCombatTooFarInterrupted")]
    [DataRow(true,true,true,"TargetCombatTooFarInterrupted")]
    public void OutOfRangeFeedbackReflectsIntentThatTheExistingPathCancels(bool combat,bool moving,bool gathering,string expectedKey)
    {
        string key=DawnSession.TargetTooFarFeedbackKey(combat,moving,gathering);
        Assert.AreEqual(expectedKey,key);
        string text=DawnText.Get(key);
        StringAssert.Contains(text,"目标超过 8 格");
        if(combat||moving||gathering)StringAssert.Contains(text,"原有自动行动已中止");
        else Assert.IsFalse(text.Contains("原有自动行动已中止",StringComparison.Ordinal));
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
    public void ArrivalPromptSelectsOnlyALivingVisibleGuardianOnTheRidgeWithinEightTiles()
    {
        var mossling=Enemy("moss",61);
        var guardian=Enemy("guardian",68);
        guardian.TypeId="dawn.enemy.guardian";
        var targets=new[]{mossling,guardian};
        Vector2 arrival=new(60,0);
        Assert.AreSame(guardian,DawnSession.FindRidgeArrivalGuardian(targets,arrival,_=>true));
        Assert.IsNull(DawnSession.FindRidgeArrivalGuardian(targets,arrival,e=>e.Id!="guardian"));
        guardian.X=68.001;
        Assert.IsNull(DawnSession.FindRidgeArrivalGuardian(targets,arrival,_=>true));
        guardian.X=67;guardian.Defeated=true;
        Assert.IsNull(DawnSession.FindRidgeArrivalGuardian(targets,arrival,_=>true));
        guardian.Defeated=false;guardian.HP=0;
        Assert.IsNull(DawnSession.FindRidgeArrivalGuardian(targets,arrival,_=>true));
    }

    [TestMethod]
    public void ArrivalPromptRejectsOtherAreasAndRequeriesWithoutMutatingData()
    {
        var guardian=Enemy("guardian",44);guardian.TypeId="dawn.enemy.guardian";
        Assert.IsNull(DawnSession.FindRidgeArrivalGuardian(new[]{guardian},new Vector2(43,0),_=>true));
        guardian.X=67;
        string before=JsonSerializer.Serialize(guardian);
        Assert.AreSame(guardian,DawnSession.FindRidgeArrivalGuardian(new[]{guardian},new Vector2(60,0),_=>true));
        Assert.AreEqual(before,JsonSerializer.Serialize(guardian));
        guardian.X=69;
        Assert.IsNull(DawnSession.FindRidgeArrivalGuardian(new[]{guardian},new Vector2(60,0),_=>true));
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

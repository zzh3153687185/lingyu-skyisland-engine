using AuraEngine.Demo.Dawn.Runtime;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass,TestCategory("CI")]
public sealed class DawnHudLayoutTests
{
    private static readonly DawnHudVisibility Normal = new(
        Toolbar:false,DeveloperBadge:false,CombatCard:false,PlacementHint:false,PlacementInfo:false,
        FlightProgress:false,FlightControls:false,QaIndicator:false,QaPaused:false);

    private static bool Overlaps(rect a,rect b) => a.Left<b.Right&&a.Right>b.Left&&a.Top<b.Bottom&&a.Bottom>b.Top;

    private static bool Contains(rect outer,rect inner)
        => inner.Left>=outer.Left&&inner.Top>=outer.Top&&inner.Right<=outer.Right&&inner.Bottom<=outer.Bottom;

    [TestMethod]
    public void CombatCardOnlyReservesItsAreaWhenActuallyVisible()
    {
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(450,110,64,Normal));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(450,110,64,Normal with {CombatCard=true}));
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(450,180,64,Normal with {CombatCard=true}));
    }

    [TestMethod]
    public void PlacementHintAndFlightControlsReserveTheirOwnActiveAreas()
    {
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(500,520,64,Normal));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(500,520,64,Normal with {PlacementHint=true}));
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(500,590,64,Normal with {PlacementHint=true}));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(500,590,64,Normal with {PlacementInfo=true}));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(500,590,64,Normal with {FlightControls=true}));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(500,110,64,Normal with {FlightProgress=true}));
    }

    [TestMethod]
    public void QaIndicatorReservesExpandedAreaOnlyWhenPaused()
    {
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(500,220,64,Normal));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(500,220,64,Normal with {QaIndicator=true,QaPaused=true}));
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(500,220,64,Normal with {QaIndicator=false,QaPaused=true}));
    }

    [TestMethod]
    public void PlayHudLeavesTheCenterClearAndKeepsTheDockEdge()
    {
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(100,80,64,Normal));
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(100,80,64,Normal with {DeveloperBadge=true,Toolbar=true}));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(40,20,64,Normal));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(1000,30,40,Normal with {Toolbar=true}));
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(1000,30,40,Normal));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(1200,200,100,Normal));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(500,625,64,Normal));
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(500,300,64,Normal));
    }

    [TestMethod]
    public void DockHoldsVitalsHotbarActionsAndQuestWithoutCoveringTheCenter()
    {
        Assert.IsFalse(Overlaps(DawnHudLayout.PlayCenterClear,DawnHudLayout.PlayDock));
        Assert.IsFalse(Overlaps(DawnHudLayout.PlayCenterClear,DawnHudLayout.PlayShelf));
        Assert.IsFalse(Overlaps(DawnHudLayout.PlayCenterClear,DawnHudLayout.PlayTitle));
        Assert.IsFalse(Overlaps(DawnHudLayout.PlayDock,DawnHudLayout.PlayShelf));
        Assert.IsFalse(Overlaps(DawnHudLayout.PlayDock,DawnHudLayout.FlightControls));
        Assert.IsFalse(Overlaps(DawnHudLayout.PlayDock,DawnHudLayout.PlacementHint));
        Assert.IsFalse(Overlaps(DawnHudLayout.PlayDock,DawnHudLayout.PlacementInfo));
        Assert.IsFalse(Overlaps(DawnHudLayout.PlayShelf,DawnHudLayout.CombatCard));
        Assert.IsFalse(Overlaps(DawnHudLayout.PlayShelf,DawnHudLayout.FlightProgress));
        Assert.IsTrue(DawnHudLayout.PlayShelf.X>=800);
        Assert.IsTrue(Contains(DawnHudLayout.PlayDock,DawnHudLayout.PlayVitals));
        Assert.IsTrue(Contains(DawnHudLayout.PlayDock,DawnHudLayout.HealthTrack));
        Assert.IsTrue(Contains(DawnHudLayout.PlayDock,DawnHudLayout.PlayBerry));
        Assert.IsTrue(Contains(DawnHudLayout.PlayDock,DawnHudLayout.PlayMedicine));
        Assert.IsTrue(Contains(DawnHudLayout.PlayDock,DawnHudLayout.PlayQuest));
        Assert.IsFalse(Overlaps(DawnHudLayout.PlayVitals,DawnHudLayout.QuickSlot(0)));
        Assert.IsFalse(Overlaps(DawnHudLayout.QuickSlot(DawnHudLayout.QuickSlotCount-1),DawnHudLayout.PlayBerry));
        Assert.IsFalse(Overlaps(DawnHudLayout.PlayBerry,DawnHudLayout.PlayMedicine));
        Assert.IsFalse(Overlaps(DawnHudLayout.PlayMedicine,DawnHudLayout.PlayQuest));
        Assert.IsTrue(DawnHudLayout.PlayVitals.X>=12);
        Assert.IsTrue(DawnHudLayout.PlayQuest.Right<=1280-12);
        Assert.IsTrue(DawnHudLayout.PlayDock.Bottom-DawnHudLayout.PlayQuest.Bottom>=8);
    }

    [TestMethod]
    public void QuickSlotsAndShelfButtonsAreInsideTheirBandsAndDoNotOverlap()
    {
        for(int i=0;i<DawnHudLayout.QuickSlotCount;i++)
        {
            Assert.IsTrue(Contains(DawnHudLayout.PlayDock,DawnHudLayout.QuickSlot(i)));
            for(int j=i+1;j<DawnHudLayout.QuickSlotCount;j++)
                Assert.IsFalse(Overlaps(DawnHudLayout.QuickSlot(i),DawnHudLayout.QuickSlot(j)));
        }
        for(int i=0;i<DawnHudLayout.ShelfButtonCount;i++)
        {
            Assert.IsTrue(Contains(DawnHudLayout.PlayShelf,DawnHudLayout.ShelfButton(i)));
            for(int j=i+1;j<DawnHudLayout.ShelfButtonCount;j++)
                Assert.IsFalse(Overlaps(DawnHudLayout.ShelfButton(i),DawnHudLayout.ShelfButton(j)));
        }
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => DawnHudLayout.QuickSlot(-1));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => DawnHudLayout.ShelfButton(8));
    }

    [TestMethod]
    public void HealthToneAndFillCoverSteadyCautionCriticalAndEmpty()
    {
        Assert.AreEqual(DawnHealthTone.Steady,DawnHudLayout.HealthTone(100));
        Assert.AreEqual(DawnHealthTone.Steady,DawnHudLayout.HealthTone(61));
        Assert.AreEqual(DawnHealthTone.Caution,DawnHudLayout.HealthTone(60));
        Assert.AreEqual(DawnHealthTone.Caution,DawnHudLayout.HealthTone(31));
        Assert.AreEqual(DawnHealthTone.Critical,DawnHudLayout.HealthTone(30));
        Assert.AreEqual(DawnHealthTone.Critical,DawnHudLayout.HealthTone(0));
        Assert.AreEqual(DawnHealthTone.Critical,DawnHudLayout.HealthTone(double.NaN));
        Assert.AreEqual(DawnHudLayout.HealthTrack.Width,DawnHudLayout.HealthFillWidth(100),0.01f);
        Assert.AreEqual(DawnHudLayout.HealthTrack.Width,DawnHudLayout.HealthFillWidth(140),0.01f);
        Assert.AreEqual(DawnHudLayout.HealthTrack.Width*0.30f,DawnHudLayout.HealthFillWidth(30),0.02f);
        Assert.AreEqual(0f,DawnHudLayout.HealthFillWidth(0),0.01f);
        Assert.AreEqual(0f,DawnHudLayout.HealthFillWidth(double.NaN),0.01f);
        Assert.IsTrue(DawnHudLayout.ResourcePresent(120));
        Assert.IsFalse(DawnHudLayout.ResourcePresent(0));
        Assert.IsFalse(DawnHudLayout.ResourcePresent(double.NaN));
    }

    [TestMethod]
    public void ConsumablesAndModalPointerOwnershipFollowTheExistingInputRules()
    {
        Assert.IsTrue(DawnHudLayout.ConsumableAvailable(flying:false,count:4));
        Assert.IsFalse(DawnHudLayout.ConsumableAvailable(flying:false,count:0));
        Assert.IsFalse(DawnHudLayout.ConsumableAvailable(flying:true,count:6));
        Assert.IsTrue(DawnHudLayout.PlayHudTakesPointer(""));
        Assert.IsFalse(DawnHudLayout.PlayHudTakesPointer("pause"));
        Assert.IsFalse(DawnHudLayout.PlayHudTakesPointer("inventory"));
    }

    [TestMethod]
    public void LogicalLayoutScalesUniformlyForTheSupportedWindows()
    {
        Assert.AreEqual(1f,DawnHudLayout.UniformScale(1280,720),0.0001f);
        Assert.AreEqual(1.5f,DawnHudLayout.UniformScale(1920,1080),0.0001f);
        Assert.AreEqual(0.8f,DawnHudLayout.UniformScale(1024,768),0.0001f);
        Assert.AreEqual(DawnHudLayout.QuickSlot(0),DawnHudLayout.QuickSlot(0));
    }
}

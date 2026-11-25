using AuraEngine.Demo.Dawn.Runtime;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass,TestCategory("CI")]
public sealed class DawnHudLayoutTests
{
    private static readonly DawnHudVisibility Normal = new(
        Toolbar:false,DeveloperBadge:false,CombatCard:false,PlacementHint:false,PlacementInfo:false,
        FlightProgress:false,FlightControls:false,QaIndicator:false,QaPaused:false);

    [TestMethod]
    public void DeviceVisibilitySubtractsOnlyTheVisiblePanelOverlap()
    {
        Assert.AreEqual(1f, DawnSession.DeviceVisibleFraction(new(500, 200, 120, 100)));
        Assert.AreEqual(.3f, DawnSession.DeviceVisibleFraction(new(780, 200, 120, 100)), .0001f);
        Assert.AreEqual(.125f, DawnSession.DeviceVisibleFraction(new(1157, 200, 120, 100)), .0001f);
        Assert.AreEqual(0f, DawnSession.DeviceVisibleFraction(new(1300, 200, 120, 100)));
        Assert.AreEqual(.5f, DawnSession.DeviceVisibleFraction(new(-60, 200, 120, 100)));
    }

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
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(500,220,64,Normal with {QaIndicator=true}));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(500,220,64,Normal with {QaIndicator=true,QaPaused=true}));
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(500,220,64,Normal with {QaIndicator=false,QaPaused=true}));
    }

    [TestMethod]
    public void ExistingStaticHudAndCanvasEdgeRulesRemainInForce()
    {
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(100,80,64,Normal));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(1200,200,100,Normal));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(500,625,64,Normal));
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(500,300,64,Normal));
    }

    [TestMethod]
    public void ProductionPanelAndRelocatedQuestKeepWorldLabelsClear()
    {
        var sidePanel = Normal with { Toolbar = false, ProductionPanel = true };
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(790,350,70,sidePanel));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(100,240,64,sidePanel));
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(500,240,64,sidePanel));
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(100,240,64,Normal));
    }
}

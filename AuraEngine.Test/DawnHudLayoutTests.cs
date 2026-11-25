using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Simulation;
using Visibility = AuraEngine.Demo.Dawn.Runtime.DawnSession.DeviceVisibility;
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
    public void DeviceVisibilityRequiresThresholdAndUninterruptedDwell()
    {
        var visibility = new DawnSession.DeviceVisibilityLatch();
        visibility.Reset(.15f, 0);
        Assert.AreEqual(Visibility.Partial, visibility.Current);

        Assert.IsFalse(visibility.Update(.62f, .50));
        Assert.IsFalse(visibility.Update(.66f, 1.00));
        Assert.IsFalse(visibility.Update(.64f, 1.19));
        Assert.IsFalse(visibility.Update(.66f, 1.21));
        Assert.IsFalse(visibility.Update(.66f, 1.40));
        Assert.IsTrue(visibility.Update(.66f, 1.42));
        Assert.AreEqual(Visibility.Visible, visibility.Current);

        Assert.IsFalse(visibility.Update(.56f, 2.00));
        Assert.IsFalse(visibility.Update(.54f, 2.10));
        Assert.IsTrue(visibility.Update(.54f, 2.31));
        Assert.AreEqual(Visibility.Partial, visibility.Current);
    }

    [TestMethod]
    public void FullyHiddenDeviceStaysHiddenUntilItClearsTheReturnThreshold()
    {
        var visibility = new DawnSession.DeviceVisibilityLatch();
        visibility.Reset(.149f, 0);
        Assert.AreEqual(Visibility.Hidden, visibility.Current);
        Assert.IsFalse(visibility.Update(.19f, 1.00));
        Assert.IsFalse(visibility.Update(.20f, 1.10));
        Assert.IsTrue(visibility.Update(.20f, 1.31));
        Assert.AreEqual(Visibility.Partial, visibility.Current);
        Assert.IsFalse(visibility.Update(.10f, 2.00));
        Assert.IsFalse(visibility.Update(.09f, 2.10));
        Assert.IsTrue(visibility.Update(.09f, 2.31));
        Assert.AreEqual(Visibility.Hidden, visibility.Current);
    }

    [TestMethod]
    public void LocatorClickCancelsWhenDraggedOutEvenIfItReturnsBeforeRelease()
    {
        var click = new DawnSession.LocatorClick();
        Assert.IsFalse(click.Update(pressed: true, released: false, overEnabledAnchor: true));
        Assert.IsFalse(click.Update(pressed: false, released: false, overEnabledAnchor: false));
        Assert.IsFalse(click.Update(pressed: false, released: true, overEnabledAnchor: true));
        Assert.IsFalse(click.Update(pressed: true, released: false, overEnabledAnchor: false));
        Assert.IsFalse(click.Update(pressed: false, released: true, overEnabledAnchor: true));
        Assert.IsFalse(click.Update(pressed: true, released: false, overEnabledAnchor: true));
        Assert.IsTrue(click.Update(pressed: false, released: true, overEnabledAnchor: true));
        Assert.IsFalse(click.Update(pressed: false, released: true, overEnabledAnchor: true));
    }

    [TestMethod]
    public void DeviceOrdinalsDistinguishSameTypeRegardlessOfEnumerationOrder()
    {
        var first = new DawnDeviceState { Id = "placed.2", TypeId = "press", EquipmentInstanceId = "press/002" };
        var second = new DawnDeviceState { Id = "placed.1", TypeId = "press", EquipmentInstanceId = "press/005" };
        var otherType = new DawnDeviceState { Id = "placed.3", TypeId = "miner", EquipmentInstanceId = "miner/001" };
        DawnDeviceState[] devices = [second, otherType, first];
        Assert.AreEqual(1, DawnSession.DeviceOrdinal(first, devices));
        Assert.AreEqual(2, DawnSession.DeviceOrdinal(second, devices));
        Assert.AreEqual(1, DawnSession.DeviceOrdinal(otherType, devices));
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

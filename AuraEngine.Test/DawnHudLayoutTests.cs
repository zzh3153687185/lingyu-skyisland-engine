using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Simulation;
using AuraEngine.Framework.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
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
    public void MachineCaptionUsesClearSideWhenNeighbourAndQuestBlockVerticalPositions()
    {
        rect machine = new(310, 300, 80, 80);
        var blocked = new System.Collections.Generic.List<rect> { machine, new(330, 380, 80, 70) };
        var hud = Normal with { ProductionPanel = true };
        var caption = DawnHudLayout.FindWorldCaption(machine, 100, hud, blocked);
        Assert.IsTrue(caption.HasValue);
        Assert.IsTrue(caption.Value.Left > machine.Right);
        blocked.Add(caption.Value);
        Assert.AreNotEqual(caption, DawnHudLayout.FindWorldCaption(machine, 100, hud, blocked));
    }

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
    public void LocatorCanReframeFromAnIslandEdgeWhenEnoughOfTheDeviceWillBeVisible()
    {
        var destination = DawnSession.FindLocatorDestination(new(850, 200, 120, 100),
            new(30, 0), new(30, 0), new(30, 0), 60);
        Assert.IsTrue(destination.HasValue);
        Assert.IsTrue(destination.Value.X > 34.9f && destination.Value.X < 35);
        Assert.IsTrue(DawnMap.IsGround(destination.Value.X, destination.Value.Y));
    }

    [TestMethod]
    public void LocatorDisablesAnAnchorThatStillCannotExposeTheDeviceAtTheIslandEdge()
    {
        Assert.IsNull(DawnSession.FindLocatorDestination(new(900, 200, 120, 100),
            new(34, 0), new(34, 0), new(34, 0), 60));
    }

    [TestMethod]
    public void LocatorUsesPlayerIslandWhenTheFollowCameraIsStillOverWater()
    {
        var destination = DawnSession.FindLocatorDestination(new(850, 200, 120, 100),
            new(30, 0), new(40, 0), new(30, 0), 60);
        Assert.IsTrue(destination.HasValue);
        Assert.IsTrue(DawnMap.IsGround(destination.Value.X, destination.Value.Y));
        Assert.AreEqual(DawnMap.Area(30), DawnMap.Area(destination.Value.X));
    }

    [TestMethod]
    public void LocatorRecognisesMovementTapBetweenKeyboardSnapshots()
    {
        var input = new KeyManager(subscribeToGameLoop: false);
        input.RecordKeyDown(Keys.W);
        input.RecordKeyUp(Keys.W);
        input.AdvanceFrame(default, true, new GameTime(System.TimeSpan.FromMilliseconds(16), System.TimeSpan.FromMilliseconds(16)));
        Assert.IsFalse(input.Hold(Keys.W));
        Assert.IsTrue(DawnSession.LocatorMoveRequested(input));

        input.AdvanceFrame(default, true, new GameTime(System.TimeSpan.FromMilliseconds(32), System.TimeSpan.FromMilliseconds(16)));
        Assert.IsFalse(DawnSession.LocatorMoveRequested(input));
        input.AdvanceFrame(new KeyboardState(Keys.D), true, new GameTime(System.TimeSpan.FromMilliseconds(48), System.TimeSpan.FromMilliseconds(16)));
        input.AdvanceFrame(new KeyboardState(Keys.D), true, new GameTime(System.TimeSpan.FromMilliseconds(64), System.TimeSpan.FromMilliseconds(16)));
        Assert.IsTrue(DawnSession.LocatorMoveRequested(input));
    }

    [TestMethod]
    public void LocatorMotionClampsProgressAndAllowsInstantCompletion()
    {
        Assert.AreEqual(0f, DawnSession.LocatorMotionProgress(-.01, .12, false));
        Assert.AreEqual(.5f, DawnSession.LocatorMotionProgress(.06, .12, false));
        Assert.AreEqual(1f, DawnSession.LocatorMotionProgress(.13, .12, false));
        Assert.AreEqual(1f, DawnSession.LocatorMotionProgress(0, .12, true));
    }

    [TestMethod]
    public void SlidingAnchorOnlyOwnsTheExposedPartOfItsRectangle()
    {
        Assert.IsNull(DawnSession.AnchorHitBounds(new(816, 100, 100, 26)));
        var partlyShown = DawnSession.AnchorHitBounds(new(780, 100, 100, 26));
        Assert.IsTrue(partlyShown.HasValue);
        Assert.AreEqual(36f, partlyShown.Value.Width);
        Assert.AreEqual(816f, partlyShown.Value.Right);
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
    [TestMethod]
    public void CompactStatusReleasesWorldAboveTheRelocatedQuest()
    {
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(100,100,64,Normal));
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(100,164,64,Normal));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(100,164,64,Normal with {ProductionPanel=true}));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(420,24,64,Normal with {Toolbar=true}));
    }

    [TestMethod]
    public void GroundDressingVariationIsStableAndBounded()
    {
        var variants=new System.Collections.Generic.HashSet<int>();
        for(int y=-30;y<30;y++)for(int x=-40;x<40;x++)
        {
            int result=DawnGroundArt.DressingVariant(x,y,4);
            Assert.IsTrue(result>=0&&result<4);
            Assert.AreEqual(result,DawnGroundArt.DressingVariant(x,y,4));
            variants.Add(result);
        }
        Assert.AreEqual(4,variants.Count);
    }

    [TestMethod]
    public void EarlyJourneyLeavesTheFuturePowerReadoutAvailableForWorldLabels()
    {
        var early = Normal with { CompactStatus = true };
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(64,34,48,early));
        Assert.IsTrue(DawnHudLayout.DeviceLabelAvoidsHud(64,100,48,early));
        Assert.IsFalse(DawnHudLayout.DeviceLabelAvoidsHud(64,100,48,Normal));
    }

    [TestMethod]
    public void EveryConfiguredJourneyConditionHasAPlayerFacingInstruction()
    {
        var catalog = DawnCatalog.LoadCsvDirectory(Path.Combine(DawnLaunchProtocolTests.RepositoryRoot(), "AuraEngine.Test", "Fixtures", "Dawn"));
        foreach (var condition in catalog.Quests.Values.SelectMany(quest => quest.Conditions))
        {
            string key = "JourneyStep_" + condition.EventKind + "_" + condition.Target;
            Assert.AreNotEqual(key, DawnText.Get(key), key);
        }
    }
}

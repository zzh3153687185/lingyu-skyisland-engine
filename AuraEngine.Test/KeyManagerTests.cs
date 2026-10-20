using AuraEngine.Framework.Input;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class KeyManagerTests
{
    private static readonly GameTime FrameTime = new(TimeSpan.Zero, TimeSpan.FromMilliseconds(16));
    private static void Frame(KeyManager input, params Keys[] held) => input.AdvanceFrame(new KeyboardState(held), true, FrameTime);

    [TestMethod]
    [DataRow(Keys.E)]
    [DataRow(Keys.Space)]
    [DataRow(Keys.Escape)]
    public void CompleteShortTapBetweenFramesIsReportedOnceWithoutFakeHold(Keys key)
    {
        KeyManager input = new(false);
        input.RecordKeyDown(key);
        input.RecordKeyUp(key);
        Frame(input);
        Assert.IsTrue(input.OnPress(key));
        Assert.IsTrue(input.OnPress(key), "Reading a frame edge is non-consuming for existing callers.");
        Assert.IsFalse(input.Hold(key));
        Frame(input);
        Assert.IsFalse(input.OnPress(key));
    }

    [TestMethod]
    public void AutoRepeatDoesNotCreateMorePressesWhileHoldRemainsReal()
    {
        KeyManager input = new(false);
        input.RecordKeyDown(Keys.E);
        Frame(input, Keys.E);
        Assert.IsTrue(input.OnPress(Keys.E));
        Assert.IsTrue(input.Hold(Keys.E));
        input.RecordKeyDown(Keys.E);
        input.RecordKeyDown(Keys.E);
        Frame(input, Keys.E);
        Assert.IsFalse(input.OnPress(Keys.E));
        Assert.IsTrue(input.Hold(Keys.E));
        input.RecordKeyUp(Keys.E);
        Frame(input);
        Assert.IsFalse(input.Hold(Keys.E));
    }

    [TestMethod]
    public void ReleaseAndPressAgainBetweenHeldSamplesIsANewPhysicalPress()
    {
        KeyManager input = new(false);
        input.RecordKeyDown(Keys.E);
        Frame(input, Keys.E);
        input.RecordKeyUp(Keys.E);
        input.RecordKeyDown(Keys.E);
        Frame(input, Keys.E);
        Assert.IsTrue(input.OnPress(Keys.E));
        Frame(input, Keys.E);
        Assert.IsFalse(input.OnPress(Keys.E));
    }

    [TestMethod]
    public void BufferedSpaceTapAlsoPressesAlternateIdentityWithoutHoldingIt()
    {
        KeyManager input = new(false);
        input.RecordKeyDown(Keys.Space);
        input.RecordKeyUp(Keys.Space);
        Frame(input);
        Assert.IsTrue(input.OnPress(KeyIdentity.Alternate));
        Assert.IsFalse(input.Hold(KeyIdentity.Alternate));
        Frame(input);
        Assert.IsFalse(input.OnPress(KeyIdentity.Alternate));
    }

    [TestMethod]
    public void SecondBoundKeyDoesNotRetriggerAnAlreadyHeldIdentity()
    {
        KeyManager input = new(false);
        input.RecordKeyDown(Keys.Enter);
        Frame(input, Keys.Enter);
        Assert.IsTrue(input.OnPress(KeyIdentity.Confirm));
        input.RecordKeyDown(Keys.Z);
        Frame(input, Keys.Enter, Keys.Z);
        Assert.IsTrue(input.OnPress(Keys.Z));
        Assert.IsTrue(input.Hold(KeyIdentity.Confirm));
        Assert.IsFalse(input.OnPress(KeyIdentity.Confirm));
    }

    [TestMethod]
    public void FocusLossDropsPendingEdgesAndIgnoresBackgroundKeys()
    {
        KeyManager input = new(false);
        input.RecordKeyDown(Keys.Space);
        input.SetFocus(false);
        input.RecordKeyDown(Keys.E);
        input.AdvanceFrame(new KeyboardState(Keys.Space, Keys.E), false, FrameTime);
        Assert.IsFalse(input.OnPress(Keys.Space));
        Assert.IsFalse(input.Hold(Keys.Space));
        Assert.IsFalse(input.OnPress(KeyIdentity.Alternate));
        input.SetFocus(true);
        Frame(input);
        Assert.IsFalse(input.OnPress(Keys.E));
    }

    [TestMethod]
    public void ActivationHeldKeyMustReleaseBeforeBecomingAnAction()
    {
        KeyManager input = new(false);
        input.SetFocus(false);
        input.SetFocus(true, new KeyboardState(Keys.Space));
        input.RecordKeyDown(Keys.Space); // OS repeat after focus returns.
        Frame(input, Keys.Space);
        Assert.IsFalse(input.OnPress(Keys.Space));
        Assert.IsFalse(input.OnPress(KeyIdentity.Alternate));
        Assert.IsTrue(input.Hold(Keys.Space));
        input.RecordKeyUp(Keys.Space);
        Frame(input);
        input.RecordKeyDown(Keys.Space);
        input.RecordKeyUp(Keys.Space);
        Frame(input);
        Assert.IsTrue(input.OnPress(Keys.Space));
        Assert.IsTrue(input.OnPress(KeyIdentity.Alternate));
        Assert.IsFalse(input.Hold(Keys.Space));
    }

    [TestMethod]
    public void SnapshotFallbackPreservesExistingHeldKeyAndIdentityTransitions()
    {
        KeyManager input = new(false);
        Frame(input, Keys.Left);
        Assert.IsTrue(input.OnPress(Keys.Left));
        Assert.IsTrue(input.OnPress(KeyIdentity.Left));
        Frame(input, Keys.Left);
        Assert.IsFalse(input.OnPress(Keys.Left));
        Assert.IsTrue(input.Hold(KeyIdentity.Left));
        Frame(input);
        Assert.IsFalse(input.Hold(KeyIdentity.Left));
    }

    [TestMethod]
    public void DiagnosticsDistinguishRawRepeatEventsFromFrameEdgesAndReturnCopies()
    {
        KeyManager input = new(false);
        input.RecordKeyDown(Keys.E);
        input.RecordKeyDown(Keys.E);
        input.RecordKeyUp(Keys.E);
        Frame(input);
        var snapshot = input.CaptureDiagnostics();
        Assert.IsFalse(snapshot.Attached);
        Assert.AreEqual(2L, snapshot.KeyDownCount);
        Assert.AreEqual(1L, snapshot.KeyUpCount);
        Assert.AreEqual(1L, snapshot.FrameCount);
        Assert.AreEqual("E", snapshot.LastKey);
        Assert.AreEqual("up", snapshot.LastEvent);
        Assert.AreEqual(1, snapshot.RecentEdges.Length);
        Assert.AreEqual("1:E", snapshot.RecentEdges[0]);
        snapshot.CurrentPressed[0] = "tampered copy";
        snapshot.RecentEdges[0] = "tampered history";
        Assert.AreEqual("E", input.CaptureDiagnostics().CurrentPressed[0]);
        Assert.AreEqual("1:E", input.CaptureDiagnostics().RecentEdges[0]);
        Frame(input);
        Assert.AreEqual(0, input.CaptureDiagnostics().CurrentPressed.Length);
        Assert.AreEqual(1L, input.CaptureDiagnostics().LastEdgeFrame);
    }
}

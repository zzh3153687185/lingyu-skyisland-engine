using AuraEngine.Demo.Dawn.Runtime;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnAttackMotionTests
{
    [TestMethod]
    [DataRow(1f, 0f, 0)]
    [DataRow(0f, 1f, 1)]
    [DataRow(-1f, 0f, 2)]
    [DataRow(0f, -1f, 3)]
    public void SwingUsesTheFacingSpriteAndReturnsToIdle(float x, float y, int direction)
    {
        vec2 facing = new(x, y);
        var start = DawnAttackMotion.Sample(facing, DawnAttackMotion.Duration, armed: true);
        var strike = DawnAttackMotion.Sample(facing, DawnAttackMotion.Duration * .55f, armed: true);
        var recovered = DawnAttackMotion.Sample(facing, 0, armed: true);
        Assert.AreEqual(direction, strike.Direction);
        Assert.AreNotEqual(start.BodyFrame, strike.BodyFrame);
        Assert.IsTrue((start.Hand - strike.Hand).Length() > .2f);
        Assert.IsTrue(strike.TrailOpacity > 0);
        Assert.AreEqual(0, recovered.BodyFrame);
        Assert.AreEqual(0f, recovered.TrailOpacity);
    }

    [TestMethod]
    public void AnUnarmedStrikeUsesTheSameArmWithoutDrawingABlade()
    {
        var armed = DawnAttackMotion.Sample(vec2.UnitX, .15f, armed: true);
        var bare = DawnAttackMotion.Sample(vec2.UnitX, .15f, armed: false);
        Assert.AreEqual(armed.Hand, bare.Hand);
        Assert.IsTrue((armed.WeaponTip - armed.Hand).Length() > .4f);
        Assert.IsTrue((bare.WeaponTip - bare.Hand).Length() < .1f);
    }
}

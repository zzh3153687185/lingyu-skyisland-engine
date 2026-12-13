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
    public void SpriteSheetPlaysEachPoseInTheFacingRowThenClears(float x, float y, int direction)
    {
        vec2 facing = new(x, y);
        int first = direction * 4;
        Assert.AreEqual(first, DawnAttackMotion.SpriteIndex(facing, DawnAttackMotion.Duration, DawnAttackStyle.Unarmed));
        Assert.AreEqual(first + 1, DawnAttackMotion.SpriteIndex(facing, .25f, DawnAttackStyle.Unarmed));
        Assert.AreEqual(first + 2, DawnAttackMotion.SpriteIndex(facing, .16f, DawnAttackStyle.Unarmed));
        Assert.AreEqual(first + 3, DawnAttackMotion.SpriteIndex(facing, .04f, DawnAttackStyle.Unarmed));
        Assert.AreEqual(-1, DawnAttackMotion.SpriteIndex(facing, 0, DawnAttackStyle.Unarmed));
    }

    [TestMethod]
    public void WeaponsUseTheirOwnRowsOfTheSameSizedSheet()
    {
        Assert.AreEqual(17, DawnAttackMotion.SpriteIndex(vec2.UnitX, .25f, DawnAttackStyle.StoneBlade));
        Assert.AreEqual(47, DawnAttackMotion.SpriteIndex(-vec2.UnitY, .04f, DawnAttackStyle.CopperBlade));
    }
}

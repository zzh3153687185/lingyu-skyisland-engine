using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Simulation;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public class DawnClaimReceiptTests
{
    [TestMethod]
    public void IdentifiesOnlyTheSlotThatActuallyGainedCopper()
    {
        DawnItemStack Copper(long count) => new() { ItemId = "copper", Amount = count };
        var before = new DawnInventorySnapshot { Slots = [Copper(9), null, Copper(2)] };
        var after = new DawnInventorySnapshot { Slots = [Copper(9), null, Copper(3)] };
        Assert.AreEqual(2, DawnSession.SingleClaimSlot(before, after, "copper"));
        after.Slots[1] = Copper(1);
        Assert.AreEqual(-1, DawnSession.SingleClaimSlot(before, after, "copper"));
        Assert.AreEqual(-1, DawnSession.SingleClaimSlot(before, before, "copper"));
    }
}

using AuraEngine.Demo.Dawn.Runtime;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnStoryPresentationTests
{
    [TestMethod]
    [DataRow("DialogueWake", "岚伯", true)]
    [DataRow("DialogueBook", "岚伯", true)]
    [DataRow("DialogueHome", "岚伯", true)]
    [DataRow("DialoguePower", "岚伯", true)]
    [DataRow("DialogueFlight", "岚伯", true)]
    [DataRow("DialogueSeal", "岚伯", true)]
    [DataRow("DialogueArrival", "守门人", false)]
    [DataRow("DialogueGuardian", "主角", false)]
    [DataRow("DialogueTalisman", "残简", false)]
    public void SpeakerAndInstructionReconstructTheAuthoredDialogue(string key, string speaker, bool elder)
    {
        var page = DawnStoryPage.Read(key);
        Assert.AreEqual(speaker, page.Speaker);
        Assert.AreEqual(elder, page.IsElder);
        string instruction = page.Guidance.Length == 0 ? string.Empty : "\n\n" + page.Guidance;
        Assert.AreEqual(DawnText.Get(key).Replace("\r", ""), speaker + "：" + page.Narrative + instruction);
    }

    [TestMethod]
    [DataRow("DialogueBookTaken", "book-v1.png")]
    [DataRow("DialogueKey", "ancient-key-v1.png")]
    public void FoundObjectKeepsQuotedTextAndIllustratesTheActualDiscovery(string key, string image)
    {
        var page = DawnStoryPage.Read(key);
        Assert.AreEqual(DawnText.Get("ExhibitNarration"), page.Speaker);
        StringAssert.EndsWith(page.Illustration!, image);
        Assert.AreEqual(DawnText.Get(key).Replace("\r", ""), page.Narrative + "\n\n" + page.Guidance);
    }

    [TestMethod]
    public void CrossingAlwaysReachesTheSameArrivalWithOrWithoutMotion()
    {
        var before = DawnCrossingShot.Sample(-1, false);
        Assert.AreEqual(1f, before.Talisman);
        Assert.AreEqual(0f, before.Vista);
        for (int tick = 1; tick <= 100; tick++)
        {
            float time = tick / 100f;
            var shot = DawnCrossingShot.Sample(time, false);
            var steady = DawnCrossingShot.Sample(time, true);
            Assert.IsTrue(shot.Vista >= before.Vista && shot.Talisman <= before.Talisman);
            Assert.AreEqual(shot.Arrival, steady.Arrival);
            Assert.AreEqual(1f, steady.GateScale);
            Assert.AreEqual(steady.Arrival ? 1f : 0f, steady.Vista);
            before = shot;
        }
        Assert.IsTrue(before.Arrival);
        Assert.AreEqual(1f, before.Vista);
        Assert.AreEqual(0f, before.Talisman);
    }
}

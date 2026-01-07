using AuraEngine.Profile;

namespace AuraEngine.Test;

[TestClass]
public class CreateSampleMod
{
    [TestMethod]
    public void Create()
    {
        ModConfig.CreateSampleMod(
            "TestMod",
            "New Settings",
            "1.0.0.0",
            "T-mas",
            "Add two new settings in setting panel"
        );
    }
}

using AuraEngine.Demo.Dawn.Simulation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text.Json;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnPlacementPreviewTests
{
    private static readonly IReadOnlyDictionary<string,long> Empty=new Dictionary<string,long>();
    private static DawnSimulation Create()
    {
        for(var directory=new DirectoryInfo(AppContext.BaseDirectory);directory is not null;directory=directory.Parent)
        {
            string path=Path.Combine(directory.FullName,"AuraEngine.Test","Fixtures","Dawn");
            if(!File.Exists(Path.Combine(path,"items.csv")))continue;
            var catalog=DawnCatalog.LoadCsvDirectory(path);return new(catalog,new DawnInventory(catalog));
        }
        throw new DirectoryNotFoundException("Dawn placement fixtures were not found.");
    }
    private static void Give(DawnSimulation sim,string item,long amount=1)
        =>Assert.IsTrue(sim.Inventory.TryExchange(Empty,new Dictionary<string,long>{{item,amount}}).Success);
    private static string State(DawnSimulation sim)=>JsonSerializer.Serialize(sim.CaptureState());

    [TestMethod]
    public void RepeatedSuccessfulPreviewNeverConsumesPackedDeviceAndActualPlacementConsumesExactlyOne()
    {
        var sim=Create();Give(sim,"dawn.furnace",2);string before=State(sim);
        for(int i=0;i<20;i++)Assert.IsTrue(sim.CheckPlaceDevice("dawn.device.furnace","planned",0,0,"dawn.homestead").Success);
        Assert.AreEqual(before,State(sim));
        Assert.AreEqual(2L,sim.Inventory.Count("dawn.furnace"));
        Assert.IsTrue(sim.TryPlaceDevice("dawn.device.furnace","planned",0,0,"dawn.homestead").Success);
        Assert.AreEqual(1L,sim.Inventory.Count("dawn.furnace"));
        Assert.IsTrue(sim.State.Devices.ContainsKey("planned"));
    }

    [TestMethod]
    [DataRow("missing_material")]
    [DataRow("occupied")]
    [DataRow("requires_ore")]
    [DataRow("technology_locked")]
    [DataRow("duplicate_id")]
    public void PreviewAndCommitShareRealRejectionsAndRejectedAttemptPreservesState(string expected)
    {
        var sim=Create();string type="dawn.device.furnace",id="planned";bool ore=true;
        if(expected!="missing_material")Give(sim,"dawn.furnace",2);
        if(expected is "occupied" or "duplicate_id")
        {
            Assert.IsTrue(sim.TryPlaceDevice(type,"existing",0,0,"dawn.homestead").Success);
            if(expected=="duplicate_id")id="existing";
        }
        if(expected is "requires_ore" or "technology_locked")
        {
            type="dawn.device.miner";Give(sim,"dawn.miner");
            if(expected=="requires_ore"){sim.State.UnlockedTech.Add("dawn.tech.automation");ore=false;}
        }
        string before=State(sim);
        var preview=sim.CheckPlaceDevice(type,id,0,0,"dawn.homestead",onCopperDeposit:ore);
        Assert.IsFalse(preview.Success);Assert.AreEqual(expected,preview.Code);
        Assert.AreEqual(before,State(sim));
        var actual=sim.TryPlaceDevice(type,id,0,0,"dawn.homestead",onCopperDeposit:ore);
        Assert.AreEqual(preview.Code,actual.Code);Assert.IsFalse(actual.Success);
        Assert.AreEqual(before,State(sim));
    }
}

using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Simulation;
using Microsoft.Xna.Framework;

namespace AuraEngine.Test;

[TestClass,TestCategory("CI")]
public sealed class DawnNearbyDeviceTests
{
    private static DawnCatalog Catalog()=>DawnCatalog.LoadCsvDirectory(Path.Combine(DawnLaunchProtocolTests.RepositoryRoot(),"AuraEngine.Test","Fixtures","Dawn"));
    private static DawnDeviceState Device(string id,string type,int x,int y)=>new(){Id=id,TypeId="dawn.device."+type,X=x,Y=y};

    [TestMethod]
    public void LiveRegressionSelectsCloserMinerEvenWhenFurnaceTopLeftIsCloser()
    {
        var furnace=Device("furnace","furnace",15,-4);var miner=Device("miner","miner",12,-4);
        var player=new Vector2(13.710293f,-1.5963404f);
        Assert.AreEqual("miner",DawnSession.FindNearestDevice(new[]{furnace,miner},Catalog(),player));
        Assert.AreEqual("miner",DawnSession.FindNearestDevice(new[]{miner,furnace},Catalog(),player));
    }

    [TestMethod]
    [DataRow(2.999f,true)]
    [DataRow(3f,false)]
    [DataRow(3.001f,false)]
    public void ExistingStrictThreeTileCentreBoundaryIsUnchanged(float distance,bool eligible)
    {
        var device=Device("furnace","furnace",-1,-1);
        Assert.AreEqual(eligible,DawnSession.FindNearestDevice(new[]{device},Catalog(),new(distance,0)) is not null);
    }

    [TestMethod]
    public void EqualCentresDistancesUseStableOrdinalIdWithoutDependingOnSaveEnumeration()
    {
        var left=Device("z-left","furnace",-2,-1);var right=Device("a-right","miner",0,-1);
        Assert.AreEqual("a-right",DawnSession.FindNearestDevice(new[]{left,right},Catalog(),new(0,2)));
        Assert.AreEqual("a-right",DawnSession.FindNearestDevice(new[]{right,left},Catalog(),new(0,2)));
    }

    [TestMethod]
    public void NoDevicesStillReturnsNoInteraction()
        =>Assert.IsNull(DawnSession.FindNearestDevice(Array.Empty<DawnDeviceState>(),Catalog(),Vector2.Zero));
}

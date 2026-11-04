using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;
using System.Text.Json;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnFlightEnergyTests
{
    private static DawnCatalog Catalog()
    {
        for(var directory=new DirectoryInfo(AppContext.BaseDirectory);directory is not null;directory=directory.Parent)
        {
            string path=Path.Combine(directory.FullName,"AuraEngine.Test","Fixtures","Dawn");
            if(File.Exists(Path.Combine(path,"checkpoints.csv")))return DawnCatalog.LoadCsvDirectory(path);
        }
        throw new DirectoryNotFoundException("Dawn flight fixtures were not found.");
    }

    private static void Give(DawnSimulation sim,string item)
        =>Assert.IsTrue(sim.Inventory.TryExchange(new Dictionary<string,long>(),new Dictionary<string,long>{{item,1}}).Success);

    private static DawnSimulation Create(bool fireTuned)
    {
        var catalog=Catalog();
        var sim=new DawnSimulation(catalog,new DawnInventory(catalog));
        Give(sim,"dawn.glider");Give(sim,"dawn.spirit_battery");
        Tune(sim,fireTuned);
        return sim;
    }

    private static void Tune(DawnSimulation sim,bool fireTuned)
    {
        if(!fireTuned)return;
        Give(sim,"dawn.spirit_crystal");
        Assert.IsTrue(sim.TryTuneGliderWithFire().Success);
        Assert.IsTrue(sim.IsGliderFireTuned);
    }

    private static string State(DawnSimulation sim)=>JsonSerializer.Serialize(sim.CaptureState());

    [TestMethod]
    [DataRow(false,29.0,"battery_empty")]
    [DataRow(false,30.0,"battery_return_reserve")]
    [DataRow(false,59.999,"battery_return_reserve")]
    [DataRow(true,35.0,"battery_empty")]
    [DataRow(true,36.0,"battery_return_reserve")]
    [DataRow(true,71.999,"battery_return_reserve")]
    public void OutboundRejectsInsufficientReturnReserveWithoutSpendingOrStoppingCharging(bool fireTuned,double energy,string error)
    {
        var sim=Create(fireTuned);sim.State.BatteryEnergy=energy;
        sim.SetBatteryCharging(true,"dawn.main",10,-3);
        string before=State(sim);
        Assert.AreEqual(error,sim.CheckFlightEnergy(requireReturnReserve:true).Code);
        var result=sim.TryReserveFlightEnergy(requireReturnReserve:true);
        Assert.IsFalse(result.Success);Assert.AreEqual(error,result.Code);
        Assert.AreEqual(before,State(sim),"A denied departure changed energy, inventory, charging or progress.");
    }

    [TestMethod]
    [DataRow(false,30.0)]
    [DataRow(true,36.0)]
    public void ExactlyRoundTripPassesReadOnlyChecksAndReservesOnlyOneWay(bool fireTuned,double cost)
    {
        var sim=Create(fireTuned);sim.State.BatteryEnergy=2*cost;
        sim.SetBatteryCharging(true,"dawn.main",10,-3);
        Assert.AreEqual(cost,sim.FlightEnergyCost);
        string before=State(sim);
        for(int i=0;i<20;i++)Assert.IsTrue(sim.CheckFlightEnergy(requireReturnReserve:true).Success);
        Assert.AreEqual(before,State(sim),"Drawing the departure UI must not reserve energy.");
        Assert.IsTrue(sim.TryReserveFlightEnergy(requireReturnReserve:true).Success);
        Assert.AreEqual(cost,sim.State.BatteryEnergy);
        Assert.IsFalse(sim.State.ChargingBattery);
        Assert.AreEqual(1L,sim.Inventory.Count("dawn.glider"));
        Assert.AreEqual(1L,sim.Inventory.Count("dawn.spirit_battery"));
    }

    [TestMethod]
    [DataRow(false,30.0)]
    [DataRow(true,36.0)]
    public void RidgeReturnNeedsOnlySingleJourneyEnergy(bool fireTuned,double cost)
    {
        var sim=Create(fireTuned);sim.State.BatteryEnergy=cost;
        Assert.IsTrue(sim.CheckFlightEnergy().Success);
        Assert.IsTrue(sim.TryReserveFlightEnergy().Success);
        Assert.AreEqual(0.0,sim.State.BatteryEnergy);
        Assert.IsFalse(sim.TryReserveFlightEnergy().Success,"An empty battery must not create another flight.");
    }

    [TestMethod]
    [DataRow(false,30.0)]
    [DataRow(true,36.0)]
    public void MinimumRoundTripCannotAbortTheLastReturnIntoAStrandedRidgeLanding(bool fireTuned,double cost)
    {
        var sim=Create(fireTuned);sim.State.BatteryEnergy=2*cost;
        Assert.IsTrue(sim.TryReserveFlightEnergy(requireReturnReserve:true).Success);
        Assert.IsTrue(sim.CheckFlightAbortReturn(requireAnotherFlightAfterLanding:false).Success,"Main departure must retain the ordinary abort route.");
        Assert.AreEqual(cost,sim.CaptureState().BatteryEnergy,"Landing the outbound commits its existing fare.");
        Assert.IsTrue(sim.TryReserveFlightEnergy().Success);
        Assert.AreEqual(0.0,sim.State.BatteryEnergy);
        string before=State(sim);
        for(int i=0;i<20;i++)
        {
            var check=sim.CheckFlightAbortReturn(requireAnotherFlightAfterLanding:true);
            Assert.IsFalse(check.Success);Assert.AreEqual("flight_abort_stranding",check.Code);
        }
        Assert.AreEqual(before,State(sim),"A denied turn-back reserved/refunded energy or changed the journey state.");
        var interrupted=sim.CaptureInterruptedFlightState(cost);
        Assert.AreEqual(cost,interrupted.BatteryEnergy,"Denying turn-back must not remove the existing interruption refund.");
        Assert.AreEqual(before,State(sim),"Preparing a save must not refund the running return.");
        var catalog=Catalog();var resumed=new DawnSimulation(catalog,new DawnInventory(catalog),interrupted);
        Assert.IsTrue(resumed.TryReserveFlightEnergy().Success,"An interrupted last return must still be recoverable from the ridge.");
        Assert.AreEqual(0.0,resumed.State.BatteryEnergy);
    }

    [TestMethod]
    [DataRow(false,30.0)]
    [DataRow(true,36.0)]
    public void RidgeReturnWithOneRemainingFareMayAbortAndStillAffordItsNextHomewardFlight(bool fireTuned,double cost)
    {
        var sim=Create(fireTuned);sim.State.BatteryEnergy=2*cost;
        Assert.IsTrue(sim.TryReserveFlightEnergy().Success);
        string before=State(sim);
        for(int i=0;i<20;i++)Assert.IsTrue(sim.CheckFlightAbortReturn(requireAnotherFlightAfterLanding:true).Success);
        Assert.AreEqual(before,State(sim),"Checking a permitted turn-back must not charge another fare.");
        var landed=sim.CaptureState(); // A completed abort keeps the first reservation spent.
        Assert.AreEqual(cost,landed.BatteryEnergy);
        var catalog=Catalog();var afterLanding=new DawnSimulation(catalog,new DawnInventory(catalog),landed);
        Assert.IsTrue(afterLanding.TryReserveFlightEnergy().Success);
        Assert.AreEqual(0.0,afterLanding.State.BatteryEnergy,"Exactly one further fare must suffice after the ridge landing.");
    }

    [TestMethod]
    [DataRow(false,29.999)]
    [DataRow(true,35.999)]
    public void TurnBackDoesNotRoundAFractionallyMissingHomewardFareUpToEnough(bool fireTuned,double remaining)
    {
        var sim=Create(fireTuned);sim.State.BatteryEnergy=remaining;
        sim.SetBatteryCharging(false,"dawn.ridge",60,0);string before=State(sim);
        Assert.IsFalse(sim.CheckFlightAbortReturn(requireAnotherFlightAfterLanding:true).Success);
        Assert.AreEqual(before,State(sim));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void MainDepartureMayBeTheAbortDestinationEvenWithZeroRemainingEnergy(bool fireTuned)
    {
        var sim=Create(fireTuned);sim.State.BatteryEnergy=0;string before=State(sim);
        for(int i=0;i<20;i++)Assert.IsTrue(sim.CheckFlightAbortReturn(requireAnotherFlightAfterLanding:false).Success);
        Assert.AreEqual(before,State(sim),"Returning to powered home must neither require another fare nor create energy.");
    }

    [TestMethod]
    public void MissingEquipmentStillRejectsEvenWithFullReturnReserve()
    {
        var catalog=Catalog();var sim=new DawnSimulation(catalog,new DawnInventory(catalog));
        Give(sim,"dawn.glider");sim.State.BatteryEnergy=DawnSimulation.BatteryCapacity;
        string before=State(sim);
        Assert.AreEqual("missing_flight_equipment",sim.CheckFlightEnergy(true).Code);
        Assert.IsFalse(sim.TryReserveFlightEnergy(true).Success);
        Assert.AreEqual(before,State(sim));
    }

    [TestMethod]
    [DataRow(false,30.0)]
    [DataRow(true,36.0)]
    public void InterruptedSnapshotRestoresOnlyCurrentReservationWithoutMutatingLiveOrAliasing(bool fireTuned,double cost)
    {
        var sim=Create(fireTuned);sim.State.BatteryEnergy=2*cost;
        Assert.IsTrue(sim.TryReserveFlightEnergy(true).Success);
        string live=State(sim);
        var first=sim.CaptureInterruptedFlightState(cost);
        var second=sim.CaptureInterruptedFlightState(cost);
        Assert.AreEqual(2*cost,first.BatteryEnergy);Assert.AreEqual(2*cost,second.BatteryEnergy);
        Assert.AreEqual(live,State(sim),"Repeated saves refunded the running flight.");
        first.Inventory.Slots.Clear();first.BatteryEnergy=0;
        Assert.AreEqual(live,State(sim),"The saved snapshot aliases live inventory or energy.");
        Assert.AreEqual(cost,sim.CaptureState().BatteryEnergy,"Committing a landing must retain the actual one-way charge.");
    }

    [TestMethod]
    [DataRow(false,30.0)]
    [DataRow(true,36.0)]
    public void RealMainAndBackupKeepReturnFromZeroEnergyRecoverableWithoutRepeatedRefund(bool fireTuned,double cost)
    {
        var catalog=Catalog();using var temp=new TempSave();
        var store=new DawnSaveStore(temp.SavePath,catalog);
        var state=DawnCheckpoints.Create("dawn.flight_ready",catalog);
        var sim=new DawnSimulation(catalog,new DawnInventory(catalog),state.Simulation);
        Tune(sim,fireTuned);sim.State.BatteryEnergy=2*cost;
        state.PlayerX=27;state.PlayerY=0;state.RegionId=DawnMap.Region(27,0);
        Assert.IsTrue(sim.TryReserveFlightEnergy(true).Success);
        for(int i=0;i<2;i++)
        {
            state.Simulation=sim.CaptureInterruptedFlightState(cost);store.Save(state);
            Assert.AreEqual(2*cost,store.Load().Simulation.BatteryEnergy);
            Assert.AreEqual(27.0,store.Load().PlayerX);
            Assert.AreEqual(cost,sim.State.BatteryEnergy);
        }
        Assert.AreEqual(2*cost,store.LoadBackup().Simulation.BatteryEnergy);

        // Actual arrival commits the first charge. No fallback entry is a partial
        // refund instruction: each file holds its own complete player/battery state.
        state.PlayerX=60;state.PlayerY=0;state.RegionId="dawn.ridge";state.RidgeArrived=true;
        sim.RecordGameplayEvent("flight_arrival","dawn.ridge");
        state.Simulation=sim.CaptureState();store.Save(state);
        Assert.AreEqual(cost,store.Load().Simulation.BatteryEnergy);
        Assert.AreEqual(2*cost,store.LoadBackup().Simulation.BatteryEnergy);

        // Last possible return spends the remaining energy in the live simulation.
        // Closing before its landing must recover at the ridge with one return fee,
        // not with an empty battery and not with a free full battery.
        Assert.IsTrue(sim.TryReserveFlightEnergy().Success);
        Assert.AreEqual(0.0,sim.State.BatteryEnergy);
        for(int i=0;i<3;i++)
        {
            state.Simulation=sim.CaptureInterruptedFlightState(cost);store.Save(state);
            Assert.AreEqual(0.0,sim.State.BatteryEnergy);
            Assert.AreEqual(cost,store.Load().Simulation.BatteryEnergy);
        }
        Assert.AreEqual(cost,store.LoadBackup().Simulation.BatteryEnergy);
        Assert.AreEqual(60.0,store.LoadBackup().PlayerX);

        File.WriteAllText(store.MainPath,"{interrupted main");
        Assert.ThrowsException<InvalidDataException>(()=>store.Load());
        var recovered=store.LoadBackup();store.Save(recovered);
        Assert.IsNotNull(store.LastRecoveryArchivePath);
        for(int i=0;i<3;i++)
        {
            var loaded=store.Load();
            Assert.AreEqual(cost,loaded.Simulation.BatteryEnergy,"A later load applied a second refund.");
            Assert.AreEqual(60.0,loaded.PlayerX);store.Save(loaded);
        }
        var resumed=new DawnSimulation(catalog,new DawnInventory(catalog),store.Load().Simulation);
        Assert.IsTrue(resumed.TryReserveFlightEnergy().Success);
        Assert.AreEqual(0.0,resumed.State.BatteryEnergy,"The recovered return must still pay its normal cost.");
    }

    [TestMethod]
    [DataRow(-30.0)]
    [DataRow(0.0)]
    [DataRow(31.0)]
    [DataRow(double.NaN)]
    public void InvalidSnapshotReservationCannotChangeLiveEnergy(double reserved)
    {
        var sim=Create(false);sim.State.BatteryEnergy=30;string before=State(sim);
        Assert.ThrowsException<ArgumentOutOfRangeException>(()=>sim.CaptureInterruptedFlightState(reserved));
        Assert.AreEqual(before,State(sim));
    }

    private sealed class TempSave : IDisposable
    {
        private readonly string _directory=Path.Combine(Path.GetTempPath(),"AuraEngineDawnFlight-"+Guid.NewGuid().ToString("N"));
        public string SavePath=>Path.Combine(_directory,"journey.json");
        public void Dispose()
        {
            string target=Path.GetFullPath(_directory);
            string expected=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar+"AuraEngineDawnFlight-";
            if(!target.StartsWith(expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Refusing to clean a non-test directory.");
            if(Directory.Exists(target))Directory.Delete(target,recursive:true);
        }
    }
}

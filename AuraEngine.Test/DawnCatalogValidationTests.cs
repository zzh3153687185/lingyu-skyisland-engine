using AuraEngine.Demo.Dawn.Simulation;

namespace AuraEngine.Test;

[TestClass]
[TestCategory("CI")]
public sealed class DawnCatalogValidationTests
{
    private static DawnCatalog Catalog()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "AuraEngine.Test", "Fixtures", "Dawn");
            if (File.Exists(Path.Combine(path, "items.csv"))) return DawnCatalog.LoadCsvDirectory(path);
        }
        throw new DirectoryNotFoundException("Cannot locate Dawn fixtures.");
    }

    [TestMethod]
    public void ReviewedDevicesAllowZeroPortsAndZeroPower()
    {
        var collector = Catalog().Devices["dawn.device.spirit_collector"];
        Assert.AreEqual(0, collector.InputPorts);
        Assert.AreEqual(0, collector.OutputPorts);
        Assert.AreEqual(0d, collector.PowerPerSecond);
    }

    [TestMethod]
    [DataRow(-1, 1, 3d, 100d, 0d)]
    [DataRow(1, -1, 3d, 100d, 0d)]
    [DataRow(1, 1, -1d, 100d, 0d)]
    [DataRow(1, 1, double.NaN, 100d, 0d)]
    [DataRow(1, 1, double.PositiveInfinity, 100d, 0d)]
    [DataRow(1, 1, 3d, double.PositiveInfinity, 0d)]
    [DataRow(1, 1, 3d, 100d, double.PositiveInfinity)]
    public void DeviceRejectsInvalidPortsAndRates(int inputs, int outputs, double power, double durability, double wear)
    {
        var catalog = Catalog();
        const string id = "dawn.device.miner";
        catalog.Devices[id] = catalog.Devices[id] with
        {
            InputPorts = inputs, OutputPorts = outputs, PowerPerSecond = power,
            Durability = durability, WearPerBatch = wear
        };
        var error = Assert.ThrowsException<InvalidDataException>(catalog.Validate);
        StringAssert.Contains(error.Message, id);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public void DependencyErrorsIdentifyMissingReferenceOrCycle(bool technology, bool cycle)
    {
        var catalog = new DawnCatalog();
        string end = cycle ? "first" : "missing";
        if (technology)
        {
            catalog.Technologies.Add("first", new("first", "A", 0, ["second"], []));
            catalog.Technologies.Add("second", new("second", "B", 0, [end], []));
        }
        else
        {
            catalog.Quests.Add("first", new("first", "A", "second", [], 0));
            catalog.Quests.Add("second", new("second", "B", end, [], 0));
        }
        var error = Assert.ThrowsException<InvalidDataException>(catalog.Validate);
        StringAssert.Contains(error.Message, end);
        if (!cycle) StringAssert.Contains(error.Message, "second");
    }

    [TestMethod]
    [DataRow("bad\"name\"")]
    [DataRow("\"name\"tail")]
    [DataRow("\"unfinished")]
    public void MalformedQuotesIdentifyTableAndRecord(string name)
    {
        var error = Assert.ThrowsException<InvalidDataException>(() => LoadWithName(name));
        StringAssert.Contains(error.Message, "items.csv:2");
    }

    [TestMethod]
    public void QuotedNamePreservesCommaEscapedQuotesAndNewline()
    {
        var catalog = LoadWithName("\"矿石,\"\"铜\"\"\r\n原料\"");
        Assert.AreEqual("矿石,\"铜\"\r\n原料", catalog.Items["dawn.wood"].Name);
    }

    private static DawnCatalog LoadWithName(string name)
    {
        string source = Catalog().SourceDirectory!;
        var temp = Directory.CreateTempSubdirectory("dawn-catalog-");
        try
        {
            foreach (string file in Directory.EnumerateFiles(source, "*.csv"))
                File.Copy(file, Path.Combine(temp.FullName, Path.GetFileName(file)));
            string path = Path.Combine(temp.FullName, "items.csv");
            string csv = File.ReadAllText(path);
            File.WriteAllText(path, csv.Replace("dawn.wood,原木,", $"dawn.wood,{name},"), System.Text.Encoding.UTF8);
            return DawnCatalog.LoadCsvDirectory(temp.FullName);
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }
}

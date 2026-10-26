using AuraEngine.ConfigurationTable;
using CsvHelper;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text;

namespace AuraEngine.Test;

// The public entry point intentionally resolves Profiles relative to the process
// working directory. MSTest must not run this class alongside parallel tests.
[TestClass, TestCategory("CI"), DoNotParallelize]
public sealed class ConfigurationTableReaderTests
{
    private string _originalDirectory = null!;
    private string _temporaryDirectory = null!;
    private string TablePath => Path.Combine(_temporaryDirectory, "Profiles", "ConfigurationTables", "table_item.csv");

    [TestInitialize]
    public void Setup()
    {
        _originalDirectory = Environment.CurrentDirectory;
        _temporaryDirectory = Path.Combine(Path.GetTempPath(), "AuraEngineConfigReader-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(TablePath)!);
            string fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "ConfigurationTables", "table_item.csv");
            File.Copy(fixture, TablePath);
            Environment.CurrentDirectory = _temporaryDirectory;
        }
        catch
        {
            Environment.CurrentDirectory = _originalDirectory;
            throw;
        }
    }

    [TestCleanup]
    public void Cleanup()
    {
        try
        {
            if (_originalDirectory is not null) Environment.CurrentDirectory = _originalDirectory;
        }
        finally
        {
            if (_temporaryDirectory is not null && Directory.Exists(_temporaryDirectory))
            {
                string full = Path.GetFullPath(_temporaryDirectory);
                string expected = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)
                    + Path.DirectorySeparatorChar + "AuraEngineConfigReader-";
                if (!full.StartsWith(expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Refusing to clean a non-test Profiles directory.");
                Directory.Delete(full, recursive: true);
            }
        }
    }

    private static CsvReader Open()
    {
        object result = ConfigurationTableUtils.GetRecordFromTable("table_item.csv");
        Assert.IsInstanceOfType(result, typeof(CsvReader));
        return (CsvReader)result;
    }

    private void WriteTable(string text, bool bom = false)
        => File.WriteAllText(TablePath, text, new UTF8Encoding(bom));

    private void AssertFileReleased()
    {
        using var exclusive = new FileStream(TablePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.IsTrue(exclusive.CanRead);
    }

    [TestMethod]
    public void RealSourceTableCanBeReadAfterLoaderReturnsWithoutChangingItsStringFields()
    {
        using CsvReader reader = Open();
        Assert.IsTrue(reader.Read());
        reader.ReadHeader();
        Assert.AreEqual(15, reader.HeaderRecord!.Length);
        Assert.AreEqual("item_table_id", reader.HeaderRecord[0]);
        Assert.AreEqual("item_display_chinese", reader.HeaderRecord[3]);
        var rows = new Dictionary<string, string[]>();
        while (reader.Read())
        {
            Assert.AreEqual(15, reader.Parser.Count);
            string[] row = Enumerable.Range(0, reader.Parser.Count).Select(column => reader.GetField(column)!).ToArray();
            rows.Add(row[0], row);
        }
        Assert.AreEqual(77, rows.Count, "The checked-in dataset changed; review this dataset baseline separately from the loader contract.");
        Assert.AreEqual("wood", rows["1"][2]);
        Assert.AreEqual("木材", rows["1"][3]);
        Assert.AreEqual("", rows["1"][5], "An empty durability field became a value.");
        Assert.AreEqual("", rows["2"][14], "A trailing empty column was lost.");
        Assert.AreEqual("gear,[material]", rows["58"][13], "A comma inside a TAB field became a separator.");
        Assert.AreEqual("[material]*2", rows["58"][7], "A template expression was converted or rewritten.");
    }

    [TestMethod]
    public void CallerOwnsAReadableCsvReaderAndDisposeReleasesItsFile()
    {
        CsvReader reader = Open();
        try
        {
            if (OperatingSystem.IsWindows())
                Assert.ThrowsException<IOException>(() =>
                {
                    using var blocked = new FileStream(TablePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                });
            Assert.IsTrue(reader.Read(), "The source stream was closed before the caller could read it.");
            reader.ReadHeader();
            Assert.IsTrue(reader.Read());
            Assert.AreEqual("木材", reader.GetField("item_display_chinese"));
        }
        finally { reader.Dispose(); }
        AssertFileReleased();
    }

    [TestMethod]
    [DataRow(false, "\r\n")]
    [DataRow(true, "\r\n")]
    [DataRow(false, "\n")]
    [DataRow(true, "\n")]
    public void TabQuotesBomAndLineEndingsUseTheActualReader(bool bom, string newline)
    {
        WriteTable("id\tname\tnote\textra" + newline
            + "1\t\"含\t中文\"\t\"他说\"\"你好\"\"，comma,pipe|\"\t" + newline
            + "2\t第二项\t\"跨行" + newline + "内容\"\t尾列" + newline, bom);
        using CsvReader reader = Open();
        Assert.IsTrue(reader.Read()); reader.ReadHeader();
        CollectionAssert.AreEqual(new[] { "id", "name", "note", "extra" }, reader.HeaderRecord!);
        Assert.IsTrue(reader.Read());
        Assert.AreEqual("含\t中文", reader.GetField("name"));
        Assert.AreEqual("他说\"你好\"，comma,pipe|", reader.GetField("note"));
        Assert.AreEqual("", reader.GetField("extra"));
        Assert.IsTrue(reader.Read());
        Assert.AreEqual("跨行" + newline + "内容", reader.GetField("note"));
        Assert.AreEqual("尾列", reader.GetField("extra"));
        Assert.IsFalse(reader.Read());
    }

    [TestMethod]
    public void InitializerConsumesTheRealTableAndReleasesTheReader()
    {
        ConfigurationTableUtils.InitializeConfigurationTable();
        AssertFileReleased();
    }

    [TestMethod]
    public void InitializerAcceptsStringDataWithoutAddingItemSchemaOrNumericRules()
    {
        WriteTable("template\tvalue\r\n[material]\t[material]*2\r\n");
        ConfigurationTableUtils.InitializeConfigurationTable();
        AssertFileReleased();
    }

    [TestMethod]
    [DataRow("id\tname\r\n1\t正常\r\n2\t多出\t一列\r\n")]
    [DataRow("id\tname\r\n1\t正常\r\n2\t\"引号\"后有杂文\r\n")]
    public void InitializerReadsPastTheHeaderAndRejectsMalformedLaterRows(string text)
    {
        WriteTable(text);
        var failure = Assert.ThrowsException<InvalidDataException>(() => ConfigurationTableUtils.InitializeConfigurationTable());
        StringAssert.Contains(failure.Message, "table_item.csv");
        Assert.IsInstanceOfType(failure.InnerException, typeof(CsvHelperException));
        AssertFileReleased();
    }

    [TestMethod]
    public void EmptyFileAndMissingFileDoNotCountAsLoadedTables()
    {
        WriteTable("");
        var failure = Assert.ThrowsException<InvalidDataException>(() => ConfigurationTableUtils.InitializeConfigurationTable());
        StringAssert.Contains(failure.Message, "table_item.csv");
        AssertFileReleased();
        File.Delete(TablePath);
        Assert.ThrowsException<FileNotFoundException>(() => ConfigurationTableUtils.InitializeConfigurationTable());
    }
}

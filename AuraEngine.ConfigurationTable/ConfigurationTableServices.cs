using AuraEngine.Framework.Initialize;
using CsvHelper.Configuration;
using System.Text;

namespace AuraEngine.ConfigurationTable;

public static class ConfigurationTableUtils
{
    public const string TableDirectory = "ConfigurationTables";

    [GameInitializer(250)]
    public static void InitializeConfigurationTable()
    {
        const string tableFilename = "table_item.csv";
        try
        {
            using CsvReader itemTable = (CsvReader)GetRecordFromTable(tableFilename);
            if (!itemTable.Read()) throw new InvalidDataException($"Configuration table '{tableFilename}' has no header.");
            itemTable.ReadHeader();
            while (itemTable.Read())
            {
                // CsvHelper processes quoted fields lazily. Access every field so
                // initialization verifies syntax without inventing item value types.
                for (int column = 0; column < itemTable.Parser.Count; column++)
                    _ = itemTable.GetField(column);
            }
        }
        catch (CsvHelperException exception)
        {
            throw new InvalidDataException($"Invalid configuration table '{tableFilename}'.", exception);
        }
    }

    static CsvConfiguration _defaultConfig = new(new("zh-CN"))
    {
        Delimiter = "\t",
        Encoding = Encoding.UTF8,
        HasHeaderRecord = true,
        DetectColumnCountChanges = true
    };

    /// <summary>
    /// Opens a TAB-delimited table before its first read. The returned object is a
    /// <see cref="CsvReader"/>; the caller must dispose it to close the owned stream.
    /// </summary>
    public static object GetRecordFromTable(string tableFilename)
    {
        StreamReader sr = new(
            Path.Combine(Profile.FileBuffer.ProfileDirectory, TableDirectory, tableFilename),
            Encoding.UTF8, detectEncodingFromByteOrderMarks: true
        );
        try
        {
            return new CsvReader(sr, _defaultConfig, leaveOpen: false);
        }
        catch
        {
            sr.Dispose();
            throw;
        }
    }
}

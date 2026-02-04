using AuraEngine.Framework.Initialize;
using CsvHelper.Configuration;
using CsvHelper.Delegates;
using System.Globalization;
using System.Text;

namespace AuraEngine.ConfigurationTable;

public static class ConfigurationTableUtils
{
    public const string TableDirectory = "ConfigurationTables";

    [GameInitializer(250)]
    public static void InitializeConfigurationTable()
    {
        var itemTable = GetRecordFromTable("table_item.csv");
    }

    static CsvConfiguration _defaultConfig = new(new("zh-CN"))
    {
        Delimiter = "|", 
        Encoding = Encoding.UTF8,   
        HasHeaderRecord = true,   
        MissingFieldFound = null,   
        HeaderValidated = null,  
        BadDataFound = null  
    };

    public static object GetRecordFromTable(string tableFilename)
    {
        using StreamReader sr = new(
            Path.Combine(Profile.FileBuffer.ProfileDirectory, TableDirectory, tableFilename)
        );
        CsvReader reader = new(sr, _defaultConfig );
        return reader;

    }
}

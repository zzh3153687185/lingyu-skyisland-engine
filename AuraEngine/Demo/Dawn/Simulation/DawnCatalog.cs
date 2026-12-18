using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace AuraEngine.Demo.Dawn.Simulation;

/// <summary>Single runtime source for the reviewed dawn-0.1 candidate CSV configuration.</summary>
public sealed class DawnCatalog
{
    public const string Version = "dawn-0.1";
    public string? SourceDirectory { get; private set; }
    public Dictionary<string, DawnItemDefinition> Items { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, DawnRecipeDefinition> Recipes { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, DawnDeviceDefinition> Devices { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, DawnRegionDefinition> Regions { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, DawnTechnologyDefinition> Technologies { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, DawnQuestDefinition> Quests { get; } = new(StringComparer.Ordinal);

    public static DawnCatalog LoadCsvDirectory(string directory)
    {
        var catalog = new DawnCatalog { SourceDirectory = Path.GetFullPath(directory) };
        foreach (var row in ReadTable(Path.Combine(directory, "items.csv")))
        {
            string id = row["id"];
            catalog.Items.Add(id, new(id, row["name"], row["category"], Int(row["stack_limit"]), bool.Parse(row["critical"])));
        }
        foreach (var row in ReadTable(Path.Combine(directory, "recipes.csv")))
        {
            string id = row["id"];
            catalog.Recipes.Add(id, new(id, row["name"], row["station"], ParseAmounts(row["inputs"]),
                row["output"], Int(row["output_amount"]), Number(row["base_seconds"]), Number(row["energy_per_second"]), Optional(row["required_technology"])));
        }
        foreach (var row in ReadTable(Path.Combine(directory, "devices.csv")))
        {
            string id = row["id"];
            catalog.Devices.Add(id, new(id, row["item"], row["name"], Int(row["width_tiles"]), Int(row["height_tiles"]),
                Int(row["input_ports"]), Int(row["output_ports"]), Number(row["power_per_second"]), Number(row["durability"]), Number(row["wear_per_batch"])));
        }
        foreach (var row in ReadTable(Path.Combine(directory, "regions.csv")))
        {
            string id = row["id"];
            catalog.Regions.Add(id, new(id, Number(row["energy_supply_per_second"]), Number(row["production_rate_multiplier"])));
        }
        foreach (var row in ReadTable(Path.Combine(directory, "technology.csv")))
        {
            string id = row["id"];
            catalog.Technologies.Add(id, new(id, row["name"], Int(row["cost_points"]), Split(row["prerequisite_ids"]), ParseConditions(row["visibility_condition"])));
        }
        foreach (var row in ReadTable(Path.Combine(directory, "quests.csv")))
        {
            string id = row["id"];
            catalog.Quests.Add(id, new(id, row["name"], Optional(row["prerequisite_id"]), ParseConditions(row["completion_conditions"]), Int(row["reward_tech_points"])));
        }
        catalog.Validate();
        return catalog;
    }

    public void Validate()
    {
        foreach (var item in this.Items.Values)
            Require(item.StackLimit > 0, $"Invalid stack capacity for {item.Id}.");
        foreach (var device in this.Devices.Values)
        {
            Require(this.Items.ContainsKey(device.ItemId), $"Unknown device item {device.ItemId}.");
            Require(device.Width > 0 && device.Height > 0 && device.InputPorts >= 0 && device.OutputPorts >= 0,
                $"Invalid dimensions or port count for {device.Id}.");
            Require(double.IsFinite(device.PowerPerSecond) && device.PowerPerSecond >= 0, $"Invalid power for {device.Id}.");
            Require(double.IsFinite(device.Durability) && device.Durability > 0, $"Invalid durability for {device.Id}.");
            Require(double.IsFinite(device.WearPerBatch) && device.WearPerBatch >= 0, $"Invalid wear for {device.Id}.");
        }
        foreach (var region in this.Regions.Values)
            Require(double.IsFinite(region.EnergySupplyPerSecond) && region.EnergySupplyPerSecond >= 0 && double.IsFinite(region.ProductionRateMultiplier) && region.ProductionRateMultiplier > 0, $"Invalid region rates {region.Id}.");
        foreach (var recipe in this.Recipes.Values)
        {
            Require(this.Items.ContainsKey(recipe.Output), $"Unknown recipe output {recipe.Output}.");
            Require(recipe.Station == "hand" || this.Devices.ContainsKey(recipe.Station), $"Unknown station {recipe.Station}.");
            Require(recipe.OutputAmount > 0 && recipe.OutputAmount <= 64 && double.IsFinite(recipe.BaseSeconds) && recipe.BaseSeconds > 0 && double.IsFinite(recipe.EnergyPerSecond) && recipe.EnergyPerSecond >= 0, $"Invalid recipe rates {recipe.Id}.");
            Require(recipe.RequiredTechnology is null || this.Technologies.ContainsKey(recipe.RequiredTechnology), $"Unknown technology for {recipe.Id}.");
            foreach (var input in recipe.Inputs)
                Require(this.Items.ContainsKey(input.Key) && input.Value > 0, $"Invalid material {input.Key} in {recipe.Id}.");
            if (recipe.Station != "hand")
                Require(recipe.Inputs.Count <= this.Devices[recipe.Station].InputPorts, $"Too many input ports in {recipe.Id}.");
        }
        // Resolve every edge before walking the graph, including forward references.
        foreach (var technology in this.Technologies.Values)
        {
            Require(technology.Cost >= 0, $"Invalid cost for {technology.Id}.");
            foreach (string parent in technology.Prerequisites)
                Require(this.Technologies.ContainsKey(parent), $"Unknown prerequisite {parent} for {technology.Id}.");
        }
        foreach (var quest in this.Quests.Values)
        {
            Require(quest.RewardTechPoints >= 0, $"Invalid reward for {quest.Id}.");
            if (quest.Prerequisite is string parent)
                Require(this.Quests.ContainsKey(parent), $"Unknown prerequisite {parent} for {quest.Id}.");
        }

        var visitedTechnologies = new HashSet<string>();
        foreach (string id in this.Technologies.Keys)
            CheckAcyclic(id, x => this.Technologies[x].Prerequisites, new(), visitedTechnologies);
        var visitedQuests = new HashSet<string>();
        foreach (string id in this.Quests.Keys)
            CheckAcyclic(id, x => this.Quests[x].Prerequisite is string p ? new[] { p } : Array.Empty<string>(), new(), visitedQuests);
    }

    public static Dictionary<string, long> ParseAmounts(string value)
    {
        var result = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (string entry in Split(value))
        {
            int colon = entry.LastIndexOf(':');
            if (colon <= 0 || !long.TryParse(entry.Substring(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out long amount) || amount <= 0)
                throw new InvalidDataException($"Invalid amount entry: {entry}");
            result.Add(entry.Substring(0, colon), amount);
        }
        return result;
    }

    public static IReadOnlyList<DawnCondition> ParseConditions(string value)
    {
        var conditions = new List<DawnCondition>();
        foreach (string entry in Split(value))
        {
            var parts = entry.Split(':');
            if (parts.Length < 2) throw new InvalidDataException($"Invalid condition: {entry}");
            if (parts.Length == 2 && long.TryParse(parts[1], out long count))
                conditions.Add(new(parts[0], string.Empty, count));
            else if (parts.Length >= 3 && long.TryParse(parts[parts.Length - 1], out count))
                conditions.Add(new(parts[0], string.Join(":", parts.Skip(1).Take(parts.Length - 2)), count));
            else conditions.Add(new(parts[0], string.Join(":", parts.Skip(1)), 1));
        }
        if (conditions.Any(x => x.Count <= 0)) throw new InvalidDataException("Condition counts must be positive.");
        return conditions;
    }

    private static void CheckAcyclic(string id, Func<string, IEnumerable<string>> parents, HashSet<string> visiting, HashSet<string> visited)
    {
        if (visited.Contains(id)) return;
        Require(visiting.Add(id), $"Dependency cycle at {id}.");
        foreach (string parent in parents(id)) CheckAcyclic(parent, parents, visiting, visited);
        visiting.Remove(id);
        visited.Add(id);
    }

    private static string? Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
    private static string[] Split(string value) => value.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private static int Int(string value) => int.Parse(value, CultureInfo.InvariantCulture);
    private static double Number(string value) => double.Parse(value, CultureInfo.InvariantCulture);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }

    // Quoted commas, escaped quotes, CRLF and a UTF-8 BOM are supported.
    internal static IEnumerable<Dictionary<string, string>> ReadTable(string path)
    {
        var rows = ParseCsv(File.ReadAllText(path, Encoding.UTF8), path).Where(x => x.Any(v => v.Length > 0)).ToList();
        if (rows.Count == 0) throw new InvalidDataException($"Empty table: {path}");
        string[] header = rows[0];
        header[0] = header[0].TrimStart('\uFEFF');
        if (header.Distinct(StringComparer.Ordinal).Count() != header.Length) throw new InvalidDataException($"Duplicate header: {path}");
        for (int i = 1; i < rows.Count; i++)
        {
            if (rows[i].Length != header.Length) throw new InvalidDataException($"Column count mismatch at {path}:{i + 1}.");
            yield return header.Select((h, n) => (h, v: rows[i][n])).ToDictionary(x => x.h, x => x.v, StringComparer.Ordinal);
        }
    }

    private static IEnumerable<string[]> ParseCsv(string text, string path)
    {
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        bool closed = false;
        int record = 1;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (closed && c is not (',' or '\r' or '\n'))
                throw new InvalidDataException($"Unexpected text after closing quote at {path}:{record}.");
            if (c == '"')
            {
                if (quoted && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else if (quoted) { quoted = false; closed = true; }
                else if (cell.Length == 0) quoted = true;
                else throw new InvalidDataException($"Unexpected quote in unquoted field at {path}:{record}.");
            }
            else if (!quoted && c == ',') { row.Add(cell.ToString()); cell.Clear(); closed = false; }
            else if (!quoted && (c == '\r' || c == '\n'))
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(cell.ToString()); cell.Clear();
                yield return row.ToArray(); row.Clear();
                closed = false;
                record++;
            }
            else cell.Append(c);
        }
        if (quoted) throw new InvalidDataException($"Unterminated CSV quotation at {path}:{record}.");
        if (closed || cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); yield return row.ToArray(); }
    }
}

using AuraEngine.Framework;
using AuraEngine.Framework.Initialize;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Sandbox;

[WorldTemplate]
public abstract class IslandTemplate(Type dataType, int level) : ISandboxTemplate
{
    public Type IslandDataType { get; private init; } = dataType;
    public IDType IslandId { get; private set; } = IDType.MaxValue;

    public IDType GetId(IdTables table)
    {
        if (this.IslandId != IDType.MaxValue) return this.IslandId;
        return this.IslandId = table.Register(this);
    }

    public string NamespaceIdentifier
    {
        get => field ??= this.GetType().SandboxName!;
        protected set => field = value;
    }

    public IslandTemplate Duplicate()
    {
        return (IslandTemplate)Activator.CreateInstance(this.GetType())!;
    }
    
    public int Level { get; private init; } = level;
    public virtual bool RandomlySelectable => true;

    public abstract IIslandData CreateIslandData(World world, SeedType rng);

    private class IslandGroup(IEnumerable<IslandTemplate> templates)
    {
        private readonly IslandTemplate[] _templates = templates.ToArray();

        public IslandTemplate RandomSelect(SeedType rng)
        {
            if (this._templates.Length == 0) throw new InvalidOperationException("No templates available in this group.");
            unchecked
            {
                SeedType hash = (((rng * 31) ^ 0x9E3779B9) << 8) ^ rng;
                return this._templates[hash % (SeedType)this._templates.Length];
            }
        }
    }
    private const int MAX_ISLAND_LEVEL = 12;
    private static readonly IslandGroup[] _islandGroups = new IslandGroup[MAX_ISLAND_LEVEL];

    public static IslandTemplate RandomInLevel(int level, SeedType rng)
    {
        if (level is < 0 or >= MAX_ISLAND_LEVEL) throw new ArgumentOutOfRangeException(nameof(level), $"Level must be between 0 and {MAX_ISLAND_LEVEL - 1}.");
        var group = _islandGroups[level];
        return group is null
            ? throw new InvalidOperationException($"No island templates registered for level {level}.")
            : group.RandomSelect(rng).Duplicate();
    }

    [GameInitializer(5)]
    public static void Initialize()
    {
        Type[] types = [.. GameStates.InitializeData.LoadedAssemblies!.SelectMany(s => s.GetTypes())];
        foreach (var levelIslands in types
                     .Where(p => typeof(IslandTemplate).IsAssignableFrom(p) && !p.IsInterface && !p.IsAbstract)
                     .Select(t => (IslandTemplate)Activator.CreateInstance(t, true)!)
                     .Where(t => t.RandomlySelectable)
                     .GroupBy(t => t.Level))
        {
            if (levelIslands.Key >= MAX_ISLAND_LEVEL)
                throw new InvalidOperationException($"Island level {levelIslands.Key} exceeds maximum level {MAX_ISLAND_LEVEL}.");

            _islandGroups[levelIslands.Key] = new IslandGroup(levelIslands);
        }
    }

    public abstract CellData[] Generate(IdTables tables, IIslandData data, int s, int t);
}

using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Initialize;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace AuraEngine.Sandbox;

public static class StaticTable
{
    private class StaticTemplateTable
    {
        private Type _type;

        public StaticTemplateTable(Type type)
        {
            this._type = type;
        }

        Dictionary<string, ISandboxTemplate> _info = [];

        internal ISandboxTemplate Find(string namespaceIdentifier)
        {
            return _info[namespaceIdentifier];
        }

        internal void Insert(ISandboxTemplate ins)
        {
            _info.Add(ins.NamespaceIdentifier, ins);
        }

        internal IEnumerable<ISandboxTemplate> GetAll()
        {
            return _info.Values;
        }
    }
    private class RecipeManager : IRecipeManager
    {
        public class RecipeInfo : IRecipeInfo
        {
            public required IReadOnlyList<StaticItemRegistery> Materials { get; init; }
            public required IReadOnlyList<StaticItemRegistery> Results { get; init; }
            public IRecipeExecuter Executer { get; set; } = null!;
        }

        private readonly string _typeName;

        public RecipeManager(string typeName)
        {
            this._typeName = typeName;
        }
        List<RecipeInfo> _recipes = [];
        Dictionary<string, List<RecipeInfo>> _fromMaterials = [];
        Dictionary<string, List<RecipeInfo>> _fromResults = [];

        public IReadOnlyCollection<IRecipeInfo> GetAllRecipes() { return _recipes; }
        public IReadOnlyCollection<IRecipeInfo> GetRecipeByMaterial(string materialName)
        {
            if( _fromMaterials.TryGetValue(materialName,out var result))
                return result;
            return [];
        }
        public IReadOnlyCollection<IRecipeInfo> GetRecipeByResult(string resultName)
        {
            if (_fromResults.TryGetValue(resultName, out var result))
                return result;
            return [];
        }

        public void Register(Span<StaticItemRegistery> materials, Span<StaticItemRegistery> results, IRecipeExecuterFactory execSource)
        {
            RecipeInfo recipe = new()
            {
                Materials = materials.ToArray(),
                Results = results.ToArray(),
            };
            var execHandler = execSource.Create(recipe);
            recipe.Executer = execHandler;
            _recipes.Add(recipe);
            foreach(var obj in materials)
            {
                string name = obj.ItemNamespaceIdentifier;
                if(!_fromMaterials.TryGetValue(name, out var result))
                    _fromMaterials.Add(name, [recipe]);
                else
                    result.Add(recipe);
            }
            foreach(var obj in results)
            {
                string name = obj.ItemNamespaceIdentifier;
                if (!_fromResults.TryGetValue(name, out var result))
                    _fromResults.Add(name, [recipe]);
                else
                    result.Add(recipe);
            }
        }
    }
    private static readonly Dictionary<string, RecipeManager> _recipes = [];
    private static readonly Dictionary<string, StaticTemplateTable> _templateTables = [];

    public static IRecipeManager GetRecipeManager(string typeName)
    {
        if (!_recipes.TryGetValue(typeName, out RecipeManager? recipes))
        {
            RecipeManager recipeManager = new(typeName);
            _recipes[typeName] = recipeManager;
            return recipeManager;
        }
        return recipes;
    }
    private static RecipeManager GetFullRecipeManager(string typeName)
    {
        if (!_recipes.TryGetValue(typeName, out RecipeManager? recipes))
        {
            RecipeManager recipeManager = new(typeName);
            _recipes[typeName] = recipeManager;
            return recipeManager;
        }
        return recipes;
    }

    public static void RegisterRecipe(RecipeType type, Span<StaticItemRegistery> materials, Span<StaticItemRegistery> results, IRecipeExecuterFactory execSource)
    {
        RegisterRecipe(type.ToString(), materials, results, execSource);
    }
    public static void RegisterRecipe(string typeName, Span<StaticItemRegistery> materials, Span<StaticItemRegistery> results, IRecipeExecuterFactory execSource)
    {
        RecipeManager recipes = GetFullRecipeManager(typeName);
        recipes.Register(materials, results, execSource);
    }

    [GameInitializer(dependency: typeof(SharedAssets))]
    public static void RegisterTemplates()
    {        
        foreach (var type in GameStates.InitializeData.LoadedAssemblies!
                     .SelectMany(s => s.GetTypes())
                     .Where(p => p.GetCustomAttribute<WorldTemplateAttribute>() != null))
        {
            if (_templateTables.ContainsKey(type.Name))
            {
                // already loaded by profile
                continue;
            }
            if (typeof(ISandboxTemplate).IsAssignableFrom(type) && type.IsAbstract)
                _templateTables[type.Name] = new(type);
            else
                throw new InvalidImplementationException($"Template Type {type.Name} for table to maintaining must be abstract and implement ISandboxTemplate");
        }
        
        // register templates from parameterless types
        foreach (var type in GameStates.InitializeData.LoadedAssemblies!.SelectMany(x => x.GetTypes()))
        {
            if (!type.IsAssignableTo(typeof(ISandboxTemplate))) continue;
            if (type.IsAbstract) continue;
            if (!type.HasParameterlessConstructor()) continue; 
            var tableType = FindInfoTable(type);
            if(tableType is null) continue;
            var table = _templateTables[tableType.Name];
            var ins = (ISandboxTemplate)Activator.CreateInstance(type)!;
            table.Insert(ins);
        }
    }

    private static Type? FindInfoTable(Type type)
    {
        Type? t = type;
        while (t != null)
        {
            if (_templateTables.ContainsKey(t.Name)) break;
            t = t.BaseType;
        }

        return t;
    }

    public static ISandboxTemplate Find(Type baseType, string namespaceIdentifier)
    {
        if (!_templateTables.TryGetValue(baseType.Name, out var result))
            throw new ArgumentException($"Type {baseType.Name} is not a valid world template type");
        return result.Find(namespaceIdentifier);
    }

    public static IEnumerable<T> GetAllTemplates<T>() where T : ISandboxTemplate
    {
        if (!_templateTables.TryGetValue(typeof(T).Name, out var result))
            return [];
        return result.GetAll().OfType<T>();
    }
}

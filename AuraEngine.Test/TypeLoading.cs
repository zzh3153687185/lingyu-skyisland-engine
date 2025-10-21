using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AuraEngine.Test;

[TestClass]
public sealed class TypePerformanceTest
{
    private const int TypeCount = 65535;

    [TestMethod]
    public void RunTest()
    {
        var testTypes = GenerateTestTypes();

        TestTypeResolutionAndInstantiation(testTypes);

        TestInstantiationOnly(testTypes);

        TestFullProcessWithFileIO();
    }

    private static List<Type> GenerateTestTypes()
    {
        var types = new List<Type>();

        var sampleTypes = new[]
        {
            typeof(int), typeof(double), typeof(bool),
            typeof(DateTime), typeof(TimeSpan), typeof(Guid), typeof(object), 
        };

        for (int i = 0; i < TypeCount; i++)
        {
            types.Add(sampleTypes[i % sampleTypes.Length]);
        }

        return types;
    }

    private static void TestTypeResolutionAndInstantiation(List<Type> types)
    {
        var stopwatch = Stopwatch.StartNew();
        var instances = new List<object>();

        foreach (var type in types)
        {
            string typeName = type.AssemblyQualifiedName;
            Type resolvedType = Type.GetType(typeName);

            if (resolvedType != null && !resolvedType.ContainsGenericParameters)
            {
                object instance = Activator.CreateInstance(resolvedType);
                instances.Add(instance);
            }
        }

        stopwatch.Stop();
        Console.WriteLine($"resolution and instantiation Count: {instances.Count} --- Total: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Avg: {stopwatch.ElapsedMilliseconds / (double)instances.Count:F3} ms");
    }

    private static void TestInstantiationOnly(List<Type> types)
    {
        var stopwatch = Stopwatch.StartNew();
        var instances = new List<object>();

        foreach (var type in types)
        {
            if (!type.ContainsGenericParameters)
            {
                object instance = Activator.CreateInstance(type);
                instances.Add(instance);
            }
        }

        stopwatch.Stop();
        Console.WriteLine($"instantiation Count: {instances.Count} --- Total: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Avg: {stopwatch.ElapsedMilliseconds / (double)instances.Count:F3} ms");
    }

    private static void TestFullProcessWithFileIO()
    {
        var typeNames = GenerateTypeNames();
        SaveTypeNamesToFile(typeNames, "types.json");

        var stopwatch = Stopwatch.StartNew();

        var loadedTypeNames = LoadTypeNamesFromFile("types.json");

        var instances = new List<object>();
        foreach (string typeName in loadedTypeNames)
        {
            Type type = Type.GetType(typeName);
            if (type != null && !type.ContainsGenericParameters)
            {
                object instance = Activator.CreateInstance(type);
                instances.Add(instance);
            }
        }

        stopwatch.Stop();
        Console.WriteLine($"Full load Count: {instances.Count} --- Total: {stopwatch.ElapsedMilliseconds} ms");
    }

    private static List<string> GenerateTypeNames()
    {
        var typeNames = new List<string>();
        string[] sampleTypes =
        [
            typeof(int).AssemblyQualifiedName!,
            typeof(double).AssemblyQualifiedName!,
            typeof(bool).AssemblyQualifiedName!,
            typeof(DateTime).AssemblyQualifiedName!,
            typeof(object).AssemblyQualifiedName!, 
        ];

        for (int i = 0; i < TypeCount; i++)
        {
            typeNames.Add(sampleTypes[i % sampleTypes.Length]);
        }

        return typeNames;
    }

    private static void SaveTypeNamesToFile(List<string> typeNames, string filePath)
    {
        string json = JsonSerializer.Serialize(typeNames);
        File.WriteAllText(filePath, json);
    }

    private static List<string> LoadTypeNamesFromFile(string filePath)
    {
        string json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<List<string>>(json)!;
    }
}
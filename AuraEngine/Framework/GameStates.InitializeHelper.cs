using AuraEngine.Framework.Initialize;
using AuraEngine.Framework.Objects;
using AuraEngine.Profile;
using AuraEngine.AssetLoading;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.PortableExecutable;
using System.Threading;

namespace AuraEngine.Framework
{
    public static partial class GameStates
    {
        private static class InitializeHelper
        { 
            public static IScene GetMainScene(List<Assembly> assemblies)
            {
                List<Type> mainSceneTypes = [];
                if (BeforeInitializeSettings.IntroScene != null) 
                    mainSceneTypes.Add(BeforeInitializeSettings.IntroScene);
                else 
                    foreach (Assembly assembly in assemblies)
                    {
                        Type[] types = assembly.GetTypes();
                        foreach (Type type in types)
                        {
                            if (type.GetCustomAttribute<StartSceneAttribute>() != null)
                            {
                                mainSceneTypes.Add(type);
                            }
                        }
                    }
                // if multiple main scene types found, throw an exception
                if (mainSceneTypes.Count > 1)
                {
                    throw new InvalidOperationException("Multiple main scene types found. Please ensure only one type is marked with MainSceneAttribute.");
                }
                // if no main scene type found, throw an exception
                else if (mainSceneTypes.Count == 0)
                {
                    throw new InvalidOperationException("No main scene type found. Please ensure a type is marked with MainSceneAttribute.");
                }
                return (Activator.CreateInstance(mainSceneTypes[0]) as IScene) ?? throw new InvalidOperationException("Failed to create main scene instance. Ensure the type has a parameterless constructor.");
            }

            /// <summary>
            /// Calls all static methods with GameInitializerAttribute in the loaded assemblies.<br/>
            /// The call order is determined by the EstimatedWorkTime specified in the attribute.<br/>
            /// Lower EstimatedWorkTime methods are called first.<br/>
            /// </summary>
            /// <param name="loadedAssemblies"></param>
            public static void CallInitializeMethods(IReadOnlyList<Assembly> loadedAssemblies)
            {
                // call all static method with GameInitializerAttribute.
                // If method is not static, it will not be called, and we should log to warn and continue.

                List<(MethodInfo method, int timeMs)> initializeMethods = [];
                Dictionary<Type, List<MethodInfo>> methodInType = [];
                Dictionary<MethodInfo, List<MethodInfo>> edges = [];
                Dictionary<MethodInfo, int> degrees = [];

                foreach (Assembly assembly in loadedAssemblies)
                {
                    Type[] types = assembly.GetTypes();
                    foreach (Type type in types)
                    {
                        MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        foreach (MethodInfo method in methods)
                        {
                            var attr = method.GetCustomAttribute<GameInitializerAttribute>();
                            if (attr is null) continue;
                            if (method.IsStatic && method.ReturnType == typeof(void))
                            {
                                initializeMethods.Add((method, attr.EstimatedWorkTime));
                                if (methodInType.TryGetValue(type, out var list))
                                    list.Add(method);
                                else
                                    methodInType[type] = [method];
                            }
                            else
                            {
                                Console.WriteLine($"Method {method.Name} in {type.FullName} is not static or does not return void. It will not be called.");
                            }
                        }
                    }
                }
                foreach(var (method, _) in initializeMethods)
                {
                    edges.Add(method, []);
                    degrees.Add(method, 0);
                }
                foreach(var (method, _) in initializeMethods)
                { 
                    var attr = method.GetCustomAttribute<GameInitializerAttribute>();
                    var type = attr?.Dependency;
                    if (type is not null && methodInType.TryGetValue(type, out var list))
                    {
                        foreach (var src in list)
                            edges[src].Add(method);
                        degrees[method] += list.Count;
                    }
                }
                PriorityQueue<MethodInfo, int> queue = new();
                foreach (var kvp in degrees)
                {
                    if (kvp.Value == 0)
                    {
                        var attr = kvp.Key.GetCustomAttribute<GameInitializerAttribute>()!;
                        queue.Enqueue(kvp.Key, attr.EstimatedWorkTime);
                    }
                }
                _initializeData.InitializeMethods = initializeMethods;
                int completed = 0;
                while (queue.Count > 0)
                {
                    var method = queue.Dequeue();
                    _initializeData.ExecutingMethod = method;
                    try
                    {
                        method.Invoke(null, null);
                    }
                    catch (Exception ex)
                    {
                        Exception cause = ex is TargetInvocationException { InnerException: Exception inner } ? inner : ex;
                        throw new ResourceFaultException(LoadingErrors.Format("InitializerFailed", method.DeclaringType?.FullName ?? string.Empty, method.Name), cause);
                    }
                    completed++;
                    Interlocked.Increment(ref _initializeData.initializedMethodCount);
                    foreach(var to in edges[method])
                    {
                        int g = degrees[to] - 1;
                        degrees[to] = g;
                        if(g == 0)
                        {
                            var attr = to.GetCustomAttribute<GameInitializerAttribute>()!;
                            queue.Enqueue(to, attr.EstimatedWorkTime);
                        }
                    }
                }
                if (completed != initializeMethods.Count)
                    throw new ResourceFaultException(LoadingErrors.Format("InitializerCycle", completed, initializeMethods.Count));
            }

            public static Assembly[] LoadAssemblies()
            {
                string directoryPath = AppDomain.CurrentDomain.BaseDirectory;
                var assemblies = new List<Assembly>();

                List<string> paths = [.. Directory.GetFiles(directoryPath, "*.dll")];
                // recursively find mods in ModConfig.GetModsPath()
                string modRoot = ModConfig.GetModsPath();
                if(Directory.Exists(modRoot))
                    foreach (var path in Directory.GetDirectories(modRoot)) {
                        paths.AddRange(Directory.GetFiles(path, "*.dll"));
                    }

                foreach (string dllPath in paths)
                {
                    Assembly? assembly = LoadManagedAssembly(dllPath);
                    if (assembly is not null) assemblies.Add(assembly);
                }

                return [.. assemblies];
            }

            private static Assembly? LoadManagedAssembly(string dllPath)
            {
                try
                {
                    // Self-contained output also contains native PE libraries. They are not
                    // initializer candidates; a damaged managed assembly must still fail visibly.
                    using FileStream stream = File.OpenRead(dllPath);
                    using PEReader reader = new(stream);
                    if (!reader.HasMetadata) return null;
                    AssemblyName identity=AssemblyName.GetAssemblyName(dllPath);
                    // Self-contained packages include the CLR's own core library. It cannot be
                    // loaded a second time from disk; reuse the already bound identity.
                    Assembly? bound=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.FullName==identity.FullName);
                    if(bound is not null)return bound;
                    return Assembly.LoadFrom(dllPath);
                }
                catch (Exception exception)
                {
                    throw new ResourceFaultException(LoadingErrors.Format("AssemblyLoadFailed", Path.GetFullPath(dllPath)), exception);
                }
            }
        }
    }
}

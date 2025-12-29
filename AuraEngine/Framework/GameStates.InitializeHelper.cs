using AuraEngine.Framework.Initialize;
using AuraEngine.Framework.Objects;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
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
                            }
                            else
                            {
                                Console.WriteLine($"Method {method.Name} in {type.FullName} is not static or does not return void. It will not be called.");
                            }
                        }
                    }
                }
                initializeMethods.Sort((x, y) => x.timeMs.CompareTo(y.timeMs));
                _initializeData.InitializeMethods = initializeMethods;
                foreach (var (method, _) in initializeMethods)
                {
                    try
                    {
                        method.Invoke(null, null);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error invoking initializer method {method.Name} in {method.DeclaringType?.FullName ?? "Global"}: {ex.Message}");
                    }
                    Interlocked.Increment(ref _initializeData.initializedMethodCount);
                }
            }

            public static Assembly[] LoadAssemblies()
            {
                string directoryPath = AppDomain.CurrentDomain.BaseDirectory;
                var assemblies = new List<Assembly>();

                foreach (string dllPath in Directory.GetFiles(directoryPath, "*.dll"))
                {
                    try
                    {
                        Assembly assembly = Assembly.LoadFrom(dllPath);
                        assemblies.Add(assembly);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Cannot load {Path.GetFileName(dllPath)}: {ex.Message}");
                    }
                }

                return [.. assemblies];
            }
        }
    }
}

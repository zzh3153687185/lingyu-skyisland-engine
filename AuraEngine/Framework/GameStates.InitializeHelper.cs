using AuraEngine.Framework.Initialize;
using AuraEngine.Framework.Objects;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace AuraEngine.Framework
{
    public static partial class GameStates
    {
        private static class InitializeHelper
        {
            public static IScene GetMainScene(List<Assembly> assemblies)
            {
                List<Type> mainSceneTypes = [];
                foreach (Assembly assembly in assemblies)
                {
                    Type[] types = assembly.GetTypes();
                    foreach (Type type in types)
                    {
                        if (type.GetCustomAttribute<MainSceneAttribute>() != null)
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

            public static void CallInitializeMethods(List<Assembly> loadedAssemblies)
            {
                // call all static method with GameInitializerAttribute.
                // If method is not static, it will not be called, and we should log to warn and continue.

                foreach (Assembly assembly in loadedAssemblies)
                {
                    Type[] types = assembly.GetTypes();
                    foreach (Type type in types)
                    {
                        MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        foreach (MethodInfo method in methods)
                        {
                            HandleMethod(type, method);
                        }
                    }
                }

                static void HandleMethod(Type type, MethodInfo method)
                {
                    if (method.GetCustomAttribute<GameInitializerAttribute>() != null)
                    {
                        if (method.IsStatic && method.ReturnType == typeof(void))
                        {
                            try
                            {
                                method.Invoke(null, null);
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"Error invoking initializer method {method.Name} in {type.FullName}: {ex.Message}");
                            }
                        }
                        else
                        {
                            Console.WriteLine($"Method {method.Name} in {type.FullName} is not static or does not return void. It will not be called.");
                        }
                    }
                }
            }
        }
    }
}

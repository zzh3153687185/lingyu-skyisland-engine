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
        }
    }
}

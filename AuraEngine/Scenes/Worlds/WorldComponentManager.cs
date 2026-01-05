using AuraEngine.Framework.Objects;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class WorldComponentManager : ComponentManager<WorldSceneData>
    {
        public override void InitializeScene(ISceneData data)
        {
            if (data is not WorldSceneData sceneData)
            {
                throw new ArgumentException($"Expected scene data of type {typeof(WorldSceneData).Name}, but got {data.GetType().Name}.");
            }

            foreach (PropertyInfo info in typeof(WorldSceneData).GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (info.PropertyType.IsAssignableTo(typeof(IGameObject)) &&
                    !info.PropertyType.IsAssignableTo(typeof(IComponentManager)))
                {
                    var cur = info.GetValue(sceneData);
                    if (cur is IWorldController c)
                    {
                        // this will be managed by WorldStateManager. 
                        continue;
                    }
                    else if (cur is IGameObject obj)
                    {
                        obj.Initialize(data);
                        this.AppendRootObject(obj);
                    }
                }
            }

            this.SortUpdateOrder((a, b) =>
            {
                // let IPlayStateManager update first. For other object we don't care.
                bool aIsPlayStateManager = a is IPlayStateManager;
                bool bIsPlayStateManager = b is IPlayStateManager;
                if (aIsPlayStateManager && !bIsPlayStateManager)
                {
                    return -1;
                }
                else if(!aIsPlayStateManager && bIsPlayStateManager)
                {
                    return 1;
                }
                return 0;
            });

            this.Initialize(data);
        }
    }
}

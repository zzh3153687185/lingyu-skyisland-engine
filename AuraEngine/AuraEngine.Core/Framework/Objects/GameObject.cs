using System;
using System.Collections.Generic;

namespace AuraEngine.Framework.Objects
{
    public abstract partial class GameObject<T> : IGameObject where T : class, ISceneData
    {
        public T SceneData { get; private set; } = null!;

        public bool IsDestroyed { get; private set; }
        public bool Initialized { get; private set; }

        ISceneData IGameObject.SceneData => this.SceneData;

        List<IGameObject>? _subObjects = null;

        public void AddInstance(IGameObject subObject)
        {
            _subObjects ??= [];
            _subObjects.Add(subObject);
        }

        public IEnumerable<IGameObject> Extract()
        {
            if (_subObjects is null) return [];
            _subObjects.RemoveAll(x => x.IsDestroyed);
            
            var extractedObjects = new List<IGameObject>(_subObjects);
            foreach (var subObject in _subObjects)
            {
                extractedObjects.AddRange(subObject.Extract());
            }
            return extractedObjects;
        }

        public void Initialize(ISceneData data)
        {
            if(data is T sceneData)
            {
                SceneData = sceneData;
                Initialized = true;
            }
            else
            {
                throw new InvalidCastException($"Expected scene data of type {typeof(T).Name}, but got {data.GetType().Name}.");
            }
        }

        public event GameEventHandler<IDestroyEventArgs>? Destroy;

        public void InstanceDestroy()
        {
            if (IsDestroyed) return;
            IsDestroyed = true;
            Destroy?.Invoke(this, new DestroyEventArgs(SceneData.SceneTime));
            _subObjects?.ForEach(x => x.InstanceDestroy());
            _subObjects?.Clear();
            _subObjects = null;
        }

        public abstract void Update(IFrameEventArgs args);

        private class DestroyEventArgs(float sceneTime) : IDestroyEventArgs
        {
            public float SceneTime { get; set; } = sceneTime;
        }
    }
}

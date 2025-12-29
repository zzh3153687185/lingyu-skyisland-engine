using System;
using System.Collections.Generic;

namespace AuraEngine.Framework.Objects
{
    public abstract partial class GameObject<T> : IGameObject where T : class, ISceneData
    {
        public T SceneData { get; private set; } = null!;

        public bool IsDestroyed { get; private set; }
        public bool Initialized { get; private set; }

        public TreeUpdateOrder UpdateOrder { get; protected init; } = TreeUpdateOrder.SelfFirst;

        ISceneData IGameObject.SceneData => this.SceneData;

        List<IGameObject>? _subObjects = null;

        /// <summary>
        /// Add a new sub-object to the game object. Auto initialize this sub-object with the same scene data.
        /// </summary>
        /// <param name="subObject"></param>
        public virtual void AddInstance(IGameObject subObject)
        {
            subObject.Initialize(this.SceneData);
            _subObjects ??= [];
            _subObjects.Add(subObject);
        }

        /// <summary>
        /// Resets the object's destroyed state, allowing it to be reused.
        /// </summary>
        /// <remarks>Call this method to mark the object as active after it has been destroyed. This is
        /// typically used in object pooling scenarios where objects are recycled instead of being disposed and
        /// recreated.</remarks>
        public virtual void Reuse()
        {
            IsDestroyed = false;
        }

        public void Extract(ICollection<IGameObject> target)
        {
            if (this.UpdateOrder == TreeUpdateOrder.SelfFirst)
            {
                target.Add(this);
                if (_subObjects is null) return;
                _subObjects.RemoveAll(x => x.IsDestroyed);
                foreach (var subObject in _subObjects)
                {
                    subObject.Extract(target);
                }
            }
            else
            {
                if (_subObjects is null) { target.Add(this); return; }
                _subObjects.RemoveAll(x => x.IsDestroyed);
                foreach (var subObject in _subObjects)
                {
                    subObject.Extract(target);
                }
                target.Add(this);
            }
        }
        protected IEnumerable<IGameObject> Extract()
        {
            List<IGameObject> buffer = [];
            this.Extract(buffer);
            return buffer;
        }

        public virtual void Initialize(ISceneData data)
        {
            if (data is null)
                throw new InvalidOperationException("You cannot add child instance to this object before this object is initialized.");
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

        public void InstanceDestroy(IFrameEventArgs args)
        {
            if (IsDestroyed) return;
            IsDestroyed = true;
            Destroy?.Invoke(this, new DestroyEventArgs(args.SceneTime, args.TimeElapsed));
            _subObjects?.ForEach(x => x.InstanceDestroy(args));
            _subObjects?.Clear();
            _subObjects = null;
        }

        public abstract void Update(IFrameEventArgs args);

        private class DestroyEventArgs(float sceneTime, float elapsedTime) : IDestroyEventArgs
        {
            public float SceneTime { get; set; } = sceneTime;
            public float TimeElapsed { get; set; } = elapsedTime;
        }
    }
}

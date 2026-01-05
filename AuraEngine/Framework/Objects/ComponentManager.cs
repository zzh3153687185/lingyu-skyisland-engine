using AuraEngine.Framework.Render;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace AuraEngine.Framework.Objects
{
    public class ComponentManager<T> : GameObject<T>, IComponentManager where T : class, ISceneData
    {
        private readonly List<IGameObject> _rootObjects = [];

        protected void AppendRootObject(IGameObject obj)
        {
            this._rootObjects.Add(obj);
        }

        protected void SortUpdateOrder(IComparer<IGameObject> cmp)
        {
            IGameObject[] objs = [.. _rootObjects];
            Array.Sort(objs, cmp);
            _rootObjects.Clear();
            _rootObjects.AddRange(objs);
        }

        protected void SortUpdateOrder(Comparison<IGameObject> cmp)
        {
            IGameObject[] objs = [.. _rootObjects];
            Array.Sort(objs, cmp);
            _rootObjects.Clear();
            _rootObjects.AddRange(objs);
        }

        /// <summary>
        /// Use reflect to get all root game objects in data, except the component manager itself.
        /// Override it by manually adding game objects to optimize.
        /// </summary>
        /// <param name="data"></param>
        /// <exception cref="ArgumentException"></exception>
        public virtual void InitializeScene(ISceneData data)
        {
            if (data is not T sceneData)
            {
                throw new ArgumentException($"Expected scene data of type {typeof(T).Name}, but got {data.GetType().Name}.");
            }

            foreach (PropertyInfo info in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (info.PropertyType.IsAssignableTo(typeof(IGameObject)) &&
                    !info.PropertyType.IsAssignableTo(typeof(IComponentManager)))
                {
                    if (info.GetValue(sceneData) is IGameObject obj)
                    {
                        obj.Initialize(data);
                        this.AppendRootObject(obj);
                    }
                }
            }

            this.Initialize(data);
        }

        /// <summary>
        /// Seal the Initialize to prevent accidental override. Override InitializeScene instead.
        /// </summary>
        /// <param name="data"></param>
        public sealed override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            this.Destroy += this.ComponentManager_Destroy;
        }

        private void ComponentManager_Destroy(IGameObject obj, IDestroyEventArgs args)
        {
            this._rootObjects.ForEach(s => s.InstanceDestroy(args));
        }

        private readonly List<IGameObject> _extractedObjects = [];

        public override void Update(IFrameEventArgs args)
        {
            // extract all root objects and get all sub-objects in this scene.
            this._extractedObjects.Clear();
            foreach (var obj in this._rootObjects)
            {
                if (!obj.IsDestroyed)
                {
                    obj.Extract(this._extractedObjects);
                }
            }
            // update all sub-objects in this scene.
            // Note that the children of component manager itself is not extracted,
            // so if you override this class you should manually update sub-objects of component manager.
            foreach (var s in this._extractedObjects) s.Update(args);
        }

        private class DrawableArgs : ISurfaceDrawArgs
        {
            public required IFrameEventArgs Args { get; set; }
            public required List<IDrawableObject> DrawableObjects { get; set; }

            IEnumerable<IDrawableObject> ISurfaceDrawArgs.DrawableObjects => this.DrawableObjects;
            public float TimeElapsed => this.Args.TimeElapsed;
            public float SceneTime => this.Args.SceneTime;
        }
        private DrawableArgs? _drawableArgs = null;
        private List<IDrawableObject> _drawableObjects = [];

        public void RenderSurfaces(IFrameEventArgs args)
        {
            // extract all root objects and get all sub-objects in this scene.
            this._extractedObjects.Clear();
            foreach (var obj in this._rootObjects)
            {
                if (!obj.IsDestroyed)
                {
                    obj.Extract(this._extractedObjects);
                }
            }
            // Get all IDrawables from extracted objects
            _drawableObjects.Clear();
            foreach (var obj in this._extractedObjects)
            {
                if (obj is IDrawableObject drawable)
                {
                    _drawableObjects.Add(drawable);
                }
            }
            this.UpdateDrawArgs(args, _drawableObjects);
            ISurfaceManager surfManager = this.SceneData.SurfaceManager;
            surfManager.DrawAll(this._drawableArgs);
        }

        [MemberNotNull(nameof(_drawableArgs))]
        private void UpdateDrawArgs(IFrameEventArgs args, List<IDrawableObject> drawableObjects)
        {
            if (this._drawableArgs is null)
            {
                this._drawableArgs = new DrawableArgs
                {
                    Args = args,
                    DrawableObjects = drawableObjects
                };
            }
            else
            {
                this._drawableArgs.Args = args;
                this._drawableArgs.DrawableObjects = drawableObjects;
            }
        }
    }
}

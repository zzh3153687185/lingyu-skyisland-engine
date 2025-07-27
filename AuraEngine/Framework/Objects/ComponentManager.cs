using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Objects
{
    public class ComponentManager<T> : GameObject<T>, IComponentManager where T : class, ISceneData
    {
        private readonly List<IGameObject> _rootObjects = [];

        protected void AppendRootObject(IGameObject obj)
        {
            this._rootObjects.Add(obj);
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

            foreach (PropertyInfo info in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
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
            this._extractedObjects.ForEach(s => s.Update(args)); 
        }
    }
}

using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Animation;

public class EasingManager : IEasingManager, IGameObject
{
    public static void Test()
    {
    }
    private ISceneData _data = null!;
    public ISceneData SceneData => _data;
    public bool IsDestroyed { get; private set; } = false;
    private List<IGameObject> _easingEvents = [];

    public void Initialize(ISceneData data)
    {
        this._data = data;
    }

    public virtual void Update(IFrameEventArgs args)
    {
        // do nothing.
    }

    public void Extract(ICollection<IGameObject> target)
    {
        this._easingEvents.Foreach(target.Add);
    }

    public virtual void InstanceDestroy(IFrameEventArgs args)
    {
        this.IsDestroyed = true;
    }

    public void AddInstance(IGameObject subObject)
    {
        this._easingEvents.Add(subObject);
    }
}

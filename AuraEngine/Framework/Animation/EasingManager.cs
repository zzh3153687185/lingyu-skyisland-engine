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
    public EasingBuilder<float> Create(float duration, float start, float end, EasingType type = EasingType.Linear)
    {
        return new EasingBuilder<float>(this, EasingUtil.DefaultEasings(duration, start, end, type));
    } 
    public EasingBuilder<vec2> Create(float duration, vec2 start, vec2 end, EasingType type = EasingType.Linear)
    {
        return new EasingBuilder<vec2>(this, EasingUtil.DefaultEasings<vec2>(duration, start, end, type));
    } 
    public EasingBuilder<vec3> Create(float duration, vec3 start, vec3 end, EasingType type = EasingType.Linear)
    {
        return new EasingBuilder<vec3>(this, EasingUtil.DefaultEasings<vec3>(duration, start, end, type));
    }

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
        this._easingEvents.RemoveAll(s => s.IsDestroyed);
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

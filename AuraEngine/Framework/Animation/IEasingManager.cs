using AuraEngine.Framework.Objects;

namespace AuraEngine.Framework.Animation;

public interface IEasingManager : IGameObject
{
    public EasingBuilder<float> Create(float duration, float start, float end, EasingType type = EasingType.Linear);
    public EasingBuilder<vec2e> Create(float duration, vec2 start, vec2 end, EasingType type = EasingType.Linear);
    EasingBuilder<vec3e> Create(float duration, vec3 start, vec3 end, EasingType type = EasingType.Linear);
}
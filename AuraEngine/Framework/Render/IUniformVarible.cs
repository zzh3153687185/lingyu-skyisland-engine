

namespace AuraEngine.Framework.Render;

public interface IUniformVarible
{
    void SetValue(float value);
    void SetValue(bool value);
    void SetValue(int value);
    void SetValue(vec2i value);
    void SetValue(vec2 value);
    void SetValue(vec3 value);
    void SetValue(vec4 value);
}
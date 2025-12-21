using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using AuraEngine.Utilities;

namespace AuraEngine.Framework.Render
{
    public class MGEffectUniformWrapper(EffectParameter parameter) : IUniformVarible
    {
        private readonly EffectParameter _parameter = parameter;
        public void SetValue(float value) => this._parameter.SetValue(value);
        public void SetValue(int value) => this._parameter.SetValue(value);
        public void SetValue(bool value) => this._parameter.SetValue(value);
        public void SetValue(vec2i value) => this._parameter.SetValue([value.X, value.Y]);
        public void SetValue(vec2 value) => this._parameter.SetValue(value);
        public void SetValue(vec3 value) => this._parameter.SetValue(value);
        public void SetValue(vec4 value) => this._parameter.SetValue(value);
        public void SetValue(Matrix value) => this._parameter.SetValue(value);
        public void SetValue(Texture2D value) => this._parameter.SetValue(value);
    }
}

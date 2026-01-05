using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;

namespace AuraEngine.Scenes;

public sealed partial class UIScene
{
    /// <summary>
    /// Background overlay that draws a gradient specific color on the left of the screen.
    /// </summary>
    private class BackgroundLeftOverlay(col color, float length) : GameEntity<UISceneData>
    {
        public float OverlayAlpha { get; set; } = 0f;
        private readonly float _length = length;
        private float _curLength = 0.0f;
        private col _col = color;

        public override void Update(IFrameEventArgs args)
        {
            this._curLength = Lerp(this._curLength, this._length, args.TimeElapsed * 0.15f);
        }

        public override void Draw(IFrameEventArgs args)
        {
            AuraSpriteBatch spb = GameStates.Global.SpriteBatch;

            vec2[] v = [
                new(0.0f, 0.85f),
                new(this._curLength - 0.005f, 0.36f),
                new(this._curLength + 0.035f, 0.0f),
            ];

            float bottom = this.Surface.XY(0, 1f).Y;

            for (int i = 0; i < v.Length - 1; i++)
            {
                float x1 = this.Surface.XY(v[i].X, 0.0f).X;
                float x2 = this.Surface.XY(v[i + 1].X, 0.0f).X;
                col c1 = this._col, c2 = this._col;
                float d1 = v[i].Y;
                float d2 = v[i + 1].Y;
                c1 *= d1;
                c2 *= d2;
                spb.DrawVertex(
                    Textures.PixUnit, 0.02f, [0, 1, 2, 0, 2, 3], null,
                    new Vp3c[] {
                                new(new vec3(x1, 0, 0), c1),
                                new(new vec3(x1, bottom, 0), c1),
                                new(new vec3(x2, bottom, 0), c2),
                                new(new vec3(x2, 0, 0), c2)
                    }
                );
            }
        }
    }
}

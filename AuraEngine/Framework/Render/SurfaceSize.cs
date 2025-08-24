using Microsoft.Xna.Framework;
using System;

namespace AuraEngine.Framework.Render
{
    public abstract class SurfaceSize
    {
        public abstract int Width { get; }
        public abstract int Height { get; }
        public abstract Matrix Transform { get; }

        private class AutoSize : SurfaceSize
        {
            public override int Width => GameStates.Global.Window.ClientBounds.Width;
            public override int Height => GameStates.Global.Window.ClientBounds.Height;

            public override Matrix Transform => Matrix.Identity;
        }
        private class ConstSize(int width, int height) : SurfaceSize
        {
            public override int Width => width;
            public override int Height => height;

            public override Matrix Transform => Matrix.Identity;
        }
        private class AspectRatioSize(int width, int height) : SurfaceSize
        {
            private float Scale => MathF.Min(
                (float)GameStates.Global.Window.ClientBounds.Width / width,
                (float)GameStates.Global.Window.ClientBounds.Height / height
            );

            public override int Width => (int)(width * this.Scale);
            public override int Height => (int)(height * this.Scale);

            public override Matrix Transform
            {
                get
                {
                    Matrix mat = Matrix.CreateScale(this.Scale);
                    mat.M33 = 1.0f;
                    return mat;
                }
            }
        }
        public static SurfaceSize Auto { get; internal set; } = new AutoSize();
        public static SurfaceSize Const(int width, int height) => new ConstSize(width, height);

        internal static SurfaceSize AspectRatio(int width, int height) => new AspectRatioSize(width, height);
    }
}

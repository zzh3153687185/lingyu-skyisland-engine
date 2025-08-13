namespace AuraEngine.Framework.Render
{
    public abstract class SurfaceSize
    {
        public abstract int Width { get; }
        public abstract int Height { get; }

        private class AutoSize : SurfaceSize
        {
            public override int Width => GameStates.Global.Window.ClientBounds.Width;

            public override int Height => GameStates.Global.Window.ClientBounds.Height;
        }
        private class ConstSize(int width, int height) : SurfaceSize
        {
            public override int Width => width;

            public override int Height => height;
        }
        public static SurfaceSize Auto { get; internal set; } = new AutoSize();
        public static SurfaceSize Const(int width, int height) => new ConstSize(width, height);
    }
}

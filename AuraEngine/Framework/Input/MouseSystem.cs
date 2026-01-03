using AuraEngine.Framework.Render; 
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System;

namespace AuraEngine.Framework.Input
{
    public static class MouseSystem
    {
        private static bool _lhd;
        private static bool _rhd;
        private static bool _mhd;
        private static bool _lclk;
        private static bool _rclk;
        private static bool _mclk;
        private static bool _lrls;
        private static bool _rrls;
        private static bool _mrls;

        public static vec2 RawPosition { get; private set; }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="surface"></param>
        /// <returns></returns>
        public static vec2 GetMouseXY(this ISurface surface)
        {
            vec2 real = RawPosition;
            vec2 surfSize = surface.XY(1f, 1f);
            vec2 xyCentre = surfSize / 2f;
            vec2 resolution = GameStates.Global.Window.Size;
            vec2 delta = real - resolution / 2f;

            delta /= MathF.Min(resolution.Y / surfSize.Y, resolution.X / surfSize.X);

            vec2 result = xyCentre + delta;
            return result * Matrix.Invert(surface.ViewTransform);
        }

        internal static void Update(GameTime _)
        {
            _lastState = _currentState;
            _currentState = Mouse.GetState();

            MouseWheelDelta = _currentState.ScrollWheelValue - _lastState.ScrollWheelValue;
            Moved = (PositionMoved = _lastState.Position != _currentState.Position) || MathF.Abs(MouseWheelDelta) > 0.1f || IsLeftClick();

            RawPosition = CurrentState.Position.ToVector2();

            //  Vector2 centre = data.MouseSpaceSize / 2f;
            //  Vector2 delta = real - data.Resolution / 2f;

            //  delta /= data.MouseViewportScale;

            //  Vector2 result = centre + delta;
            if (GameOnFocus)
            {
                //      _lastTransferredPos = TransferredPosition;
                //      TransferredPosition = result;
            }
            _lhd = _currentState.LeftButton == ButtonState.Pressed;
            _rhd = _currentState.RightButton == ButtonState.Pressed;
            _mhd = _currentState.MiddleButton == ButtonState.Pressed;
            _lclk = _lhd && _lastState.LeftButton == ButtonState.Released;
            _rclk = _rhd && _lastState.RightButton == ButtonState.Released;
            _mclk = _mhd && _lastState.MiddleButton == ButtonState.Released;
            _lrls = !_lhd && _lastState.LeftButton == ButtonState.Pressed;
            _rrls = !_rhd && _lastState.RightButton == ButtonState.Pressed;
            _mrls = !_mhd && _lastState.MiddleButton == ButtonState.Pressed;
        }
        private static MouseState _currentState, _lastState;

        private static bool GameOnFocus => GameStates.GameOnFocus;
        public static bool DisableNotFocused { get; set; } = true;
        public static bool Moved { get; private set; }
        public static bool PositionMoved { get; private set; }

        public static MouseState CurrentState => _currentState;

        public static float MouseWheelDelta { get; private set; } = 0f;

        public static bool IsLeftClick()
        {
            if (!GameOnFocus && DisableNotFocused) return false;
            return _lclk;
        }
        public static bool IsRightClick()
        {
            if (!GameOnFocus && DisableNotFocused) return false;
            return _rclk;
        }
        public static bool IsMiddleClick()
        {
            if (!GameOnFocus && DisableNotFocused) return false;
            return _mclk;
        }
        public static bool IsLeftDown()
        {
            if (!GameOnFocus && DisableNotFocused) return false;
            return _lhd;
        }
        public static bool IsMiddleDown()
        {
            if (!GameOnFocus && DisableNotFocused) return false;
            return _mhd;
        }
        public static bool IsRightDown()
        {
            if (!GameOnFocus && DisableNotFocused) return false;
            return _rhd;
        }
        public static bool IsLeftReleasing()
        {
            if (!GameOnFocus && DisableNotFocused) return false;
            return _lrls;
        }
        public static bool IsRightReleasing()
        {
            if (!GameOnFocus && DisableNotFocused) return false;
            return _rrls;
        }
        public static bool IsMiddleReleasing()
        {
            if (!GameOnFocus && DisableNotFocused) return false;
            return _mrls;
        }

        static MouseSystem()
        {
            GameStates.BeforeUpdate += Update;
        }
    }
}

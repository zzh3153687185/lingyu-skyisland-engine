using AuraEngine.AssetLoading;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Net.NetworkInformation;
using System.Transactions;

namespace AuraEngine.Framework.Scenes;

public sealed partial class CreateWorldScene
{
    private class BasicSettingWizard : Wizard
    {
        private class InputBox : TextEntity<ICreateWorldSceneData>
        {  
            protected vec2 CursorPlace { get; private set; }
            public int CursorIndex { get; private set; } = 0;
            public rect Bound { get; init; }

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this.Anchor = vec2.Zero;
            }

            bool _onFocus = false;

            float _mouseOn = 0.0f;
            float _focusOn = 0.0f;
            float _time = 0.0f;

            public override void Update(IFrameEventArgs args)
            {
                this.Centre = this.Bound.TopLeft + new vec2(5, 5);
                _time += args.TimeElapsed;
                this.Depth = 0.05f;
                bool mouseOn = this.Bound.Contains(this.Surface.GetMouseXY());
                if (MouseSystem.IsLeftClick())
                {
                    this._onFocus = mouseOn;
                    if (_onFocus) _time = 0.0f;
                }
                _mouseOn = Lerp(_mouseOn, mouseOn ? 1 : 0, args.TimeElapsed * 0.2f);
                _focusOn = Lerp(_focusOn, _onFocus ? 1 : 0, args.TimeElapsed * 0.2f);
                if (!_onFocus) return;
                this.CursorPlace = this.Centre;
                this.SceneData.IMM.MoveInputMethod(this.CursorPlace.ToPoint());
                base.Update(args);
                string g = this.SceneData.IMM.Read();
                if (g.IsBackspace()) this.DeleteText(g.Length);
                else if (g.NotNullOrEmpty()) this.AppendText(g);
                if (GameStates.KeyInput.OnPress(Keys.Right)) CursorRight();
                else if (GameStates.KeyInput.OnPress(Keys.Left)) CursorLeft();
            }

            private void CursorRight()
            {
                if (CursorIndex < this.Text.Length)
                    CursorIndex++;
            }
            private void CursorLeft()
            {
                if (CursorIndex > 0)
                    CursorIndex--;
            }

            private void DeleteText(int len)
            {
                _time = 0.0f;
                if (CursorIndex == 0) return;
                this.Text = this.Text[..(CursorIndex - Math.Min(CursorIndex, len))] + this.Text[CursorIndex..];
                CursorIndex-=len;
            }
            private void AppendText(string s)
            {
                _time = 0.0f;
                this.Text = CursorIndex switch
                {
                    0 => s + this.Text,
                    _ when CursorIndex == s.Length => this.Text + s,
                    _ => this.Text[..CursorIndex] + s + this.Text[CursorIndex..],
                };
                CursorIndex += s.Length;
            }

            private static col _offCol = new col(0.35f, 0.35f, 0.35f);
            private static col _onCol = new col(0.5f, 0.5f, 0.5f);
            private static col _enableCol = new col(0.7f, 0.6f, 0.4f);
            public override void Draw(IFrameEventArgs args)
            {
                if (!this.Visible) return;
                var spb = GameStates.Global.SpriteBatch;
                base.Draw(args);
                // back
                spb.Draw(
                    Textures.PixUnit, Bound, null, 
                    col.Black, 0f, vec2.Zero, vec2.One, 
                    SpriteEffects.None, 0.0f
                );
                // bound
                col boundCol = col.Lerp(col.Lerp(_offCol, _onCol, _mouseOn), _enableCol, _focusOn);
                var vertexs = this.Bound.GetVertexs();
                for(int i = 0; i < 4; i++)
                {
                    vec2 v1 = vertexs[i], v2 = vertexs[(i + 1) & 3];
                    DrawingUtil.DrawLine(v1, v2, 3f, boundCol, 0.1f, Textures.PixUnit);
                }
                // cursor
                vec2 pos = this.Centre + this.Font.MeasureString(this.Text[..this.CursorIndex]) * this.Scale * vec2.UnitX;
                if (_time % 50f < 25f && this._onFocus)
                    DrawingUtil.DrawLine(
                        pos + new vec2(1, 2f), pos + new vec2(1, this.Bound.Height - 12f), 
                        1f, col.White, 0.15f, Textures.PixUnit);
            }
        }

        private TextEntity _labelNaming = null!, _labelSeed = null!, _title = null!;
        private InputBox _boxNaming = null!, _boxSeed = null!;

        public override void Update(IFrameEventArgs args)
        {
#if DEBUG
            if (GameStates.KeyInput.OnPress(Keys.R))
            {
                this.Extract().Foreach(s => { if (s != this) s.InstanceDestroy(args); });
                this.Start();
            }
#endif
        }
        public override void Start()
        {
            var surf = this.SceneData.SurfaceManager.Default;
            this.SceneData.EasingManager.Create(60f, col.Black.ToVector3(), new(0.25f, 0.15f, 0.125f), EasingType.EaseOutQuad)
                .Run(s => surf.BackgroundColor = new col(s));

            _title = new()
            {
                Surface = surf,
                Text = Localization.CreateWizardTitle,
                Centre = surf.XY(0.5f, 0.095f),
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 2f,
            };
            this.AddInstance(_title);

            _labelNaming = new() { 
                Surface = surf,
                Text = Localization.CreateWizardNaming,
                Centre = surf.XY(0.25f, 0.18f),
                Anchor = vec2.Zero,
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 2f,
                Scale = 0.666f
            };
            this.AddInstance(_labelNaming); 

            _boxNaming = new()
            {
                Surface = surf,
                Bound = new rect(surf.XY(0.26f, 0.25f), surf.XY(0.74f - 0.26f, 0.08f)),
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 2f,
                Scale = 0.75f
            };
            this.AddInstance(_boxNaming);

            _labelNaming = new()
            {
                Surface = surf,
                Text = Localization.CreateWizardSeed,
                Centre = surf.XY(0.25f, 0.38f),
                Anchor = vec2.Zero,
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 2f,
                Scale = 0.666f
            };
            this.AddInstance(_labelNaming);

            _boxSeed = new()
            {
                Surface = surf,
                Bound = new rect(surf.XY(0.26f, 0.45f), surf.XY(0.74f - 0.26f, 0.08f)),
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 2f,
                Scale = 0.75f
            };
            this.AddInstance(_boxSeed);

            base.Start();
        }
    }
}
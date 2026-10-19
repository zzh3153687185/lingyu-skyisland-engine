using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Generic;

namespace AuraEngine.Framework.Render
{
    public class FontWrapper
    {
        public SpriteFont Font { get; private set; }

        private readonly Dictionary<char, int> _charIndex = [];

        public FontWrapper(SpriteFont font)
        {
            this.Font = font;
            this.Font.DefaultCharacter ??= '?';
            for (int i = 0; i < this.Font.Glyphs.Length; i++)
            {
                this._charIndex[this.Font.Glyphs[i].Character] = i;
            }
        }
        public FontWrapper(string path, ContentManager cm)
        {
            this.Font = cm.Load<SpriteFont>(path);
            this.Font.DefaultCharacter ??= '?';
            for (int i = 0; i < this.Font.Glyphs.Length; i++)
            {
                this._charIndex[this.Font.Glyphs[i].Character] = i;
            }
        }

        internal unsafe int GetGlyphIndexOrDefault(char c)
        {
            if (this._charIndex.TryGetValue(c, out int index)) return index;
            return this._charIndex[this.Font.DefaultCharacter ?? '?'];
        }
        public vec2 MeasureChar(char ch)
        {
            return this.Font.Glyphs[this.GetGlyphIndexOrDefault(ch)].Cropping.Size.ToVector2();
        }
        public vec2 MeasureString(string str)
        {
            return this.Font.MeasureString(str);
        }

        public void OnLoad(ContentManager content, string path)
        {
            this.Font = content.Load<SpriteFont>(path);
            this.Font.DefaultCharacter ??= '?';
            this._charIndex.Clear();
            for (int i = 0; i < this.Font.Glyphs.Length; i++)
            {
                this._charIndex[this.Font.Glyphs[i].Character] = i;
            }
        }
    }
}

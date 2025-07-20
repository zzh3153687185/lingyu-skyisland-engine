using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace AuraEngine.Framework.Render
{
    public partial class AuraSpriteBatch
    {
        private class AuraSpriteBatcher(GraphicsDevice graphicsDevice, AuraSpriteBatch ufSpriteBatch)
        {
            private readonly List<SpriteBatchItem> _items = new(256);

            internal void Insert(SpriteBatchItem item)
            {
                this._items.Add(item);
            }

            internal void DrawBatch(SpriteSortMode sortMode)
            {
                ufSpriteBatch.ApplyEffect();
                this._lastPass = ufSpriteBatch._spritePass;
                SpriteBatchItem[] _current;
                _current = [.. this._items];
                if (_current.Length == 0) return;
                if ((uint)(sortMode - 2) <= 2u) Array.Sort(_current);
                for (int i = 0; i < _current.Length; i++)
                {
                    IShader effect = _current[i].SpriteShader;

                    if (effect != null)
                    {
                        ObjectDisposedException.ThrowIf(effect.Disposed, effect);
                        if (effect != ufSpriteBatch._effect) effect.Apply();
                    }
                    effect ??= ufSpriteBatch._effect;

                    if (effect == null)
                        this.DrawItem(_current[i]);
                    else
                    {
                        this.DrawItemSampler(effect, _current[i]);
                    }
                }
                this._items.Clear();
            }

            private EffectPass? _lastPass;
            private IShader? _lastShader;
            private void DrawItem(SpriteBatchItem item)
            {
                if (this._lastPass != ufSpriteBatch._spritePass)
                {
                    ufSpriteBatch._spritePass.Apply();
                    this._lastPass = ufSpriteBatch._spritePass;
                    this._lastShader = null;
                }
                graphicsDevice.Textures[0] = item.Texture;
                graphicsDevice.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, item.Vertexs, 0, item.Vertexs.Length, item.Indices, 0, item.PrimitiveCount, VertexPositionColorTexture.VertexDeclaration);
            }
            private void DrawItemSampler(IShader effect, SpriteBatchItem item)
            {
                if (this._lastShader == effect && this._lastPass == effect.InnerEffect.CurrentTechnique.Passes[0])
                {
                    graphicsDevice.Textures[0] = item.Texture;
                    graphicsDevice.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, item.Vertexs, 0, item.Vertexs.Length, item.Indices, 0, item.PrimitiveCount, VertexPositionColorTexture.VertexDeclaration);
                    return;
                }
                this._lastShader = effect;
                this._lastPass = effect.InnerEffect.CurrentTechnique.Passes[0];

                this._lastPass.Apply();
                graphicsDevice.Textures[0] = item.Texture;
                effect.ApplyTextures(1);

                graphicsDevice.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, item.Vertexs, 0, item.Vertexs.Length, item.Indices, 0, item.PrimitiveCount, VertexPositionColorTexture.VertexDeclaration);
            }
        }
    }
}
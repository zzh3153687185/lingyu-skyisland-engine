using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace AuraEngine.Framework.Render
{
    public partial class AuraSpriteBatch
    {
        private class AuraSpriteBatcher(GraphicsDevice graphicsDevice, AuraSpriteBatch auraSpriteBatch)
        {
            private readonly List<SpriteBatchItem> _items = new(256);

            internal void Insert(SpriteBatchItem item)
            {
                this._items.Add(item);
            }

            internal void DrawBatch(SpriteSortMode sortMode)
            { 
                this._lastPass = auraSpriteBatch._spritePass;
                SpriteBatchItem[] _current;
                _current = [.. this._items];
                if (_current.Length == 0) return;
                if ((uint)(sortMode - 2) <= 2u) Array.Sort(_current);
                for (int i = 0; i < _current.Length; i++)
                {
                    IShader? effect = _current[i].SpriteShader;

                    if (effect != null)
                    {
                        ObjectDisposedException.ThrowIf(effect.Disposed, effect);
                    }
                    effect ??= auraSpriteBatch._effect; 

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
                if(_lastPass != null)
                {
                    _lastPass = null; _lastShader = null;
                    auraSpriteBatch._spritePass.Apply(); 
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
                effect.ApplyParameters();
                effect.ApplyTextures(1);
                this._lastShader = effect;
                this._lastPass = effect.InnerEffect.CurrentTechnique.Passes[0];
                var paramResolution = effect.InnerEffect.Parameters["iResolution"];
                if(paramResolution != null)
                {
                    float t = float.MaxValue, b = float.MinValue, l = float.MaxValue, r = float.MinValue;
                    foreach(var vertex in item.Vertexs)
                    {
                        if (vertex.Position.X < l) l = vertex.Position.X;
                        if (vertex.Position.X > r) r = vertex.Position.X;
                        if (vertex.Position.Y < t) t = vertex.Position.Y;
                        if (vertex.Position.Y > b) b = vertex.Position.Y;
                    }
                    paramResolution.SetValue(new vec2(r - l, b - t));
                }

                this._lastPass.Apply();
                graphicsDevice.Textures[0] = item.Texture;

                graphicsDevice.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, item.Vertexs, 0, item.Vertexs.Length, item.Indices, 0, item.PrimitiveCount, VertexPositionColorTexture.VertexDeclaration);
            }
        }
    }
}
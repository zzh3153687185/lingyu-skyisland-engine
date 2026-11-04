using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using AuraEngine.Utilities;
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

                    if (effect is null) 
                        this.DrawItem(_current[i]);
                    else
                    {
                        this.DrawItemSampler(effect, _current[i]);
                    }
                }
                _lastShader = null;
                this._items.Clear();
            }
             
            private IShader? _lastShader;
            private void DrawItem(SpriteBatchItem item)
            { 
                if(_lastShader != null)
                {
                    _lastShader = null;
                    auraSpriteBatch._spritePass.Apply(); 
                }
                graphicsDevice.Textures[0] = item.Texture;
                DrawItemPrimitives(item, VertexPositionColorTexture.VertexDeclaration);
            }
            private void DrawItemSampler(IShader effect, SpriteBatchItem item)
            {
                if (this._lastShader == effect)
                {
                    graphicsDevice.Textures[0] = item.Texture;
                    DrawItemPrimitives(item, VertexPositionColorTexture.VertexDeclaration);
                    return;
                }
                
                if (effect is MGShader mgEff)
                {
                    var paramResolution = mgEff.InnerEffect.Parameters["iResolution"];
                    if (paramResolution is not null)
                    {
                        float t = float.MaxValue, b = float.MinValue, l = float.MaxValue, r = float.MinValue;
                        foreach (var vertex in item.Vertexs)
                        {
                            if (vertex.Position.X < l) l = vertex.Position.X;
                            if (vertex.Position.X > r) r = vertex.Position.X;
                            if (vertex.Position.Y < t) t = vertex.Position.Y;
                            if (vertex.Position.Y > b) b = vertex.Position.Y;
                        }
                        paramResolution.SetValue(new vec2(r - l, b - t));
                    }
                }

                effect.ApplyParameters();
                this._lastShader = effect;

                this._lastShader.ApplyEffect();

                graphicsDevice.Textures[0] = item.Texture;
                effect.ApplyTextures(1);
                DrawItemPrimitives(item, Vp3ct.VertexDeclaration);
            }

            private void DrawItemPrimitives(SpriteBatchItem item, VertexDeclaration declaration)
            {
                // Apply after the item's effect, and restore exactly that effect's sampler.
                // Text filtering must not bleed into the next pixel-art sprite, even on error.
                SamplerState previous = graphicsDevice.SamplerStates[0];
                SamplerState? selected = item.SamplerOverride;
                try
                {
                    if (selected is not null) graphicsDevice.SamplerStates[0] = selected;
                    graphicsDevice.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, item.Vertexs, 0, item.Vertexs.Length, item.Indices, 0, item.PrimitiveCount, declaration);
                }
                finally
                {
                    if (selected is not null) graphicsDevice.SamplerStates[0] = previous;
                }
            }
        }
    }
}

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Objects
{
    public abstract class Scene<T> : IScene where T : class, ISceneData
    {
        public required T Data { get; init; }

        ISceneData IScene.Data => this.Data;

        public abstract void Update(GameTime args);
        public abstract RenderTarget2D Draw(GameTime args);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Framework
{
    public interface IGameEventArgs
    {
        private class EmptyArgsProvider : IGameEventArgs
        {
            public float SceneTime => 0f;
        }
        public static IGameEventArgs Empty { get; } = new EmptyArgsProvider();
        public float SceneTime { get; }
    }
}

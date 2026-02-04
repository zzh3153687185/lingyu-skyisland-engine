using System.Collections.Generic;
using System.Reflection;

namespace AuraEngine.Framework
{
    public static partial class GameStates
    {
        public interface IInitializeData
        {
            IReadOnlyList<Assembly>? LoadedAssemblies { get; }
            /// <summary>
            /// Gets the list of methods that must be called to initialize. <br/>
            /// Some methods may have not been called in this list.
            /// </summary>
            IReadOnlyList<(MethodInfo method, int timeMs)>? InitializeMethods { get; }
            /// <summary>
            /// Gets the count of methods that have been initialized. <br/>
            /// The method that is not initialized will not be counted. <br/>
            /// </summary>
            int InitializedMethodCount { get; }
            MethodInfo? ExecutingMethod { get; }
        }
        private class InitializeDataSource : IInitializeData
        {
            public IReadOnlyList<Assembly>? LoadedAssemblies { get; set; }
            public IReadOnlyList<(MethodInfo method, int timeMs)>? InitializeMethods { get; internal set; }

            public int InitializedMethodCount => initializedMethodCount;

            public MethodInfo? ExecutingMethod { get; internal set; }

            public volatile int initializedMethodCount = 0;
        }
    }
}

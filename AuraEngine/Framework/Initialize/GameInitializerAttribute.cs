using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Initialize
{
    /// <summary>
    /// Attribute to mark methods that will be called during the game initialization phase.<br/>
    /// The methods marked must be static and return void.<br/>
    /// <paramref name="estimatedWorkTime"/> is the estimated time in milliseconds for the method to complete its work.<br/>
    /// Methods with lower estimated time will be called first.<br/>
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    internal class GameInitializerAttribute(int estimatedWorkTime = 5, Type? dependency = null) : Attribute
    {
        /// <summary>
        /// Estimated time in milliseconds for the method to complete its work.<br/>
        /// Methods with lower estimated time will be called first.
        /// </summary>
        public int EstimatedWorkTime => estimatedWorkTime;

        /// <summary>
        /// The method in type which must be initialized earlier.
        /// </summary>
        public Type? Dependency => dependency;
    }
}

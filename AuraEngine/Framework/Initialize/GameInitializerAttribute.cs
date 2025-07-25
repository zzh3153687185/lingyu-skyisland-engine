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
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    internal class GameInitializerAttribute : Attribute
    {
    }
}

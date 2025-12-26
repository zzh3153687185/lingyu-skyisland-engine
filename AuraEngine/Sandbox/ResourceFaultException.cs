using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

/// <summary>
/// Throw when a module of world is required but missing.
/// </summary>
[Serializable]
public class ModuleMissingException : ApplicationException
{
    public ModuleMissingException() { }
    public ModuleMissingException(string message) : base(message) { }
    public ModuleMissingException(string message, Exception inner) : base(message, inner) { } 
}

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace AuraEngine.Framework;

/// <summary>
/// Throw when a resource file is found but cannot be loaded or is corrupted.
/// </summary>
[Serializable]
public class ResourceFaultException : ApplicationException
{
    public ResourceFaultException() { }
    public ResourceFaultException(string message) : base(message) { }
    public ResourceFaultException(string message, Exception inner) : base(message, inner) { } 
}

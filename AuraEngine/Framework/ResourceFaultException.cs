using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace AuraEngine.Framework;

[Serializable]
public class ResourceFaultException : Exception
{
    public ResourceFaultException() { }
    public ResourceFaultException(string message) : base(message) { }
    public ResourceFaultException(string message, Exception inner) : base(message, inner) { } 
}
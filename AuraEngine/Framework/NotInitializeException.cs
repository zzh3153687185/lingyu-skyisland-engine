using System;

namespace AuraEngine.Framework;

/// <summary>
/// Throw when using an object which is not initialized.
/// </summary>
[Serializable]
public class NotInitializeException : ApplicationException
{
    public NotInitializeException() : base("You cannot use this object before its initialization.") { }
    public NotInitializeException(string message) : base(message) { }
    public NotInitializeException(string message, Exception inner) : base(message, inner) { } 
}
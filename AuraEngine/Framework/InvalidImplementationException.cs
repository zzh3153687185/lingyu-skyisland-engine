using System;

namespace AuraEngine.Framework;

public class InvalidImplementationException : ApplicationException
{
    public InvalidImplementationException(string  message) : base(message) { }
}

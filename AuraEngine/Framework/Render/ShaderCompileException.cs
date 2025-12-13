using System;

namespace AuraEngine.Framework.Render;

public class ShaderCompileException : Exception
{
    public ShaderCompileException(string message) : base(message) { }
}


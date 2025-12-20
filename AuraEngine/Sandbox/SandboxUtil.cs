using System;

namespace AuraEngine.Sandbox;

public static class SandboxUtil
{
    extension(Type type)
    {
        public string SandboxName => $"{type.Namespace}:{type.Name}";
    }
}
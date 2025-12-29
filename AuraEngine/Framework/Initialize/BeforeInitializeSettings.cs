using AuraEngine.Framework.Objects;
using System;

namespace AuraEngine.Framework.Initialize;

public static class BeforeInitializeSettings
{
    public static Type? IntroScene
    {
        get => field; 
        set
        {
            if (value is null)
            {
                field = null; return;
            }
            if (!value.IsAssignableTo(typeof(IScene)))
                throw new ArgumentException("IntroScene must implement IScene interface.");
            field = value;
        }
    }
}

using System;

namespace AuraEngine.Sandbox;

public readonly struct PlayerIdentityToken
{
    public string Name { get; init; }
    public Guid? Identity { get; init; }
}

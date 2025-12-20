using AuraEngine.Framework;
using System;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public readonly struct PlayerIdentityToken
{
    public string Name { get; init; }

    [JsonConverter(typeof(NullableGuidJsonConverter))]
    public Guid? Identity { get; init; } 
}

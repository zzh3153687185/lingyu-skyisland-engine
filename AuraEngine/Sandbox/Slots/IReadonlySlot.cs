using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox.Slots;

public interface IReadonlySlot
{
    ItemRegistery Stored { get; }
    [JsonIgnore]
    int Id { get; }
    int Port { get; }
}
using System;
using System.Diagnostics.CodeAnalysis;

namespace AuraEngine.Profile;

public interface IProfileEntry
{ 
    object? DeserializedData { get; }
    [MemberNotNullWhen(true, nameof(DeserializedData))]
    bool DeserializeSuccessful { get; }
    bool Dirty { get; }
    bool LoadSuccessful { get; }
    string Path { get; }
    bool Disposed { get; }
    Action? BeforeSave { get; set; }
    ReadOnlySpan<byte> Data { get; }

    void Dispose();
    void Save(byte[] data, bool writeFile = true);
    void Save(object obj, bool writeFile = true);
    bool TryDeseralize<T>([NotNullWhen(true)] out T? result);
    bool TryDeseralize(Type type, [NotNullWhen(true)] out object? result);
}
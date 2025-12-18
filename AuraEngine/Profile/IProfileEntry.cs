using System;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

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

    /// <summary>
    /// Deletes the current resource and relative files. Discard all changes.
    /// </summary>
    void Delete();

    /// <summary>
    /// Releases all resources used by the object and saves any unsaved changes.
    /// </summary>
    /// <remarks>If there are unsaved changes, this method will persist them before disposing of the
    /// object, which may block the current thread. After calling this method, the object should not be used.</remarks>
    void Dispose();

    /// <summary>
    /// Call this method when you use Buffer.MemoryCopy to modify the data array which causes dirty is not marked.
    /// </summary>
    void MarkDirty();

    /// <summary>
    /// Saves the current data to the profile path. <br/>
    /// If write file is false, this profile will be marked dirty and not call IO to write file.
    /// </summary>
    /// <param name="data"></param>
    void Save(byte[] data, bool writeFile = true);

    /// <summary>
    /// Saves the given object to the profile path. The object will be serialized to JSON format into data array before saving. <br/>
    /// If write file is false, this profile will be marked dirty and not call IO to write file.
    /// </summary>
    /// <param name="obj"></param>
    /// <param name="writeFile"></param>
    void Save(object obj, bool writeFile = true, JsonSerializerOptions? options = null);

    /// <summary>
    /// Saves the current byte data to the file system if changes have been made since the last save.
    /// </summary>
    /// <remarks>This method writes the internal byte array to the file specified only if the data is marked as dirty. The operation
    /// is thread-safe and will not perform any action if there are no changes to save.</remarks>
    void SaveBytes();

    /// <summary>
    /// Attempts to deserialize the loaded data into the specified type. Ensure that Load was successful before calling this method.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    /// <exception cref="InvalidOperationException"></exception>
    bool TryDeseralize<T>([NotNullWhen(true)] out T? result, JsonSerializerOptions? options = null);
    bool TryDeseralize(Type type, [NotNullWhen(true)] out object? result);
}
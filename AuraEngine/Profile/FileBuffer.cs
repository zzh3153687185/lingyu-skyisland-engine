using AuraEngine.Framework.Initialize;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace AuraEngine.Profile;

public class FileBuffer
{
    public static string ProfileDirectory { get; } = "Profiles";
    public static string WorldDirectory { get; } = "Worlds";

    private class ProfileEntry : IProfileEntry
    {
        public bool Disposed { get; private set; } = false;
        public string Path { get; private init; } = string.Empty;
        public string Name => field ??= System.IO.Path.GetRelativePath(ProfileDirectory, this.Path);

        public ReadOnlySpan<byte> Data => this._data;
        private byte[]? _data;

        public object? DeserializedData { get; private set; }

        /// <summary>
        /// Indicates whether the data has been modified in memory but not yet saved to disk.
        /// </summary>
        public bool Dirty { get; private set; } = false;

        /// <summary>
        /// Indicates whether loading the profile data from disk was successful. If true, Data array is guaranteed to be non-null.
        /// </summary> 
        public bool LoadSuccessful => this._data != null;

        /// <summary>
        /// Indicates whether deserialization was successful. If true, DeserializedData is guaranteed to be non-null.
        /// </summary>
        [MemberNotNullWhen(true, nameof(DeserializedData))]
        public bool DeserializeSuccessful => this.DeserializedData != null;

        public Action? BeforeSave { get; set; }

        private readonly ReaderWriterLockSlim _lock = new();

        public static ProfileEntry Load(string path)
        {
            string fullPath = System.IO.Path.Combine(ProfileDirectory, path);

            // if path does not exist, return a failed entry
            if (!File.Exists(fullPath))
            {
                return new ProfileEntry
                {
                    Path = fullPath,
                    _data = null
                };
            }

            byte[] data = File.ReadAllBytes(fullPath);
            return new ProfileEntry
            {
                Path = fullPath,
                _data = data
            };
        }
        public static ProfileEntry LoadOrCreate(string path, Func<object> defaultFactory)
        {
            string fullPath = System.IO.Path.Combine(ProfileDirectory, path);
            byte[] data;
            // if path does not exist, serialize the object and save it
            if (!File.Exists(fullPath))
            {
                object defaultObj = defaultFactory.Invoke();
                string json = JsonSerializer.Serialize(defaultObj);
                data = Encoding.UTF8.GetBytes(json);
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath) ?? ProfileDirectory);
                File.WriteAllBytes(fullPath, data);
                return new ProfileEntry
                {
                    Path = fullPath,
                    _data = data,
                    DeserializedData = defaultObj
                };
            }

            data = File.ReadAllBytes(fullPath);
            return new ProfileEntry
            {
                Path = fullPath,
                _data = data
            };
        }
        public static ProfileEntry LoadOrCreate(string path, object defaultObj)
        {
            string fullPath = System.IO.Path.Combine(ProfileDirectory, path);
            byte[] data;
            // if path does not exist, serialize the object and save it
            if (!File.Exists(fullPath))
            {
                string json = JsonSerializer.Serialize(defaultObj);
                data = Encoding.UTF8.GetBytes(json);
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath) ?? ProfileDirectory);
                File.WriteAllBytes(fullPath, data);
                return new ProfileEntry
                {
                    Path = fullPath,
                    _data = data,
                    DeserializedData = defaultObj
                };
            }

            data = File.ReadAllBytes(fullPath);
            return new ProfileEntry
            {
                Path = fullPath,
                _data = data
            };
        }
        public static ProfileEntry LoadOrCreate(string path, byte[] defaultData)
        {
            string fullPath = System.IO.Path.Combine(ProfileDirectory, path);
            if (!File.Exists(fullPath))
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath) ?? ProfileDirectory);
                File.WriteAllBytes(fullPath, defaultData);
                return new ProfileEntry
                {
                    Path = fullPath,
                    _data = defaultData,
                };
            }

            defaultData = File.ReadAllBytes(fullPath);
            return new ProfileEntry
            {
                Path = fullPath,
                _data = defaultData
            };
        }
        public bool TryDeseralize<T>([NotNullWhen(true)] out T? result, JsonSerializerOptions? options = null)
        {
            this._lock.EnterUpgradeableReadLock();
            try
            {
                if (this.DeserializeSuccessful && this.DeserializedData is T t)
                {
                    result = t;
                    return true;
                }
                if (this._data is null)
                    throw new InvalidOperationException("Cannot deserialize data that was not loaded successfully.");

                this._lock.EnterWriteLock();
                try
                {
                    string json = Encoding.UTF8.GetString(this._data);
                    T? ret = JsonSerializer.Deserialize<T>(json, options);
                    if (ret is null)
                    {
                        result = default;
                        return false;
                    }
                    result = ret;
                    this.DeserializedData = ret;
                    return true;
                }
                catch
                {
                    result = default;
                    return false;
                }
                finally
                {
                    this._lock.ExitWriteLock();
                }
            }
            finally
            {
                this._lock.ExitUpgradeableReadLock();
            }
        }
        public bool TryDeseralize(Type type, [NotNullWhen(true)] out object? result)
        {
            this._lock.EnterUpgradeableReadLock();
            try
            {
                if (this.DeserializeSuccessful && this.DeserializedData.GetType().IsAssignableTo(type))
                {
                    result = this.DeserializedData;
                    return true;
                }
                if (this._data is null)
                    throw new InvalidOperationException("Cannot deserialize data that was not loaded successfully.");

                this._lock.EnterWriteLock();
                try
                {
                    string json = Encoding.UTF8.GetString(this._data);
                    object? ret = JsonSerializer.Deserialize(json, type);
                    if (ret is null)
                    {
                        result = default;
                        return false;
                    }
                    result = ret;
                    this.DeserializedData = ret;
                    return true;
                }
                catch
                {
                    result = default;
                    return false;
                }
                finally
                {
                    this._lock.ExitWriteLock();
                }
            }
            finally
            {
                this._lock.ExitUpgradeableReadLock();
            }
        }

        public void MarkDirty()
        {
            this.Dirty = true;
        }

        public void Save(object obj, bool writeFile = true, JsonSerializerOptions? options = null)
        {
            this.DeserializedData = obj;
            string json = JsonSerializer.Serialize(obj, options);
            byte[] data = Encoding.UTF8.GetBytes(json);
            this.Save(data, writeFile);
        }

        public void Save(byte[] data, bool writeFile = true)
        {
            if (this._data is null || !this.Data.SequenceEqual(data))
            {
                this._lock.EnterWriteLock();
                try
                {
                    this._data = data;
                    this.DeserializedData = null;
                    if (writeFile)
                    {
                        File.WriteAllBytes(this.Path, data);
                        this.Dirty = false;
                    }
                    else
                        this.Dirty = true;
                }
                finally
                {
                    this._lock.ExitWriteLock();
                }
            }
        }

        public void SaveBytes()
        {
            if (this._data != null && this.Dirty)
            {
                this.Dirty = false;
                this._lock.EnterReadLock();
                try
                {
                    File.WriteAllBytes(this.Path, this._data);
                }
                finally
                {
                    this._lock.ExitReadLock();
                }
            }
        }

        public void Dispose()
        {
            if (this.Dirty)
            {
                this.SaveBytes();
            }
            this.Disposed = true;
            this._data = null; this.DeserializedData = null;
        }

        public void Delete()
        {
            this.Disposed = true;
            if (this.LoadSuccessful)
            {
                File.Delete(this.Path);
            }
            this._data = null; this.DeserializedData = null;
        }
    }

    [GameInitializer(estimatedWorkTime: 1)]
    public static void Initialize()
    {

    }

    private readonly Dictionary<string, ProfileEntry> _profiles = [];
    public IProfileEntry Load(string path)
    {
        if (this._profiles.TryGetValue(path, out var entry))
        {
            if (entry.Disposed)
                this._profiles.Remove(path);
            else
                return entry;
        }
        entry = ProfileEntry.Load(path);
        this._profiles[path] = entry;
        return entry;
    }
    public IProfileEntry LoadOrCreate(string path, Func<object> objFactory)
    {
        if (this._profiles.TryGetValue(path, out var entry))
        {
            if (entry.Disposed)
                this._profiles.Remove(path);
            else
                return entry;
        }
        entry = ProfileEntry.LoadOrCreate(path, objFactory);
        this._profiles[path] = entry;
        return entry;
    }
    public IProfileEntry LoadOrCreate(string path, object obj)
    {
        if (this._profiles.TryGetValue(path, out var entry))
        {
            if (entry.Disposed)
                this._profiles.Remove(path);
            else
                return entry;
        }
        entry = ProfileEntry.LoadOrCreate(path, obj);
        this._profiles[path] = entry;
        return entry;
    }
    public IProfileEntry LoadOrCreate(string path, byte[] data)
    {
        if (this._profiles.TryGetValue(path, out var entry))
        {
            if (entry.Disposed)
                this._profiles.Remove(path);
            else
                return entry;
        }
        entry = ProfileEntry.LoadOrCreate(path, data);
        this._profiles[path] = entry;
        return entry;
    }

    /// <summary>
    /// Event invoked before saving all dirty profiles to disk. 
    /// </summary>
    public event Action? BeforeSave = null;

    /// <summary>
    /// Saves all dirty profiles to disk. Invoke BeforeSave event before saving.
    /// </summary>
    public IEnumerable<Exception> SaveAll()
    {
        BeforeSave?.Invoke();
        List<string> disposed = [];
        List<Exception> exceptions = [];
        this._profiles.Foreach(s =>
        {
            try
            {
                s.Value.BeforeSave?.Invoke();
            }
            catch (Exception e)
            {
                exceptions.Add(e);
            }
        });
        foreach (var entry in this._profiles.Values.Where(e => e.Dirty))
        {
            if (entry.Disposed) disposed.Add(entry.Name);
            else if (!entry.Data.IsEmpty)
            {
                entry.SaveBytes();
            }
        }

        foreach (string path in disposed)
        {
            this._profiles.Remove(path);
        }

        return exceptions;
    }
    /*    public void Save(string path, byte[] data, bool writeFile = true)
        {
            if (_profiles.TryGetValue(path, out var entry))
            {
                entry.Save(data, writeFile);
            }
            else
            {
                entry = ProfileEntry.LoadOrCreate(path, data);
                _profiles[path] = entry;
            }
        }
        public void Save(string path, object obj, bool writeFile = true)
        {
            string json = JsonSerializer.Serialize(obj);
            byte[] data = Encoding.UTF8.GetBytes(json);
            Save(path, data, writeFile);
        }*/
}

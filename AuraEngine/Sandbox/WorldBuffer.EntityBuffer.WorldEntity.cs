
using AuraEngine.Framework;
using AuraEngine.Profile;
using System;

namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{ 
    public const string ENTITY_DAT_DIRECTORY = "Entities";
    public const string ENTITY_DAT_EXTENSION = "dat";

    public partial class EntityBuffer
    {
        private class WorldEntity<T> : IWorldEntity<T> where T : IEntityData
        {  
            public Guid Id { get; private set; } = Guid.NewGuid();
            public vec2 Location => this.Data.Location;
            public float Rotation => this.Data.Rotation;
            public EntityTemplate Template { get; private set; }

            public bool Disposed { get; private set; }

            private string Path => System.IO.Path.Combine(
                FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
                ENTITY_DAT_DIRECTORY, $"{this.Id}.{ENTITY_DAT_EXTENSION}");

            public T Data { get; private set; }
            IEntityData IWorldEntity.Data => this.Data;
            private readonly World _world;

            private readonly IProfileEntry _profile;

            public WorldEntity(World world, Guid id, T data)
            {
                this.Id = id;
                this.Data = data;
                this._world = world;
                this._profile = world.Files.Load(this.Path);
                this.Template = world.WorldTable.GetEntity(data.TemplateId);
                this._profile.Save(data, false);
            }
            public WorldEntity(World world, Guid id)
            {
                this.Id = id;
                this._world = world;
                this._profile = world.Files.Load(this.Path);
                if (this._profile.TryDeseralize(out T? data))
                {
                    this.Data = data;
                    this.Template = world.WorldTable.GetEntity(this.Data.TemplateId);
                }
                else
                {
                    throw new ResourceFaultException($"The data of entity at id {id} cannot deserialize to proper {typeof(T).Name} instance.");
                }
            }
            public WorldEntity(World world, IDType templateId, Guid entityId)
            {
                if (typeof(T) != typeof(EntityData) && typeof(T) != typeof(IEntityData))
                    throw new InvalidImplementationException("Using template to initialize this world entity must use base type as generic parameter.");
                this.Id = entityId;
                this._world = world;
                var type =
                    this._world.WorldTable.GetEntity(templateId).EntityDataType;
                this._profile = world.Files.Load(this.Path);
                if (this._profile.TryDeseralize(type, out object? d) && d is T data)
                {
                    this.Data = data;
                    this.Template = world.WorldTable.GetEntity(this.Data.TemplateId);
                }
                else
                {
                    throw new ResourceFaultException($"The data of entity at id {entityId} cannot deserialize to proper {type.Name} instance.");
                }
            }

            public void UIUpdate(IFrameEventArgs args)
            {
                this.Template.UIUpdate(this, args);
            }

            public void FlushToProfile(bool writeToFile)
            {
                this._profile.Save(this.Data, writeToFile);
            }

            public void Dispose()
            {
                if (Disposed) return;
                this.FlushToProfile(true);
                this._profile.Dispose();
                this.Disposed = true;
            }

            public void Delete()
            {
                if (Disposed) return;
                _world.WorldTable.GetEntity(this.Data.TemplateId).Delete(this);
                this._profile.Delete();
                this.Disposed = true;
            }
        }
    }
}

using AuraEngine.Framework;
using AuraEngine.Profile;
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{
    public const string ENTITY_DAT_DIRECTORY = "Entities";
    public const string ENTITY_DAT_EXTENSION = "dat";

    public partial class EntityBuffer
    {
        private class WorldEntity<T> : IWorldEntity<T> where T : IEntityData
        {
            [JsonConverter(typeof(GuidJsonConverter))]
            public Guid Id { get; private set; } = Guid.NewGuid();
            public vec2 Location => this.Data.Location;
            public float Rotation => this.Data.RotationDeg;
            public EntityTemplate Template { get; private set; }

            public bool Disposed { get; private set; }

            private string Path => System.IO.Path.Combine(
                FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
                ENTITY_DAT_DIRECTORY, $"{this.Id:N}.{ENTITY_DAT_EXTENSION}");

            public T Data { get; private set; }
            IEntityData IWorldEntity.Data => this.Data;
            private readonly World _world;

            private readonly IProfileEntry? _profile;

            public WorldEntity(World world, Guid id, T data)
            {
                this.Id = id;
                this.Data = data;
                this._world = world;
                this.Template = world.WorldTables.GetEntity(data.TemplateId);
                if (this.Template.Persistent)
                {
                    this._profile = world.Files.Load(this.Path);
                    this._profile.BeforeSave += () => this.FlushToProfile(false);
                }
            }
            public WorldEntity(World world, IDType templateId, Guid entityId)
            {
                this.Id = entityId;
                this._world = world;
                var type =
                    this._world.WorldTables.GetEntity(templateId).EntityDataType;
                this._profile = world.Files.Load(this.Path);
                this._profile.BeforeSave += () => this.FlushToProfile(false);
                if (this._profile.TryDeseralize(type, out object? d) && d is T data)
                {
                    this.Data = data;
                    this.Template = world.WorldTables.GetEntity(this.Data.TemplateId);
                }
                else
                {
                    throw new ResourceFaultException($"The data of entity at id {entityId} cannot deserialize to proper {type.Name} instance.");
                }
            }

            public void UIUpdate(IUIUpdateArgs args)
            {
                this.Template.UIUpdate(this, args);
            }

            public void UIPreDraw(IFrameEventArgs args)
            {
                this.Template.UIPreDraw(this, args);
            }

            public void FlushToProfile(bool writeToFile)
            {
                this._profile?.Save(this.Data, writeToFile);
            }

            public void Dispose()
            {
                if (this.Disposed) return;
                this._world.WorldTables.GetEntity(this.Data.TemplateId).Dispose(this);
                this.FlushToProfile(true);
                this._profile?.Dispose();
                this.Disposed = true;
            }

            public void Delete()
            {
                if (this.Disposed) return;
                this._world.WorldTables.GetEntity(this.Data.TemplateId).Delete(this);
                this._profile?.Delete();
                this.Disposed = true;
            } 
        }
    }
}

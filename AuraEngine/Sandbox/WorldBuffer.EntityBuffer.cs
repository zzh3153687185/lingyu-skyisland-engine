
using AuraEngine.Framework;
using AuraEngine.Profile;
using AuraEngine.Sandbox.Entities;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{
    public partial class EntityBuffer
    { 
        private static readonly string MetadataSaveDirectory = "Metadata";
        private static readonly string MetadataSaveExtension = "dat";

        private string Path => System.IO.Path.Combine(
            FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
            MetadataSaveDirectory, $"ebuf.{MetadataSaveExtension}");

        private readonly World _world;

        private readonly Dictionary<Guid, IWorldEntity> _entities = []; 

        private class ProfileData
        {
            public required RandomDevice Rander { get; set; }
            public Dictionary<PlayerIdentityToken, Guid> Players { get; set; } = [];
        }

        ProfileData _data;
        IProfileEntry _profile;

        public EntityBuffer(World world)
        { 
            this._world = world; 

            Directory.CreateDirectory(System.IO.Path.Combine(
                FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
                ENTITY_DAT_DIRECTORY
            ));

            this._profile = world.Files.Load(this.Path);
            if (_profile.LoadSuccessful && _profile.TryDeseralize(out ProfileData? data))
            {
                this._data = data;
            }
            else
            {
                this._data = new ProfileData()
                {
                    Rander = new(world.Settings.Seeds.EntitySeed)
                };
            }
            this._profile.BeforeSave += () =>
            {
                this.FlushToFile(false);
            };
        }

        public void FlushToFile(bool writeFile)
        {
            this._profile.Save(this._data, writeFile);
        }

        public IWorldEntity<TData> Create<TTemplate, TData>(vec2 location = default, float rotation = 0.0f) where TTemplate : EntityTemplate, new() where TData : IEntityData
        {
            object src = new TTemplate().CreateEntityData(this._world);
            if (src is not TData data)
                throw new InvalidOperationException($"The data of template given must is {typeof(TData).Name}");
            data.Location = location;
            data.Rotation = rotation;
            WorldEntity<TData> entity = new(this._world, Guid.NewGuid(), data);
            this._entities.Add(entity.Id, entity);
            return entity;
        }

        public IWorldEntity<TData> Create<TData>(EntityTemplate template, vec2 location = default, float rotation = 0.0f) where TData : IEntityData
        {
            object src = template.CreateEntityData(this._world);
            if (src is not TData data)
                throw new InvalidOperationException($"The data of template given must is {typeof(TData).Name}");
            data.Location = location;
            data.Rotation = rotation;
            WorldEntity<TData> entity = new(this._world, Guid.NewGuid(), data);
            this._entities.Add(entity.Id, entity);
            return entity;
        }

        public IWorldEntity<TData> Create<TData>(IDType templateId, vec2 location = default, float rotation = 0.0f) where TData : IEntityData, new()
        {
            return this.Create<TData>(this._world.WorldTable.GetEntity(templateId), location, rotation);
        }

        public IWorldEntity<TData> Load<TData>(Guid entityId) where TData : IEntityData
        {
            return new WorldEntity<TData>(this._world, entityId);
        }

        public void UIUpdate(IFrameEventArgs args)
        {
            foreach (var entity in this._entities) entity.Value.UIUpdate(args);
        }

        PlayerEntityTemplate _template = new();

        public IWorldEntity<IPlayerEntityData> GetPlayer(PlayerIdentityToken token)
        {
            if (this._data.Players.TryGetValue(token, out var id))
                return Load<IPlayerEntityData>(id);
            else {
                IWorldEntity<IPlayerEntityData> ret = Create<IPlayerEntityData>(
                    _template, 
                    _world.GlobalData.WorldRespawnPoint, 
                    GetRandom(this._data.Rander, 0.0f, 6.28f)
                );
                this._data.Players.Add(token, ret.Id); 
                return ret;
            }
        }
    }
}
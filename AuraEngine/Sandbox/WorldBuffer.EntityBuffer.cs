
using AuraEngine.Framework;
using AuraEngine.Profile;
using AuraEngine.Sandbox.Entities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{
    public partial class EntityBuffer : IEntityBuffer
    {
        private static readonly string MetadataSaveDirectory = "Metadata";
        private static readonly string MetadataSaveExtension = "dat";

        private string Path => System.IO.Path.Combine(
            FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
            MetadataSaveDirectory, $"ebuf.{MetadataSaveExtension}");

        private readonly World _world;

        private readonly Dictionary<Guid, IWorldEntity> _entities = [];

        private Dictionary<PlayerIdentityToken, Guid> _players = [];
        private Dictionary<Guid, IDType> _templateMap = [];

        private class ProfileData
        {
            public required RandomDevice Rander { get; set; }
            public List<KeyValuePair<PlayerIdentityToken, Guid>> Players { get; set; } = [];
            public List<KeyValuePair<Guid, IDType>> TemplateIds { get; set; } = [];
        }
        [JsonSerializable(typeof(ProfileData))]
        private partial class EBufProfileDataJsonContext : JsonSerializerContext
        {
        }

        private ProfileData _data;
        private IProfileEntry _profile;

        public EntityBuffer(World world)
        {
            this._world = world;

            Directory.CreateDirectory(System.IO.Path.Combine(
                FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, 
                this._world.Settings.DirectoryName, ENTITY_DAT_DIRECTORY
            ));

            this._profile = world.Files.Load(this.Path);
            if (this._profile.LoadSuccessful && this._profile.TryDeseralize(
                out ProfileData? data,
                EBufProfileDataJsonContext.Default.Options))
            {
                this._data = data;
                foreach(var (identity, guid) in this._data.Players)
                {
                    this._players.TryAdd(identity, guid);
                }
                foreach(var (guid, templateId) in this._data.TemplateIds)
                {
                    this._templateMap.TryAdd(guid, templateId);
                }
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
            this._data.Players = [.. this._players];
            this._data.TemplateIds = [.. this._templateMap];
            this._profile.Save(this._data, writeFile, EBufProfileDataJsonContext.Default.Options);
        }

        public IWorldEntity<TData> Create<TTemplate, TData>(vec2 location = default, float rotationDeg = 0.0f, vec2? scale = default) where TTemplate : EntityTemplate, new() where TData : IEntityData
        {
            object src = new TTemplate().CreateEntityData(this._world);
            if (src is not TData data)
                throw new InvalidOperationException($"The data of template given must is {typeof(TData).Name}");
            vec2 sc = scale ?? vec2.One;
            data.Scale = sc;
            data.Location = location;
            data.RotationDeg = rotationDeg;
            WorldEntity<TData> entity = new(this._world, Guid.NewGuid(), data);
            this.Add(entity);
            return entity;
        }

        public IWorldEntity<TData> Create<TData>(EntityTemplate template, vec2 location = default, float rotationDeg = 0.0f, vec2? scale = default) where TData : IEntityData
        {
            object src = template.CreateEntityData(this._world);
            if (src is not TData data)
                throw new InvalidOperationException($"The data of template given must is {typeof(TData).Name}");
            vec2 sc = scale ?? vec2.One;
            data.Scale = sc;
            data.Location = location;
            data.RotationDeg = rotationDeg; 
            WorldEntity<TData> entity = new(this._world, Guid.NewGuid(), data);
            this.Add(entity);
            return entity;
        }

        public IWorldEntity<TData> Create<TData>(IDType templateId, vec2 location = default, float rotationDeg = 0.0f, vec2? scale = default) where TData : IEntityData, new()
        {
            return this.Create<TData>(this._world.WorldTables.GetEntity(templateId), location, rotationDeg, scale);
        }

        public IWorldEntity<TData> Load<TData>(Guid entityId) where TData : IEntityData
        {
            var ret = new WorldEntity<TData>(this._world, _templateMap[entityId], entityId);
            this.Add(ret); 
            return ret;
        }

        private void Add(IWorldEntity entity)
        {
            this._entities.Add(entity.Id, entity);
            if (this._world.WorldTables.GetEntity(entity.Data.TemplateId).Persistent)
                this._templateMap.TryAdd(entity.Id, entity.Data.TemplateId);
        }

        List<IWorldEntity> _toUpdate = [];
        List<Guid> _toEvict = [];

        public void UIUpdate(IUIUpdateArgs args)
        {
            _toUpdate.Clear();
            _toEvict.Clear(); 

            foreach (var entity in this._entities) 
                _toUpdate.Add(entity.Value);

            foreach (var entity in this._toUpdate)
            {
                entity.UIUpdate(args);
                if (entity.Disposed)
                    _toEvict.Add(entity.Id);
            }
            foreach(var entity in this._toEvict)
            {
                this._entities.Remove(entity);
            }
        }

        public void UIPreDraw(IFrameEventArgs args)
        {
            foreach (var entity in this._entities) entity.Value.UIPreDraw(args);
        }

        private PlayerEntityTemplate _template = new();

        public IWorldEntity<IPlayerEntityData> GetPlayer(PlayerIdentityToken token)
        {
            if (this._players.TryGetValue(token, out var id))
                return this._entities.TryGetValue(id, out IWorldEntity? existing)
                    ? (IWorldEntity<IPlayerEntityData>)existing : this.Load<IPlayerEntityData>(id);
            else
            {
                IWorldEntity<IPlayerEntityData> ret = this.Create<IPlayerEntityData>(
                    this._template,
                    this._world.GlobalData.WorldRespawnPoint,
                    GetRandom(this._data.Rander, 0.0f, 6.28f)
                );
                this._players.Add(token, ret.Id);
                return ret;
            }
        }
        private IWorldEntity[] _searchedEntities = new IWorldEntity[4];

        public ReadOnlySpan<IWorldEntity> GetIn(recti groupWorldArea)
        {
            // TO DO: implement 2d block data structure to avoid O(N) searches
            int count = 0;
            foreach (var v in this._entities.Values)
            {
                if (groupWorldArea.Contains(vec2.Floor(v.Data.Location)))
                {
                    if(count >= _searchedEntities.Length)
                    {
                        var longerArray = new IWorldEntity[count * 2];
                        Array.Copy(_searchedEntities, longerArray, count);
                        _searchedEntities = longerArray;
                    }
                    _searchedEntities[count] = v;
                    count++;
                }
            }
            return _searchedEntities.AsSpan(0, count);
        }

    }
}

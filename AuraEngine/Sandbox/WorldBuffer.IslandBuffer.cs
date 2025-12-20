using AuraEngine.Framework;
using AuraEngine.Profile;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{
    public class IslandBuffer
    {
        private readonly World _world;

        public sealed class PolarGridNNf
        {
            private readonly float _alpha;
            private readonly int _sectors;
            private readonly float _r0;

            private readonly Dictionary<(int k, int s), List<vec2>> _buckets = [];

            public PolarGridNNf(float alpha = 1.6f, int sectors = 32, float r0 = 1e-2f)
            {
                if (alpha <= 1f) throw new ArgumentOutOfRangeException(nameof(alpha), "alpha must be > 1.");
                if (sectors < 4) throw new ArgumentOutOfRangeException(nameof(sectors), "sectors must be >= 4.");
                if (r0 <= 0f) throw new ArgumentOutOfRangeException(nameof(r0), "r0 must be > 0.");

                this._alpha = alpha;
                this._sectors = sectors;
                this._r0 = r0;
            }

            public void Insert(vec2 p)
            {
                var (k, s) = this.CellIndex(p);
                if (!this._buckets.TryGetValue((k, s), out var list))
                    this._buckets[(k, s)] = list = new(4);
                list.Add(p);
            }
            public bool Remove(vec2 p)
            {
                var (k, s) = this.CellIndex(p);
                if (!this._buckets.TryGetValue((k, s), out var list))
                    return false;
                return list.Remove(p);
            }

            public (vec2 point, float dist) Nearest(vec2 q)
            {
                var rq = Hypot(q.X, q.Y);
                var (kq, sq) = this.CellIndex(q);

                vec2 bestPt = default;
                float best = float.PositiveInfinity;

                for (int ring = 0; ; ring++)
                {
                    foreach (var (k, s) in CellsOnRing(kq, sq, ring))
                    {
                        if (!this._buckets.TryGetValue((k, this.ModS(s)), out var list)) continue;
                        foreach (var p in list)
                        {
                            var d = Hypot(q.X - p.X, q.Y - p.Y);
                            if (d < best) { best = d; bestPt = p; }
                        }
                    }

                    var nextOutK = kq + (ring + 1);
                    var nextInK = kq - (ring + 1);
                    var lbOuter = MathF.Max(0f, this.RIn(nextOutK) - rq);
                    var lbInner = MathF.Max(0f, rq - this.ROut(nextInK));
                    var radialLB = MathF.Min(lbOuter, lbInner);

                    if (radialLB >= best) break;
                }
                return (bestPt, best);
            }

            /*
            public List<(vec2 point, float dist)> NearestK(vec2 q, int k, int extraRings = 1)
            {
                var rq = Hypot(q.X, q.Y);
                var (kq, sq) = this.CellIndex(q);

                var cand = new List<(vec2 p, float d)>();
                float best = float.PositiveInfinity;
                int stopRing = 0;

                for (int ring = 0; ; ring++)
                {
                    foreach (var (kk, ss) in this.CellsOnRing(kq, sq, ring))
                    {
                        if (!this.buckets.TryGetValue((kk, this.ModS(ss)), out var list)) continue;
                        foreach (var p in list)
                        {
                            var d = Hypot(q.X - p.X, q.Y - p.Y);
                            cand.Add((p, d));
                            if (d < best) best = d;
                        }
                    }

                    var nextOutK = kq + (ring + 1);
                    var nextInK = kq - (ring + 1);
                    var lbOuter = MathF.Max(0f, this.RIn(nextOutK) - rq);
                    var lbInner = MathF.Max(0f, rq - this.ROut(nextInK));
                    var radialLB = MathF.Min(lbOuter, lbInner);

                    if (radialLB >= best) { stopRing = ring; break; }
                }

                for (int ring = stopRing + 1; ring <= stopRing + Math.Max(0, extraRings); ring++)
                {
                    foreach (var (kk, ss) in this.CellsOnRing(kq, sq, ring))
                    {
                        if (!this.buckets.TryGetValue((kk, this.ModS(ss)), out var list)) continue;
                        foreach (var p in list)
                            cand.Add((p, Hypot(q.X - p.X, q.Y - p.Y)));
                    }
                }

                cand.Sort((a, b) => a.d.CompareTo(b.d));
                int take = Math.Min(k, cand.Count);
                var ans = new List<(vec2, float)>(take);
                for (int i = 0; i < take; i++) ans.Add((cand[i].p, cand[i].d));
                return ans;
            }
*/

            private (int k, int s) CellIndex(vec2 p)
            {
                var r = Hypot(p.X, p.Y);
                var theta = MathF.Atan2(p.Y, p.X);
                var k = (int)MathF.Floor(MathF.Log(MathF.Max(r, 1e-30f) / this._r0, this._alpha));
                var s = (int)MathF.Floor((theta + MathF.PI) / (2 * MathF.PI) * this._sectors);
                return (k, this.ModS(s));
            }

            private float RIn(int k) => this._r0 * MathF.Pow(this._alpha, k);
            private float ROut(int k) => this._r0 * MathF.Pow(this._alpha, k + 1);

            private int ModS(int s)
                => s switch
                {
                    >= 0 when s < this._sectors => s,
                    _ => (s % this._sectors + this._sectors) % this._sectors
                };

            private static float Hypot(float x, float y)
            {
                x = MathF.Abs(x); y = MathF.Abs(y);
                if (x < y) (x, y) = (y, x);
                if (x == 0f) return 0f;
                var t = y / x;
                return x * MathF.Sqrt(1f + t * t);
            }

            private static IEnumerable<(int k, int s)> CellsOnRing(int k0, int s0, int ring)
            {
                if (ring == 0) { yield return (k0, s0); yield break; }

                var kMin = k0 - ring; var kMax = k0 + ring;
                var sMin = s0 - ring; var sMax = s0 + ring;

                for (int s = sMin; s <= sMax; s++) { yield return (kMin, s); yield return (kMax, s); }
                for (int k = kMin + 1; k <= kMax - 1; k++) { yield return (k, sMin); yield return (k, sMax); }
            }
        }

        private readonly PolarGridNNf _grid = new();

        private readonly Dictionary<vec2i, IslandInstance> _islands = [];

        private int ChunkLevel(int s, int t)
        {
            // level 0: spawn island
            if (s == 0 && t == 0) return 0;
            // since the island levels is not designed, we temporarily return 1.
            return 1;
        }

        private void InsertNew(IslandInstance island)
        {
            int s = island.IslandChunkCoord.X, t = island.IslandChunkCoord.Y;
            this._islands[new vec2i(s, t)] = island;
            this.SavedData.IslandIds.Add(new vec2i(s, t), island.Template.GetId(this._world.WorldTable));
            this._grid.Insert(new vec2(s, t));
        }
        private void Evict(IslandInstance island)
        {
            island.Unload();
            int s = island.IslandChunkCoord.X, t = island.IslandChunkCoord.Y;
            this._islands.Remove(new vec2i(s, t));
            this._grid.Remove(new vec2(s, t));
        }

        private static readonly string SaveDirectory = "Metadata";
        private static readonly string SaveExtension = "dat";

        private string Path => System.IO.Path.Combine(
            FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
            SaveDirectory, $"ibuf.{SaveExtension}");

        private readonly IProfileEntry _profile;
        private class TerrainSavedData
        {
            [JsonConverter(typeof(DictionaryVec2iConverter<IDType>))]
            public Dictionary<vec2i, IDType> IslandIds { get; set; } = [];

            public int PlacedLevel { get; set; } = -1;
        }
        private TerrainSavedData SavedData { get; set; }

        private void Save()
        {
            this._profile.Save(this.SavedData, true);
        }

        public IslandBuffer(World world)
        {
            this._world = world;
            TerrainSavedData? savedData = null;
            this._profile = world.Files.LoadOrCreate(this.Path, () => { return savedData = new(); });
            if (savedData == null && !this._profile.TryDeseralize(out savedData))
                throw new ResourceFaultException("Terrain Buffer Profile is broken.");
            this.SavedData = savedData;
            this._profile.BeforeSave += this.Save;
            this.BuildDS();
        }

        private void BuildDS()
        {
            this.SavedData.IslandIds.Foreach(s => this._grid.Insert(s.Key.ToVector2()));
        }

        private IslandTemplate SelectTemplateFor(vec2i loc, SeedType rng)
        {
            IslandTemplate template;
            if (this.SavedData.IslandIds.TryGetValue(loc, out IDType templateId))
                template = this._world.WorldTable.GetIsland(templateId);
            else
                unchecked
                {
                    template = IslandTemplate.RandomInLevel(0, rng ^ ((ulong)loc.X * 1331UL) ^ ((ulong)loc.Y * 10000000007UL));
                }
            return template;
        }
        private void EnsureIslandExists(World world, int s, int t, SeedType rng)
        {
            int level = this.ChunkLevel(s, t);

            if (this.SavedData.IslandIds.ContainsKey(new vec2i(s, t))) return;

            if (this.SavedData.PlacedLevel == -1 && level > this.SavedData.PlacedLevel)
            {
                IslandTemplate template = this.SelectTemplateFor(vec2i.Zero, rng);
                // spawn island. 

                var island = new IslandInstance(world, template, vec2i.Zero);
                this.InsertNew(island);
                this.SavedData.PlacedLevel = 0;
            }
        }

        public IslandInstance GetIsland(World world, vec2i loc)
        {
            if (this._islands.TryGetValue(loc, out var ret)) return ret;
            if (this.SavedData.IslandIds.TryGetValue(loc, out var id))
            {
                var template = this._world.WorldTable.GetIsland(id);
                ret = new IslandInstance(this._world, template, loc);
                this._islands[loc] = ret;
                return ret;
            }
            throw new InvalidOperationException($"Island at loc {loc} does not exists.");
        }

        public CellData[] Generate(World world, int s, int t)
        {
            SeedType seed = world.Settings.Seeds.ChunkSeed;
            SeedType rng;
            unchecked
            {
                rng = (seed ^ (SeedType)s * 73856093UL ^ (SeedType)t * 19349663UL);
            }
            this.EnsureIslandExists(world, s, t, rng);

            vec2i loc = this._grid.Nearest(new vec2(s, t)).point.ToPoint();
            var island = this.GetIsland(world, loc);

            return island.Generate(s, t);
        }
    }
}
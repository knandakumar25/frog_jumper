#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Owns live encounter hostiles under <see cref="WorldPerformanceBudget"/>, player melee hits,
    /// wave clearing, and local alert states.
    /// </summary>
    public sealed class WorldEncounterController : MonoBehaviour
    {
        public const double LeashMetres = 70.0;
        private const double AttackReachMetres = 3.4, AttackHalfArcRadians = Math.PI / 4.0;

        private readonly List<WorldHostile> _live = new();
        private WorldPoint _center;
        private int _required, _kills;

        public event Action<string>? WaveCleared;

        public string? WaveKey { get; private set; }
        public int LiveCount => _live.Count;
        public int Kills => _kills;

        public NeoKyotoWorld.AlertState Alert =>
            _live.Count == 0 ? NeoKyotoWorld.AlertState.None
            : _live.Any(h => h.State == WorldHostile.Awareness.Engaged) ? NeoKyotoWorld.AlertState.Pursuit
            : _live.Any(h => h.State == WorldHostile.Awareness.Investigating) ? NeoKyotoWorld.AlertState.Search
            : NeoKyotoWorld.AlertState.Suspicion;

        public void StartWave(string key, WorldPoint center, int required)
        {
            if (WaveKey == key) return;
            Clear();
            WaveKey = key;
            _center = center;
            _required = required;
            _kills = 0;
            for (int i = 0; i < required; i++)
            {
                double angle = Math.PI * 2.0 * i / required;
                TrySpawn(center.X + Math.Cos(angle) * 8.0, center.Y + Math.Sin(angle) * 8.0);
            }
        }

        public bool TrySpawn(double x, double y)
        {
            if (!WorldPerformanceBudget.IsWithinBudget(0, _live.Count + 1, 0)) return false;
            var go = new GameObject($"WorldHostile_{_live.Count}");
            go.transform.SetParent(transform, false);
            var hostile = go.AddComponent<WorldHostile>();
            hostile.Spawn(x, y);
            _live.Add(hostile);
            return true;
        }

        public void Tick(double delta, WorldPoint player, ChunkAddress origin, Action<float> strike)
        {
            if (WaveKey != null && _center.Distance(player) > LeashMetres) { Clear(); return; }
            foreach (var hostile in _live.ToArray())
            {
                if (!_live.Contains(hostile)) break;
                hostile.Tick(delta, player, origin, strike);
            }
        }

        public int StrikeFromPlayer(WorldPoint player, int facing, float damage = 30f)
        {
            int hits = 0;
            double facingAngle = facing * (Math.PI / 4.0);
            double fx = -Math.Sin(facingAngle);
            double fy = Math.Cos(facingAngle);

            foreach (var hostile in _live.ToArray())
            {
                double dx = hostile.XMetres - player.X;
                double dy = hostile.YMetres - player.Y;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                if (dist > AttackReachMetres) continue;
                if (dist > 0.01)
                {
                    double dot = (dx * fx + dy * fy) / dist;
                    if (dot < Math.Cos(AttackHalfArcRadians)) continue;
                }
                hits++;
                if (hostile.TakeHit(damage))
                {
                    _live.Remove(hostile);
                    Destroy(hostile.gameObject);
                    _kills++;
                }
            }

            if (WaveKey != null && _required > 0 && _kills >= _required)
            {
                string cleared = WaveKey;
                Clear();
                WaveCleared?.Invoke(cleared);
            }
            return hits;
        }

        public void Clear()
        {
            foreach (var h in _live)
                if (h != null) Destroy(h.gameObject);
            _live.Clear();
            WaveKey = null;
            _required = 0;
            _kills = 0;
        }
    }
}

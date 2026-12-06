#nullable enable
using System;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Open-world SpriteCook vanguard hostile operating in logical world metres.
    /// </summary>
    public sealed class WorldHostile : MonoBehaviour
    {
        public enum Awareness { Unaware, Investigating, Engaged }

        public const float MaxHealth = 60f, MoveSpeed = 5f, AttackRange = 3.2f, AttackDamage = 12f;
        public const double WindupSeconds = 0.7, RecoverySeconds = 1.6;
        private const double EngageRange = 12.0, InvestigateRange = 25.0;

        public double XMetres { get; private set; }
        public double YMetres { get; private set; }
        public float Health { get; private set; } = MaxHealth;
        public Awareness State { get; private set; } = Awareness.Unaware;

        private double _windup, _recovery;
        private GodotAnimatedSprite2D? _body;

        private void Awake()
        {
            var bodyGo = new GameObject("SpriteCookBody");
            bodyGo.transform.SetParent(transform, false);
            _body = bodyGo.AddComponent<GodotAnimatedSprite2D>();
            _body.SpriteFrames = OperativeVisuals.LoadFrames("vanguard");
            _body.Animation = "idle";
            bodyGo.transform.localScale = Vector3.one * 0.28f;
        }

        public int RobotDirection(double dx, double dy)
        {
            int facing = ((int)Math.Round(Math.Atan2(-dx, dy) / (Math.PI / 4.0)) + 8) % 8;
            return facing == 0 ? 8 : facing;
        }

        public void Spawn(double x, double y)
        {
            XMetres = x;
            YMetres = y;
        }

        public bool TakeHit(float damage)
        {
            Health = Math.Max(0f, Health - damage);
            State = Awareness.Engaged;
            return Health <= 0f;
        }

        public void Tick(double delta, WorldPoint player, ChunkAddress origin, Action<float> strike)
        {
            double dx = player.X - XMetres;
            double dy = player.Y - YMetres;
            double dist = Math.Sqrt(dx * dx + dy * dy);

            if (State != Awareness.Engaged)
                State = dist <= EngageRange ? Awareness.Engaged : dist <= InvestigateRange ? Awareness.Investigating : Awareness.Unaware;

            _recovery = Math.Max(0.0, _recovery - delta);
            if (_windup > 0.0)
            {
                _windup -= delta;
                if (_windup <= 0.0)
                {
                    _recovery = RecoverySeconds;
                    if (dist <= AttackRange + 0.5) strike(AttackDamage);
                }
            }
            else if (State == Awareness.Engaged)
            {
                if (dist > AttackRange - 0.4 && dist > 0.01)
                {
                    double step = Math.Min(MoveSpeed * delta, dist - (AttackRange - 0.4));
                    XMetres += dx / dist * step;
                    YMetres += dy / dist * step;
                }
                else if (_recovery <= 0.0)
                {
                    _windup = WindupSeconds;
                }
            }

            Vector2 localPx = ExplorationPlayer.Project(XMetres - origin.X * 128, YMetres - origin.Y * 128);
            transform.localPosition = AxiomForce.Parity.GodotSpace.ToUnity(localPx);
            if (_body != null) _body.FlipH = dx < 0;
        }
    }
}

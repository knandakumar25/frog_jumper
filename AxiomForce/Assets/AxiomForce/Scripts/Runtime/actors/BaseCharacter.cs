using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Foundational playable character controller backed by <see cref="GodotCharacterBody2D"/> and
    /// <see cref="GodotAnimatedSprite2D"/> so movement, gravity, and animation state match Godot tick-for-tick.
    /// </summary>
    public class BaseCharacter : MonoBehaviour
    {
        /// <summary>Godot <c>project.godot</c> <c>physics/2d/default_gravity</c> (2500 px/s^2, Y down).</summary>
        public const float DefaultGravity = 2500.0f;

        /// <summary>Horizontal movement speed in Godot pixels per second.</summary>
        protected float Speed = 400.0f;

        /// <summary>Initial upward jump velocity in Godot pixels per second (negative = up).</summary>
        protected float JumpVelocity = -1000.0f;

        /// <summary>False when the character reaches the finish line or is defeated.</summary>
        protected bool IsMoving = true;

        /// <summary>Physics body driving Godot-exact <c>MoveAndSlide</c>.</summary>
        protected GodotCharacterBody2D? Body;

        /// <summary>Current body position in Godot pixels.</summary>
        public Vector2 GlobalPosition => Body != null ? Body.Position : Vector2.zero;

        /// <summary>Animated sprite node for locomotion and combat states.</summary>
        protected GodotAnimatedSprite2D? Sprite2d;

        /// <summary>Audio player for the jump sound effect.</summary>
        protected GodotAudioStreamPlayer? JumpSound;

        /// <summary>Serialized body collision size (Godot pixels) applied when <see cref="GodotCharacterBody2D"/> is attached.</summary>
        public Vector2 BodySize = new(54f, 67f);
        /// <summary>Serialized body collision offset (Godot pixels).</summary>
        public Vector2 BodyOffset = new(-2f, 0.5f);
        /// <summary>Serialized body scale (Godot <c>scale</c>).</summary>
        public Vector2 BodyScale = new(2f, 2f);
        /// <summary>Serialized attack area size (Godot pixels).</summary>
        public Vector2 AttackSize = new(44f, 56f);
        /// <summary>Serialized attack area offset (Godot pixels).</summary>
        public Vector2 AttackOffset = new(26f, 0f);

        /// <summary>Resolves child nodes and starts the idle animation.</summary>
        protected virtual void Awake()
        {
            Body = GetComponent<GodotCharacterBody2D>() ?? gameObject.AddComponent<GodotCharacterBody2D>();
            Body.Scale = BodyScale;

            var colTransform = transform.Find("CollisionShape2D");
            if (colTransform != null)
            {
                var col = colTransform.GetComponent<GodotCollisionShape2D>()
                    ?? colTransform.gameObject.AddComponent<GodotCollisionShape2D>();
                col.Kind = GodotShapeKind.Rectangle;
                col.Size = BodySize;
                col.Position = BodyOffset;
            }
            Body.RebuildShapes();

            var attackTransform = transform.Find("AttackArea");
            if (attackTransform != null)
            {
                var area = attackTransform.GetComponent<GodotArea2D>()
                    ?? attackTransform.gameObject.AddComponent<GodotArea2D>();
                area.Position = AttackOffset;
                var attackColTransform = attackTransform.Find("CollisionShape2D");
                if (attackColTransform != null)
                {
                    var attackCol = attackColTransform.GetComponent<GodotCollisionShape2D>()
                        ?? attackColTransform.gameObject.AddComponent<GodotCollisionShape2D>();
                    attackCol.Kind = GodotShapeKind.Rectangle;
                    attackCol.Size = AttackSize;
                }
                area.RebuildShapes();
            }

            Sprite2d = transform.Find("Sprite2D")?.GetComponent<GodotAnimatedSprite2D>();
            JumpSound = transform.Find("JumpSound")?.GetComponent<GodotAudioStreamPlayer>();
            if (Sprite2d != null)
            {
                Sprite2d.gameObject.SetActive(true);
                Sprite2d.Item.Modulate = Color.white;
                if (Sprite2d.SpriteFrames != null) Sprite2d.Play("idle");
            }
        }

        private bool _jumpBuffered;

        /// <summary>Drives the character in play at Godot's 60 Hz rate. Nothing else calls <c>StepPhysics</c> outside tests.</summary>
        private void FixedUpdate()
        {
            StepPhysics(GodotPhysicsWorld.StepSeconds);
            _jumpBuffered = false;
        }

        /// <summary>
        /// Remembers a jump press from the frame update. Unity runs physics before it reads the next input, so a press read
        /// only inside the physics step would be lost.
        /// </summary>
        protected virtual void Update()
        {
            if (InputPromptService.Instance?.Actions.WasPressed("jump") == true) _jumpBuffered = true;
        }

        /// <summary>True when jump was pressed this frame or since the last physics step.</summary>
        protected bool JumpPressed(GameActions? actions) => _jumpBuffered || actions?.WasPressed("jump") == true;

        /// <summary>Steps movement at Godot's fixed 60 Hz physics rate.</summary>
        public virtual void StepPhysics(float dt)
        {
            if (Body == null) return;

            if (Global.Instance?.ReachedFinish == true && Sprite2d != null)
                Sprite2d.Animation = "idle";

            if (!IsMoving)
            {
                if (Sprite2d != null) Sprite2d.Animation = "finished";
                return;
            }

            if (HandleSpecialActions())
            {
                if (!Body.IsOnFloor())
                    Body.Velocity += new Vector2(0f, DefaultGravity * dt);
                Body.MoveAndSlide();
                return;
            }

            if (Sprite2d != null)
                Sprite2d.Animation = (Body.Velocity.x > 1f || Body.Velocity.x < -1f) ? "running" : "default";

            if (!Body.IsOnFloor())
            {
                Body.Velocity += new Vector2(0f, DefaultGravity * dt);
                if (Sprite2d != null) Sprite2d.Animation = "jumping";
            }

            if (Sprite2d != null && !Sprite2d.IsPlaying && gameObject.activeInHierarchy)
                Sprite2d.Play();

            var actions = InputPromptService.Instance?.Actions;
            if (JumpPressed(actions) && Body.IsOnFloor())
            {
                Body.Velocity = new Vector2(Body.Velocity.x, JumpVelocity);
                JumpSound?.Play();
            }

            float direction = SampleHorizontalAxis(actions);
            if (!Mathf.Approximately(direction, 0f))
            {
                Body.Velocity = new Vector2(direction * Speed, Body.Velocity.y);
            }
            else
            {
                float vx = Mathf.MoveTowards(Body.Velocity.x, 0f, Speed * 8f * dt);
                Body.Velocity = new Vector2(vx, Body.Velocity.y);
            }

            Body.MoveAndSlide();

            if (Sprite2d != null && Mathf.Abs(Body.Velocity.x) > 1f)
                Sprite2d.FlipH = Body.Velocity.x < 0f;
        }

        /// <summary>Samples Godot's <c>Input.GetAxis("left", "right")</c> equivalent from <see cref="GameActions"/>.</summary>
        protected static float SampleHorizontalAxis(GameActions? actions)
        {
            if (actions == null) return 0f;
            return Mathf.Clamp(actions.Strength("right") - actions.Strength("left"), -1f, 1f);
        }

        /// <summary>Override point for subclass combat or dash actions that override normal locomotion.</summary>
        protected virtual bool HandleSpecialActions() => false;

        /// <summary>Freezes character movement on level completion or defeat.</summary>
        public virtual void StopMovement() => IsMoving = false;
    }
}

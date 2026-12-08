using System.Collections;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Non-synergy playable character matching the original's <c>MainCharacter.cs</c> (0.16 sprite scale,
    /// unshaded material, sword/karate attacks locking movement until animation completion).
    /// </summary>
    public sealed class MainCharacter : BaseCharacter
    {
        private bool _isAttacking;
        private bool _attackPressed;
        private bool _qPressed;

        /// <summary>Loads the selected operative's sprite frames at 0.16 scale.</summary>
        protected override void Awake()
        {
            base.Awake();
            string character = Global.Instance?.SelectedCharacter ?? OperativeRoster.Starter;
            if (Sprite2d != null)
            {
                Sprite2d.SpriteFrames = OperativeVisuals.LoadFrames(character);
                Sprite2d.transform.localScale = new Vector3(0.16f, 0.16f, 1f);
                Sprite2d.Item.TextureFilter = AxTextureFilter.Linear;
                if (gameObject.activeInHierarchy) Sprite2d.Play("idle");
            }
        }

        /// <summary>Queues attack inputs from <see cref="GameActions"/> before physics runs.</summary>
        protected override void Update()
        {
            base.Update();
            var actions = InputPromptService.Instance?.Actions;
            if (actions == null) return;
            if (actions.WasPressed("attack")) _attackPressed = true;
            else if (actions.WasPressed("karate")) _qPressed = true;
        }

        /// <inheritdoc />
        public override void StepPhysics(float dt)
        {
            if (Body == null || Sprite2d == null) return;

            if (Global.Instance?.ReachedFinish == true)
                Sprite2d.Animation = "idle";

            if (!IsMoving)
            {
                Sprite2d.Animation = "finished";
                return;
            }

            if (!_isAttacking)
            {
                if (_attackPressed && Sprite2d.SpriteFrames?.Find("sword_attack") != null)
                {
                    _attackPressed = false;
                    if (Body.IsOnFloor()) Body.Velocity = new Vector2(0f, Body.Velocity.y);
                    Sprite2d.Play("sword_attack");
                    StartCoroutine(WaitAttackCoroutine());
                    return;
                }
                if (_qPressed && Sprite2d.SpriteFrames?.Find("karate_attack") != null)
                {
                    _qPressed = false;
                    if (Body.IsOnFloor()) Body.Velocity = new Vector2(0f, Body.Velocity.y);
                    Sprite2d.Play("karate_attack");
                    StartCoroutine(WaitAttackCoroutine());
                    return;
                }
            }

            _attackPressed = false;
            _qPressed = false;
            if (_isAttacking) return;

            Sprite2d.Animation = (Body.Velocity.x > 1f || Body.Velocity.x < -1f) ? "running" : "default";
            if (!Body.IsOnFloor())
            {
                Body.Velocity += new Vector2(0f, DefaultGravity * dt);
                Sprite2d.Animation = "jumping";
            }

            var actions = InputPromptService.Instance?.Actions;
            if (actions != null && actions.WasPressed("jump") && Body.IsOnFloor())
            {
                Body.Velocity = new Vector2(Body.Velocity.x, JumpVelocity);
                JumpSound?.Play();
            }

            float direction = SampleHorizontalAxis(actions);
            Body.Velocity = !Mathf.Approximately(direction, 0f)
                ? new Vector2(direction * Speed, Body.Velocity.y)
                : new Vector2(Mathf.MoveTowards(Body.Velocity.x, 0f, 12f), Body.Velocity.y);

            Body.MoveAndSlide();
            Sprite2d.FlipH = Body.Velocity.x < 0f;
        }

        private IEnumerator WaitAttackCoroutine()
        {
            _isAttacking = true;
            while (Sprite2d != null && Sprite2d.IsPlaying) yield return null;
            _isAttacking = false;
        }
    }
}

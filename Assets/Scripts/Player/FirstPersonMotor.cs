using System.Collections.Generic;
using Ashenfall.Combat;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Player
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonMotor : MonoBehaviour
    {
        public CharacterController Body { get; private set; }
        public bool Grounded => Body && Body.isGrounded;
        public bool Sprinting { get; private set; }
        public float Speed => horizontal.magnitude;
        public bool Dashing => combat.Dashing;
        public float DashCooldown => combat.DashCooldown;
        public float StepOffset { get; private set; }
        public float Stride { get; private set; }
        CombatEngine combat;
        Vector3 horizontal;
        float vertical, coyote, buffered;
        readonly HashSet<Collider> ignored = new();
        readonly Collider[] nearby = new Collider[48];

        public void Initialize(CombatEngine engine)
        {
            combat = engine;
            Body = GetComponent<CharacterController>();
            Body.height = 1.8f;
            Body.center = Vector3.up * .9f;
            Body.radius = .34f;
            Body.slopeLimit = 54;
            Body.skinWidth = .035f;
            Body.stepOffset = .42f;
            Body.minMoveDistance = 0;
            combat.MoveBy = Move;
        }

        void Move(Vector3 delta)
        {
            if (!Body.enabled) return;
            CheckPhase();
            float before = transform.position.y;
            var collision = Body.Move(delta);
            if ((collision & CollisionFlags.Above) != 0) vertical = Mathf.Min(vertical, 0);
            if (Body.isGrounded && vertical <= 0 && !combat.Traveling)
                StepOffset = Mathf.Clamp(StepOffset + before - transform.position.y, -.38f,.38f);
        }

        void CheckPhase()
        {
            if (!combat.Phasing)
            {
                RestoreCollisions();
                return;
            }
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, 9, nearby, -1, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var c = nearby[i];
                if (c.GetComponentInParent<IDamageable>()?.Faction == Faction.Enemy && ignored.Add(c))
                    Physics.IgnoreCollision(Body, c, true);
            }
        }

        void OnDisable() => RestoreCollisions();

        void RestoreCollisions()
        {
            if (ignored.Count == 0) return;
            foreach (var c in ignored)
                if (Body && c) Physics.IgnoreCollision(Body, c, false);
            ignored.Clear();
        }

        public void Teleport(Vector3 feet)
        {
            Body.enabled = false;
            transform.position = feet;
            Body.enabled = true;
            horizontal = Vector3.zero;
            coyote = buffered = vertical = StepOffset = 0;
        }

        public bool TryDash(Vector3 worldDirection) => combat.TryDash(worldDirection);

        public void Step(Vector2 input, bool sprint, bool jump, bool dash, float dt)
        {
            if (dt <= 0 || combat.Paused || !combat.IsAlive || !Body.enabled) return;
            StepOffset = Mathf.Lerp(StepOffset, 0, dt * 13);
            Vector3 wish = transform.TransformDirection(Vector3.ClampMagnitude(new Vector3(input.x, 0, input.y), 1));
            if (dash) TryDash(wish);
            if (combat.Traveling)
            {
                combat.Moving = true;
                vertical = 0;
                return;
            }
            coyote = Grounded ? .115f : coyote - dt;
            buffered = jump ? .12f : buffered - dt;
            Sprinting = sprint && wish.sqrMagnitude > .01f && !combat.Blocking && !combat.Frozen;
            float speed = (Sprinting ? 8.4f : 5.5f) * combat.MovementMultiplier;
            horizontal = Vector3.MoveTowards(horizontal, wish * speed, dt * (Grounded ? 58 : 24));
            if (combat.Frozen) horizontal = Vector3.zero;
            if (Grounded && vertical <= 0) vertical = -4;
            if (coyote > 0 && buffered > 0 && !combat.Frozen)
            {
                vertical = 7.8f;
                buffered = coyote = 0;
            }
            vertical = Mathf.Max(-38, vertical - 24 * dt);
            var start = transform.position;
            Move((horizontal + Vector3.up * vertical) * dt);
            Vector3 actual = transform.position - start;
            actual.y = 0;
            combat.Moving = actual.sqrMagnitude > .000001f;
            if (Grounded) Stride += actual.magnitude * 1.9f;
        }
    }
}

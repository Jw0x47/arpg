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
        public int AirJumpsRemaining => Mathf.Max(0, (combat.Hero.Keystones.Contains(KeystoneId.TempestStep) ? 2 : 1) - airJumps);
        public bool Mantling => mantleTime > 0;
        const float Gravity = 24, MantleDuration = .32f;
        int airJumps;
        float mantleTime;
        bool impulseDuringTravel;
        Vector3 mantleFrom, mantleTo;
        Transform eyes;
        CombatEngine combat;
        Vector3 horizontal;
        float vertical, coyote, buffered;
        readonly HashSet<Collider> ignored = new();
        readonly Collider[] nearby = new Collider[48];

        public void Initialize(CombatEngine engine, Transform aim = null)
        {
            combat = engine;
            eyes = aim ? aim : transform;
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

        void Move(Vector3 delta) => MoveBody(delta);

        CollisionFlags MoveBody(Vector3 delta)
        {
            if (!Body.enabled) return CollisionFlags.None;
            CheckPhase();
            float before = transform.position.y;
            var collision = Body.Move(delta);
            if ((collision & CollisionFlags.Above) != 0) vertical = Mathf.Min(vertical, 0);
            if (Body.isGrounded && vertical <= 0 && !combat.Traveling && !Mantling)
                StepOffset = Mathf.Clamp(StepOffset + before - transform.position.y, -.38f,.38f);
            return collision;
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
            coyote = buffered = vertical = StepOffset = mantleTime = 0;
            airJumps = 0;
        }

        public bool TryDash(Vector3 worldDirection)
        {
            if (!combat.TryDash(worldDirection)) return false;
            coyote = buffered = mantleTime = vertical = 0;
            return true;
        }

        public void ApplyImpulse(Vector3 velocity)
        {
            mantleTime = coyote = buffered = 0;
            // A pad touched during a travel skill launches as soon as the skill ends.
            impulseDuringTravel = combat.Traveling;
            horizontal += Vector3.ProjectOnPlane(velocity, Vector3.up);
            vertical = Mathf.Max(0, vertical) + velocity.y;
        }

        public void LaunchUpdraft(float height = 13f)
        {
            if (height <= 0) return;
            vertical = 0;
            ApplyImpulse(Vector3.up * Mathf.Sqrt(2 * Gravity * height));
        }

        void TryMantle(Vector3 wish)
        {
            // Only attempt a climb against a solid side while pushing toward a ledge.
            Vector3 probe = transform.position + wish.normalized * (2 * Body.radius + .12f);
            if (!Physics.Raycast(probe + Vector3.up * 1.65f, Vector3.down, out var top, 1.6f,
                -1, QueryTriggerInteraction.Ignore) || top.normal.y < .8f ||
                top.collider.GetComponentInParent<IDamageable>() != null) return;
            float rise = top.point.y - transform.position.y;
            if (rise <= Body.stepOffset && Grounded) return;
            Vector3 feet = top.point + Vector3.up * .05f;
            if (Physics.CheckCapsule(feet + Vector3.up * Body.radius,
                feet + Vector3.up * (Body.height - Body.radius), Body.radius, -1, QueryTriggerInteraction.Ignore)) return;
            mantleFrom = transform.position;
            mantleTo = feet;
            mantleTime = MantleDuration;
            horizontal = Vector3.zero;
            vertical = buffered = coyote = 0;
        }

        void Climb(float dt)
        {
            float t = 1 - Mathf.Max(0, mantleTime - dt) / MantleDuration;
            // Clear the lip before pulling forward. Controller sweeps still stop at ceilings.
            Vector3 target = Vector3.Lerp(mantleFrom, mantleTo, Mathf.SmoothStep(0, 1, (t - .5f) * 2));
            target.y = Mathf.SmoothStep(mantleFrom.y, mantleTo.y, t * 2);
            var flags = MoveBody(target - transform.position);
            mantleTime = (flags & CollisionFlags.Above) != 0 ? 0 : Mathf.Max(0, mantleTime - dt);
            combat.Moving = true;
        }

        public void Step(Vector2 input, bool sprint, bool jump, bool dash, float dt)
        {
            if (dt <= 0 || combat.Paused || !combat.IsAlive || !Body.enabled) return;
            StepOffset = Mathf.Lerp(StepOffset, 0, dt * 13);
            Vector3 wish = transform.TransformDirection(Vector3.ClampMagnitude(new Vector3(input.x, 0, input.y), 1));
            if (dash) TryDash(eyes.forward);
            if (combat.Traveling)
            {
                combat.Moving = true;
                mantleTime = coyote = buffered = 0;
                if (!impulseDuringTravel) vertical = 0;
                return;
            }
            impulseDuringTravel = false;
            if (Mantling && !combat.Frozen)
            {
                Climb(dt);
                return;
            }
            mantleTime = 0;
            bool grounded = Grounded && vertical <= 0;
            if (grounded) airJumps = 0;
            coyote = grounded ? .115f : coyote - dt;
            buffered = jump ? .12f : buffered - dt;
            Sprinting = sprint && wish.sqrMagnitude > .01f && !combat.Blocking && !combat.Frozen;
            float speed = (Sprinting ? 8.4f : 5.5f) * combat.MovementMultiplier;
            horizontal = Vector3.MoveTowards(horizontal, wish * speed, dt * (Grounded ? 58 : 24));
            if (combat.Frozen) horizontal = Vector3.zero;
            if (grounded) vertical = -4;
            if (buffered > 0 && !combat.Frozen && (coyote > 0 || AirJumpsRemaining > 0))
            {
                if (coyote <= 0) airJumps++;
                vertical = 7.8f;
                buffered = coyote = 0;
            }
            // Integrate using mean velocity to keep the pad apex consistent across frame rates.
            float previous = vertical;
            vertical = Mathf.Max(-38, vertical - Gravity * dt);
            var start = transform.position;
            var flags = MoveBody((horizontal + Vector3.up * ((previous + vertical) * .5f)) * dt);
            if (Grounded) airJumps = 0;
            if ((flags & CollisionFlags.Sides) != 0 && wish.sqrMagnitude > .01f &&
                !combat.Frozen && vertical <= 0) TryMantle(wish);
            Vector3 actual = transform.position - start;
            actual.y = 0;
            combat.Moving = actual.sqrMagnitude > .000001f;
            if (Grounded) Stride += actual.magnitude * 1.9f;
        }
    }
}

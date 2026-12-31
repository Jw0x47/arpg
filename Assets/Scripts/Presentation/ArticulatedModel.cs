using UnityEngine;

namespace Ashenfall.Presentation
{
    public sealed class ArticulatedModel : MonoBehaviour
    {
        internal Transform Body, Head, LeftArm, RightArm, LeftLeg, RightLeg, Halo, Weapon;
        internal bool Floating, Quadruped, Ranged;
        Vector3 previous;
        float phase, stride, speed, attack, flinch, collapse;
        bool dead;

        public void Attack() => attack = 1;
        public void Flinch() => flinch = 1;
        public void Die() => dead = true;

        void Start()
        {
            previous = transform.position;
            phase = previous.x * 3.1f + previous.z;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!Body || dt <= 0) return;
            Vector3 delta = transform.position - previous;
            previous = transform.position;
            float distance = Mathf.Min(delta.magnitude, 8 * dt) / transform.localScale.y;
            speed = Mathf.MoveTowards(speed, Mathf.Clamp01(distance / (dt * 2)), dt * 7);
            stride += distance * 3.8f;
            phase += dt * 2.7f;
            attack = Mathf.Max(0, attack - dt * 2.3f);
            flinch = Mathf.Max(0, flinch - dt * 5);
            if (dead) collapse = Mathf.Min(1, collapse + dt * 2.8f);

            float breath = Mathf.Sin(phase);
            float step = Mathf.Sin(stride) * speed;
            float strike = Mathf.Sin(attack * Mathf.PI);
            float recoil = Mathf.Sin(flinch * Mathf.PI);
            float lift = Floating ? .085f * breath : .013f * breath + Mathf.Abs(step) * .064f;
            Body.localPosition = Vector3.up * (lift - collapse * .45f);
            Body.localRotation = Quaternion.Euler(9*strike - 10*recoil, -18*strike, 6*recoil);
            transform.localRotation = Quaternion.Euler(-80 * collapse * collapse, 0, 0);
            if (Head) Head.localRotation = Quaternion.Euler(-3*breath - 16*recoil, 7*Mathf.Cos(phase*.54f), 0);
            if (Halo) Halo.localRotation = Quaternion.Euler(0, 0, phase * 7);
            if (LeftArm)
            {
                float reach = Quadruped ? -38 * strike : -68 * strike - 9;
                LeftArm.localRotation = Quaternion.Euler(reach + 27*step + breath*3, 0, -6*strike);
                RightArm.localRotation = Quaternion.Euler(reach - 27*step - breath*3, -20*strike, 14*strike);
            }
            if (Weapon)
            {
                // Counter the shoulder rotation so the blade leads the hand on impact.
                float swing = Ranged ? 62 : 127;
                Weapon.localRotation = Quaternion.Euler(20 + strike*swing + step*15, 0, -11 + strike*15);
            }
            if (LeftLeg)
            {
                LeftLeg.localRotation = Quaternion.Euler(-29*step,0,0);
                RightLeg.localRotation = Quaternion.Euler(29*step,0,0);
            }
        }
    }
}

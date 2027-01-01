using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.Combat;
using UnityEngine;

namespace Ashenfall.Player
{
    public sealed class FirstPersonViewModelRig : MonoBehaviour
    {
        public WeaponType MainHand { get; private set; }
        public WeaponType OffHand { get; private set; }
        public Camera Overlay { get; private set; }
        public bool IsOffHandVisible => off && off.gameObject.activeInHierarchy;
        public Vector3 OffHandLocalPos => left.localPosition;
        public float CurrentSwingPhase { get; private set; }
        readonly Armory forge = new();
        readonly List<Transform> fingers = new();
        Transform left, right, main, off, leftSleeve, rightSleeve;
        TrailRenderer ribbon;
        Material glow;
        CombatEngine engine;
        IGameEventBus events;
        float swing, guard, flash, recoil, comboWindow, flinch;
        int combo;
        bool casting, offSlash;
        float? sample;

        public void Initialize(Camera eyes, CombatEngine combat)
        {
            engine = combat;
            events = combat.Bus;
            eyes.cullingMask &= ~(1 << Armory.Layer);
            Overlay = Armory.Joint(transform, "First person").gameObject.AddComponent<Camera>();
            Overlay.cullingMask = 1 << Armory.Layer;
            Overlay.depth = eyes.depth + 1;
            Overlay.clearFlags = CameraClearFlags.Depth;
            Overlay.nearClipPlane = .025f;
            Overlay.farClipPlane = 4;
            Overlay.fieldOfView = 66;
            var key = Armory.Joint(Overlay.transform, "Forge light").gameObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.cullingMask = Overlay.cullingMask;
            key.transform.localRotation = Quaternion.Euler(36, -34, 0);
            key.color = new Color(1, .89f, .73f);
            key.intensity = 1.45f;
            left = Armory.Joint(Overlay.transform, "Left grip");
            right = Armory.Joint(Overlay.transform, "Right grip");
            leftSleeve = forge.Hand(left, -1, fingers);
            rightSleeve = forge.Hand(right, 1, fingers);
            glow = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard"));
            ribbon = Armory.Joint(right, "Blade wake", new Vector3(0,.58f,0)).gameObject.AddComponent<TrailRenderer>();
            ribbon.sharedMaterial = glow;
            ribbon.time = .12f;
            ribbon.startWidth = .17f;
            ribbon.endWidth = 0;
            ribbon.startColor = new Color(1,.66f,.13f,.94f);
            ribbon.endColor = new Color(1,.13f,.02f,0);
            ribbon.emitting = false;
            events.Subscribe<SkillCastEvent>(OnCast);
            events.Subscribe<HitEvent>(OnHit);
            RefreshEquipment();
            Animate(0,0,0,0);
        }

        void OnDestroy()
        {
            events?.Unsubscribe<SkillCastEvent>(OnCast);
            events?.Unsubscribe<HitEvent>(OnHit);
            forge.Dispose();
            if (glow) Armory.Free(glow);
        }

        WeaponType Equipped(Slot slot)
        {
            var item = engine.Hero.Equipment[(int)slot];
            return ItemData.IsEmpty(item) ? WeaponType.None : item.Weapon;
        }

        public void RefreshEquipment()
        {
            MainHand = Equipped(Slot.MainHand);
            OffHand = Equipped(Slot.OffHand);
            if (main)
            {
                main.gameObject.SetActive(false);
                Armory.Free(main.gameObject);
            }
            if (off)
            {
                off.gameObject.SetActive(false);
                Armory.Free(off.gameObject);
            }
            offSlash = false;
            comboWindow = swing = recoil = 0;
            ribbon.Clear();
            main = Armory.Joint(right, MainHand.ToString());
            off = Armory.Joint(left, OffHand.ToString());
            off.gameObject.SetActive(!MainHand.IsTwoHanded() && OffHand != WeaponType.None);
            // Keep the striking edge clear of the crosshair and the NPC labels at rest.
            main.localScale = Vector3.one * .87f;
            off.localScale = Vector3.one * .84f;
            forge.Weapon(main, MainHand);
            if (off.gameObject.activeSelf) forge.Weapon(off, OffHand);
        }

        void OnCast(SkillCastEvent e)
        {
            if (e.Caster != engine.gameObject) return;
            var spec = SkillCatalog.Base(e.Skill);
            if ((spec.Flags & HitFlags.Melee) != 0)
            {
                bool dual = OffHand == WeaponType.Dagger && MainHand is WeaponType.Axe or WeaponType.Dagger or WeaponType.Wand;
                offSlash = dual && comboWindow > 0 && !offSlash;
                combo = comboWindow > 0 ? (combo+1)%3 : 0;
                comboWindow = .96f;
                swing = 1;
                ribbon.Clear();
            }
            else { casting = spec.IsSpell; recoil = 1; }
        }

        void OnHit(HitEvent e)
        {
            if (!ReferenceEquals(e.Target, engine)) return;
            if (e.Result.Blocked) flash = e.Result.Parried ? 1 : .45f;
            if (e.Result.DamageDealt > 0 || e.Result.Absorbed > 0) flinch = 1;
        }

        // Hold the same main-hand animation used in play, without time-dependent sway.
        public void SampleSwing(float phase)
        {
            sample = Mathf.Clamp01(phase);
            Animate(0, 0, 0, 0);
        }

        public void ReleaseSwingSample() => sample = null;

        public void Animate(float dt, float stride, float bob, float draw = 0)
        {
            if (MainHand != Equipped(Slot.MainHand) || OffHand != Equipped(Slot.OffHand)) RefreshEquipment();
            guard = Mathf.MoveTowards(guard, engine.Blocking ? 1 : 0, dt * 10);
            if (sample.HasValue) Pose(sample.Value);
            else Pose(1 - swing, combo, offSlash, guard, recoil, flash, stride, bob);
            flinch = Mathf.Max(0, flinch - dt * 4.5f);
            comboWindow -= dt;
            swing = Mathf.Max(0, swing - dt * 2.9f);
            flash = Mathf.Max(0, flash - dt * 4);
            recoil = Mathf.Max(0, recoil - dt * 3.7f);
        }

        // A turning wrist should not swing the elbow over the top of the camera.
        static void AimForearm(Transform sleeve, Transform grip, int side)
        {
            var elbow = new Vector3(side * .53f, -.52f, .12f);
            var toElbow = Quaternion.Inverse(grip.localRotation) * (elbow - grip.localPosition).normalized;
            sleeve.localPosition = toElbow * .085f;
            sleeve.localRotation = Quaternion.FromToRotation(Vector3.down, toElbow);
        }

        void Pose(float phase, int combo = 0, bool offSlash = false, float guard = 0, float recoil = 0,
            float flash = 0, float stride = 0, float bob = 0)
        {
            CurrentSwingPhase = phase;
            float arc = Mathf.Sin(phase * Mathf.PI);
            float slash = offSlash ? arc : 0;
            float pulse = offSlash ? 0 : arc;
            float sweep = (combo == 1 ? -1 : 1) * pulse;
            float thrust = combo == 2 ? pulse : 0;
            float spell = casting && !off.gameObject.activeSelf ? Mathf.Sin(recoil * Mathf.PI) : 0;
            float breathe = sample.HasValue ? 0 : .008f * Mathf.Sin(Time.time * 2);
            var sway = new Vector3(.024f * bob * Mathf.Cos(stride), breathe + .017f * bob * Mathf.Sin(2*stride),0);
            right.localPosition = sway + new Vector3(.515f - .39f * sweep - .11f * guard,
                -.303f + .246f * pulse + .066f * recoil, .69f + .22f * thrust - .1f * recoil);
            right.localRotation = Quaternion.Euler(32 + pulse * 30 - recoil * 21, -8, 1 + 55 * sweep + guard * 48);
            left.localPosition = sway + new Vector3(-.566f + .37f * guard + .08f * spell,
                -.33f + guard * .133f + .076f * spell, .715f - .074f * flash + .14f * spell);
            left.localRotation = Quaternion.Euler(-7 + flash * 12, 10 - guard * 8, -11 + guard * 15);
            left.localPosition += new Vector3(.39f, .15f, .14f) * slash;
            left.localRotation *= Quaternion.Euler(51 * slash, 0, -62 * slash);
            if (off.gameObject.activeSelf && OffHand is WeaponType.HeaterShield or WeaponType.TowerShield)
                left.localPosition += new Vector3(-.052f, -.13f, 0) * (1 - guard);
            if (MainHand is WeaponType.Axe or WeaponType.Warhammer or WeaponType.Greatsword)
            {
                float rightRest = (1 - guard) * (1 - pulse) * (1 - recoil);
                right.localPosition += new Vector3(.086f, -.11f, 0) * rightRest;
                right.localRotation *= Quaternion.Euler(38 * rightRest, 0, -24 * rightRest);
            }
            if (!sample.HasValue && flinch > 0)
            {
                right.localPosition += new Vector3(.04f, -.09f, -.08f) * flinch;
                right.localRotation *= Quaternion.Euler(-15 * flinch, 0, -8 * flinch);
            }
            AimForearm(rightSleeve, right, 1);
            AimForearm(leftSleeve, left, -1);
            for (int i = 0; i < fingers.Count; i++)
            {
                float open = casting && i < 4 ? spell : 0;
                fingers[i].localRotation = Quaternion.Euler(0, (i < 4 ? -1 : 1) * open * 83, (i%4 - 1.5f) * open * 8);
            }
            glow.color = Color.Lerp(Color.white, Color.cyan, flash);
            var grip = offSlash ? left : right;
            if (ribbon.transform.parent != grip) ribbon.transform.SetParent(grip, false);
            ribbon.emitting = phase > .07f && phase < .8f || flash > .55f;
            if (flash > .55f) ribbon.transform.localPosition = new Vector3(-.22f, .3f * flash,.05f);
            else ribbon.transform.localPosition = new Vector3(0, offSlash || MainHand == WeaponType.Dagger ? .35f : .58f,0);
        }
    }
}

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
        readonly Armory forge = new();
        readonly List<Transform> fingers = new();
        Transform left, right, main, off, arrow;
        LineRenderer cord;
        TrailRenderer ribbon;
        Material glow;
        CombatEngine engine;
        IGameEventBus events;
        float swing, guard, flash, recoil, release, comboWindow;
        int combo;
        bool casting;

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
            forge.Hand(left, -1, fingers);
            forge.Hand(right, 1, fingers);
            glow = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard"));
            cord = Armory.Joint(left, "Bowstring").gameObject.AddComponent<LineRenderer>();
            cord.useWorldSpace = false;
            cord.positionCount = 3;
            cord.startWidth = cord.endWidth = .004f;
            cord.sharedMaterial = glow;
            arrow = Armory.Joint(Overlay.transform, "Arrow");
            forge.Arrow(arrow);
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
            if (main) Armory.Free(main.gameObject);
            if (off) Armory.Free(off.gameObject);
            bool bow = MainHand == WeaponType.Bow;
            main = Armory.Joint(bow ? left : right, MainHand.ToString());
            off = Armory.Joint(bow ? right : left, OffHand.ToString());
            // Keep the striking edge clear of the crosshair and the NPC labels at rest.
            if (!bow) main.localScale = Vector3.one * .87f;
            off.localScale = Vector3.one * .84f;
            forge.Weapon(main, MainHand);
            forge.Weapon(off, OffHand);
            cord.enabled = bow;
            arrow.gameObject.SetActive(bow);
        }

        void OnCast(SkillCastEvent e)
        {
            if (e.Caster != engine.gameObject) return;
            var spec = SkillCatalog.Base(e.Skill);
            if ((spec.Flags & HitFlags.Melee) != 0)
            {
                combo = comboWindow > 0 ? (combo+1)%3 : 0;
                comboWindow = .96f;
                swing = 1;
                ribbon.Clear();
            }
            else if (e.Skill is SkillId.PhantomArrow or SkillId.RainOfArrows) release = 1;
            else { casting = spec.IsSpell; recoil = 1; }
        }

        void OnHit(HitEvent e)
        {
            if (ReferenceEquals(e.Target, engine) && e.Result.Blocked) flash = e.Result.Parried ? 1 : .45f;
        }

        public void Animate(float dt, float stride, float bob, float draw)
        {
            if (MainHand != Equipped(Slot.MainHand) || OffHand != Equipped(Slot.OffHand)) RefreshEquipment();
            guard = Mathf.MoveTowards(guard, engine.Blocking ? 1 : 0, dt * 10);
            float pulse = Mathf.Sin(swing * Mathf.PI);
            float sweep = (combo == 1 ? -1 : 1) * pulse;
            float thrust = combo == 2 ? pulse : 0;
            float spell = Mathf.Sin(recoil * Mathf.PI);
            bool bow = MainHand == WeaponType.Bow;
            float breathe = .008f * Mathf.Sin(Time.time * 2);
            var sway = new Vector3(.024f * bob * Mathf.Cos(stride), breathe + .017f * bob * Mathf.Sin(2*stride),0);
            right.localPosition = sway + new Vector3(.515f - .39f * sweep - .11f * guard,
                -.303f + .13f * pulse + .066f * recoil, .69f + .22f * thrust - .1f * recoil);
            right.localRotation = Quaternion.Euler(32 + pulse * 47 - recoil * 21, -8, 1 + 65 * sweep + guard * 48);
            left.localPosition = sway + new Vector3(-.566f + .37f * guard + .08f * spell,
                -.33f + guard * .133f + .076f * spell, .715f - .074f * flash + .14f * spell);
            left.localRotation = Quaternion.Euler(-7 + flash * 12, 10 - guard * 8, -11 + guard * 15);
            // Let heavy equipment settle below the sightline between swings and blocks.
            float rest = (1 - guard) * (1 - pulse) * (1 - recoil);
            if (OffHand is WeaponType.HeaterShield or WeaponType.TowerShield)
                left.localPosition += new Vector3(-.052f, -.13f, 0) * rest;
            if (MainHand is WeaponType.Axe or WeaponType.Warhammer or WeaponType.Greatsword)
            {
                right.localPosition += new Vector3(.086f, -.11f, 0) * rest;
                right.localRotation *= Quaternion.Euler(38 * rest, 0, -24 * rest);
            }
            if (bow)
            {
                left.localPosition = sway + new Vector3(-.268f + .15f * draw, -.135f + .08f * draw, .861f);
                left.localRotation = Quaternion.Euler(0,0,-13 + draw * 9);
                right.localPosition = new Vector3(.19f - .105f * draw + release * .2f,-.198f,.54f - .19f * draw);
                arrow.gameObject.SetActive(release < .72f);
                arrow.localPosition = right.localPosition + new Vector3(-.04f,.045f,0);
                arrow.LookAt(left.position + transform.right * .058f);
                cord.SetPosition(0,new Vector3(0,.76f,-.25f));
                cord.SetPosition(1,left.InverseTransformPoint(arrow.position));
                cord.SetPosition(2,new Vector3(0,-.76f,-.25f));
            }
            for (int i = 0; i < fingers.Count; i++)
            {
                float open = (casting && i < 4 ? spell : 0) + (bow && i >= 4 ? release : 0);
                fingers[i].localRotation = Quaternion.Euler(0, (i < 4 ? -1 : 1) * open * 83, (i%4 - 1.5f) * open * 8);
            }
            glow.color = Color.Lerp(Color.white, Color.cyan, flash);
            ribbon.emitting = swing > .2f && swing < .93f || flash > .55f;
            if (flash > .55f) ribbon.transform.localPosition = new Vector3(-.22f, .3f * flash,.05f);
            else ribbon.transform.localPosition = new Vector3(0, MainHand == WeaponType.Dagger ? .35f : .58f,0);
            comboWindow -= dt;
            swing = Mathf.Max(0, swing - dt * 2.9f);
            flash = Mathf.Max(0, flash - dt * 4);
            recoil = Mathf.Max(0, recoil - dt * 3.7f);
            release = Mathf.Max(0, release - dt * 4.5f);
        }
    }
}

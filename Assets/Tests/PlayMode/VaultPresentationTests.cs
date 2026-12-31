using System.Linq;
using System.Reflection;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Progression;
using Ashenfall.UI;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class VaultPresentationTests : MainSceneFixture
    {
        [TestCase(1280, 720, 1f)]
        [TestCase(1600, 900, 1.25f)]
        [TestCase(1920, 1080, 1.5f)]
        public void ProjectedLinksAndMapsHitRasterPixelsAtScreenScale(int width, int height, float scale)
        {
            StartHero(Class.Vanguard);
            Assert.True(Game.OpenVault(0, VaultObjectiveKind.Monoliths));
            var ui = Game.UI;
            // Headless Unity cannot resize the Game view. Check the production transform
            // independently so an identity matrix cannot pass the local raster probes.
            var screen = (Matrix4x4)typeof(AshenfallUI).GetMethod("ScreenMatrix", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { width, height });
            Assert.AreEqual(new Vector3(width, height, 0), screen.MultiplyPoint3x4(new Vector3(1280, 720)));
            Assert.AreEqual(new Vector3(320, 180) * scale, screen.MultiplyPoint3x4(new Vector3(320, 180)));
            Assert.AreEqual(48, Game.Data.Nodes.Count);
            Game.ShowPanel(PanelId.Passives);
            Assert.True(ui.PassiveLinkBoundsCheck(width, height), "Default projection");
            Hero.PassivePoints = 3;
            for (int i = 0; i < 3; ++i) Game.Actions.Allocate(PassiveTree.Nodes.First(n => PassiveTree.CanAllocate(Hero, n.Id)).Id);
            Assert.AreEqual(3, Game.Data.Nodes.Count(n => n.Allocated));
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(AshenfallUI).GetField("zoom", fields).SetValue(ui, 1.55f);
            typeof(AshenfallUI).GetField("pan", fields).SetValue(ui, new Vector2(132, -57));
            Assert.True(ui.PassiveLinkBoundsCheck(width, height), "Clipped, allocated links");
            Game.ShowPanel(PanelId.None);
            foreach (float yaw in new[] { 0f, 37f, 165f })
            {
                Game.Rig.Motor.Teleport(Game.Layout.Rooms[3].Center + new Vector3(9, 13, 16));
                Game.Rig.SetLook(yaw, 17);
                Assert.True(ui.MapProjectionCheck(width, height, false), $"Rotating mini map at {yaw}");
                Assert.True(ui.MapProjectionCheck(width, height, true), $"Full compass map at {yaw}");
            }
        }

        static readonly float[] Phases = { 0, .25f, .5f, .75f, 1 };

        static Transform Weapon(Transform parent, WeaponType kind) =>
            parent.Cast<Transform>().Single(t => t.name == kind.ToString() && t.gameObject.activeInHierarchy);

        [TestCase(WeaponType.Axe, WeaponType.HeaterShield, true)]
        [TestCase(WeaponType.Wand, WeaponType.TowerShield, true)]
        [TestCase(WeaponType.Dagger, WeaponType.Dagger, true)]
        [TestCase(WeaponType.Bow, WeaponType.HeaterShield, false)]
        [TestCase(WeaponType.Greatsword, WeaponType.Dagger, false)]
        [TestCase(WeaponType.Warhammer, WeaponType.TowerShield, false)]
        [TestCase(WeaponType.Staff, WeaponType.HeaterShield, false)]
        public void MainSwingKeepsTheLeftGripStableEvenWithStaleEquipment(WeaponType main, WeaponType off, bool visible)
        {
            StartHero(Class.Vanguard);
            var view = Game.Rig.View;
            var left = view.Overlay.transform.Find("Left grip");
            var right = view.Overlay.transform.Find("Right grip");
            var oldShield = Weapon(left, WeaponType.HeaterShield);
            var oldAxe = Weapon(right, WeaponType.Axe);
            // Inject an incompatible legacy off-hand directly to exercise the rig's
            // own visibility rule, independent of inventory normalization.
            Hero.Equipment[(int)Slot.MainHand].Weapon = main;
            Hero.Equipment[(int)Slot.OffHand].Weapon = off;
            view.RefreshEquipment();
            Assert.False(oldShield.gameObject.activeSelf);
            Assert.False(oldAxe.gameObject.activeSelf);
            var active = Weapon(main == WeaponType.Bow ? left : right, main);
            Assert.IsNotEmpty(active.GetComponentsInChildren<MeshRenderer>());
            view.SampleSwing(0);
            var rest = left.localPosition;
            var rotation = left.localRotation;
            var initialRight = right.localPosition;
            foreach (float t in Phases)
            {
                view.SampleSwing(t);
                Assert.AreEqual(t, view.CurrentSwingPhase);
                Assert.AreEqual(visible, view.IsOffHandVisible);
                Assert.AreEqual(visible ? 1 : 0, left.Cast<Transform>().Count(child =>
                    child.name == off.ToString() && child.gameObject.activeInHierarchy));
                if (visible) Assert.IsNotEmpty(Weapon(left, off).GetComponentsInChildren<MeshRenderer>());
                Assert.AreEqual(rest, left.localPosition, $"Off-hand at {t}");
                Assert.AreEqual(rotation, left.localRotation);
                Assert.True(active.gameObject.activeInHierarchy);
                if (t == .5f && main != WeaponType.Bow)
                    Assert.Greater(Vector3.Distance(initialRight, right.localPosition), .25f);
                Assert.AreEqual(main == WeaponType.Bow, left.Find("Bowstring").GetComponent<LineRenderer>().enabled);
            }
            view.ReleaseSwingSample();
            Hero.Equipment[(int)Slot.MainHand].Weapon = WeaponType.Axe;
            Hero.Equipment[(int)Slot.OffHand].Weapon = WeaponType.HeaterShield;
            view.RefreshEquipment();
            Assert.False(active.gameObject.activeSelf);
            Assert.True(view.IsOffHandVisible);
            Assert.False(view.Overlay.transform.Find("Arrow").gameObject.activeSelf);
        }

        [Test]
        public void ThreeLiveDualStrikesAlternateRightLeftRight()
        {
            StartHero(Class.Vanguard);
            var dagger = new ItemGenerator(61).Generate(1, Rarity.Common, Slot.OffHand);
            dagger.Weapon = WeaponType.Dagger;
            Equip(dagger);
            var view = Game.Rig.View;
            view.Animate(0, 0, 0, 0);
            Assert.AreEqual(WeaponType.Dagger, view.OffHand);
            var rest = view.OffHandLocalPos;
            for (int hit = 0; hit < 3; hit++)
            {
                Cast(Eye.position + Eye.forward * 4);
                foreach (float t in Phases)
                {
                    view.Animate(.25f / 2.9f, 0, 0, 0);
                    Assert.AreEqual(t, view.CurrentSwingPhase, .0001);
                    Assert.True(view.IsOffHandVisible);
                    float travel = Vector3.Distance(rest, view.OffHandLocalPos);
                    if (hit == 1 && t > 0 && t < 1) Assert.Greater(travel, .25f);
                    else Assert.Less(travel, .001f, $"Strike {hit+1} at {t}");
                }
                Game.Combat.Tick(.5f);
            }
        }

        [Test]
        public void GuardRaisesShieldAndSpellRecoilDoesNot()
        {
            StartHero(Class.Vanguard);
            var view = Game.Rig.View;
            view.Animate(0, 0, 0, 0);
            var rest = view.OffHandLocalPos;
            Game.Combat.SetBlocking(true);
            view.Animate(.12f, 0, 0, 0);
            Assert.Greater(view.OffHandLocalPos.y, rest.y + .2f);
            Game.Combat.SetBlocking(false);
            view.Animate(.12f, 0, 0, 0);
            VaultAbilityCatalog.TryEquip(Hero, SkillSlot.Q, SkillId.Fireball, SupportGemId.GreaterArea);
            Cast(Eye.position + Eye.forward * 8, SkillSlot.Q);
            view.Animate(.5f / 3.7f, 0, 0, 0);
            view.Animate(0, 0, 0, 0);
            Assert.True(view.IsOffHandVisible);
            Assert.AreEqual(rest, view.OffHandLocalPos);
        }
    }
}

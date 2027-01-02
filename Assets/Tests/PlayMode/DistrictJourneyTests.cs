using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Ashenfall.Core;
using Ashenfall.Game;
using Ashenfall.Persistence;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class DistrictJourneyTests
    {
        AshenfallGameDirector game;
        SaveManager saves;
        GameObject root;

        void Start(bool hardcore = false)
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.True(HarvestDesign.TryParse(asset.text, out var design, out var error), error);
            saves = new SaveManager(Path.Combine(new SaveManager().DirectoryPath, System.Guid.NewGuid().ToString("N")));
            root = new GameObject("District journey");
            game = root.AddComponent<AshenfallGameDirector>();
            typeof(AshenfallGameDirector).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(game, new object[] { saves, true, design });
            Assert.True(game.NewGame(0, hardcore:hardcore, seed: 521));
            Assert.True(game.Combat.Invulnerable);
        }

        void Leave()
        {
            game.Rig.Motor.Teleport(game.Layout.Rooms[1].Center + Vector3.up*.05f);
            game.TickDistrict(.1f);
            Assert.True(game.Data.Away, saves.LastError);
            Assert.False(game.Combat.Invulnerable);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (root) Object.Destroy(root);
            yield return null;
            if (saves != null && Directory.Exists(saves.DirectoryPath)) Directory.Delete(saves.DirectoryPath,true);
        }

        [UnityTest]
        public IEnumerator ContractsLockAndPayOnceAtArch()
        {
            Start();
            game.ShowPanel(PanelId.Bingo);
            Assert.AreEqual(PanelId.Bingo,game.UI.Panel);
            var book = game.Data.Journal;
            book.Select(3);
            game.ShowPanel(PanelId.None);
            var boss = game.Monsters.Monsters.Single(a => a.IsBoss);
            Leave();
            book.Select(1);
            Assert.AreEqual(3,book.Choice);
            game.ShowPanel(PanelId.Stash);
            Assert.AreEqual(PanelId.None, game.UI.Panel);
            game.ShowPanel(PanelId.Bingo);
            float time = game.Data.DistrictSeconds;
            game.TickDistrict(90);
            Assert.AreEqual(time,game.Data.DistrictSeconds);
            game.ShowPanel(PanelId.None);
            Assert.True(game.TryCollectJunk(0,4));
            game.Rig.Motor.Teleport(boss.transform.position+Vector3.forward*3);
            game.TickDistrict(1);
            Assert.True(boss.TakeDamage(new CombatHitInfo { Faction=Faction.Player, Damage=100000 }).Killed);
            game.TickDistrict(1);
            Assert.True(book.Ready);
            Assert.False(game.BankDistrict());
            Assert.True(game.Save());
            Assert.AreEqual(0,saves.Load(0).Character.JunkCount);
            game.Rig.Motor.Teleport(game.Layout.PlayerSpawn);
            game.TickDistrict(1);
            int gold = game.Hero.Gold;
            var gate=game.World.Objects.Single(o => o.Kind==WorldObjectKind.Exit && o.name=="Market arch");
            gate.Interact(game.Rig.gameObject);
            Assert.True(book.Banked,saves.LastError);
            Assert.False(game.BankDistrict());
            Assert.AreEqual(PanelId.VaultSummary,game.UI.Panel);
            Assert.AreEqual(gold+100,game.Hero.Gold);
            Assert.AreEqual(1,game.Hero.ExpeditionsWon);
            Assert.AreEqual(1,game.Hero.Inventory.Count);
            int seed=game.Layout.Seed;
            book.Continue();
            Assert.AreNotEqual(seed,game.Layout.Seed);
            Assert.False(game.Data.Away);
            Assert.True(game.ReturnToTitle());
            Assert.True(game.Continue(0));
            Assert.AreEqual(4,game.Hero.JunkCount);
            Assert.AreEqual(1,game.Hero.DistrictRoll);
            Assert.AreEqual(1,game.Hero.ExpeditionsWon);
            yield return null;
        }

        [UnityTest]
        public IEnumerator QuitTimeoutAndDeathProtectDeparture()
        {
            Start();
            Assert.True(game.TryCollectJunk(1,3));
            Leave();
            Assert.True(game.TryCollectJunk(2,6));
            Assert.True(game.ReturnToTitle());
            Assert.True(game.Continue(0));
            Assert.AreEqual(3,game.Hero.JunkCount);
            Leave();
            Assert.True(game.TryCollectJunk(0,5));
            game.TickDistrict(1201);
            Assert.AreEqual(GameState.Dead,game.State);
            Assert.True(game.Respawn());
            Assert.AreEqual(3,game.Hero.JunkCount);
            Leave();
            Assert.True(game.TryCollectJunk(0,6));
            game.Combat.TakeDamage(new CombatHitInfo { Faction=Faction.Enemy, Damage=100000, Flags=HitFlags.DamageOverTime });
            yield return null;
            Assert.AreEqual(GameState.Dead,game.State);
            Assert.True(game.Respawn());
            Assert.True(game.Combat.IsAlive);
            Assert.AreEqual(3,game.Hero.JunkCount);
            Assert.AreEqual(0,game.Hero.DistrictRoll);
        }

        [UnityTest]
        public IEnumerator ThreeOtherContractsBankThroughRealPickupsAndBeaconInteractions()
        {
            Start();
            for (int choice=0; choice<=2; choice++)
            {
                var book=game.Data.Journal;
                book.Select(choice);
                Leave();
                if (choice==0)
                {
                    foreach (var beacon in game.World.Objects.Where(o=>o.Kind==WorldObjectKind.Waypoint).ToArray())
                        beacon.Interact(game.Rig.gameObject);
                }
                else
                {
                    foreach (var cache in game.World.Objects.Where(o => o.Kind==WorldObjectKind.Chest).ToArray())
                    {
                        if (cache.transform.parent.position==game.Layout.Rooms[0].Center) continue;
                        cache.Interact(game.Rig.gameObject);
                        cache.Interact(game.Rig.gameObject);
                        foreach (var drop in game.World.Objects.Where(o=>o.Kind==WorldObjectKind.Loot).ToArray())
                            drop.Interact(game.Rig.gameObject);
                        game.TickDistrict(.1f);
                        if (book.Ready) break;
                    }
                }
                game.TickDistrict(.1f);
                Assert.True(book.Ready, game.Data.Contract);
                game.Rig.Motor.Teleport(game.Layout.PlayerSpawn);
                Assert.True(game.BankDistrict(), saves.LastError);
                book.Continue();
                Assert.AreEqual(choice+1,game.Hero.ExpeditionsWon);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator MarketSuppliesCannotBeRepeatedByReloading()
        {
            Start();
            var cache=game.World.Objects.First(o=>o.Kind==WorldObjectKind.Chest &&
                o.transform.parent.position==game.Layout.Rooms[0].Center && o.Prompt.StartsWith("Open"));
            string id=cache.name;
            cache.Interact(game.Rig.gameObject);
            Assert.False(cache.Available);
            Assert.True(game.ReturnToTitle());
            Assert.True(game.Continue(0));
            Assert.False(game.World.Objects.Single(o=>o.name==id &&
                o.transform.parent.position==game.Layout.Rooms[0].Center).Available);
            yield return null;
        }

        [UnityTest]
        public IEnumerator HardcoreTimeoutLeavesMemorial()
        {
            Start(true);
            Leave();
            game.TickDistrict(1201);
            Assert.False(game.Respawn());
            Assert.True(game.ReturnToTitle(),saves.LastError);
            Assert.True(saves.Load(0).Character.IsDead);
            Assert.False(game.Continue(0));
            yield return null;
        }
    }
}

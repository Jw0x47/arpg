using System.Collections;
using System.IO;
using System.Reflection;
using Ashenfall.Core;
using Ashenfall.Game;
using Ashenfall.Persistence;
using Ashenfall.Progression;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class HarvestTrainingFlowTests
    {
        [UnityTest]
        public IEnumerator ActionsRequireTheirPanelAndApplyToLiveStats()
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.True(HarvestDesign.TryParse(asset.text, out var design, out var error), error);
            var dir = Path.Combine(new SaveManager().DirectoryPath, System.Guid.NewGuid().ToString("N"));
            var root = new GameObject("District training test");
            try
            {
                var game = root.AddComponent<AshenfallGameDirector>();
                typeof(AshenfallGameDirector).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(game, new object[] { new SaveManager(dir), true, design });
                Assert.True(game.NewGame(0, seed: 157));
                var hero = game.Hero;
                var initial = game.Combat.Stats;
                game.Actions.ImproveAttribute(0);
                Assert.AreEqual(3, DistrictProgress.Available(hero));
                game.ShowPanel(PanelId.Passives);
                game.Actions.ImproveAttribute(0);
                Assert.AreEqual(2, DistrictProgress.Available(hero));
                Assert.AreEqual(initial.MaxLife + 8, game.Combat.MaxLife);
                game.Actions.MakeRecipe((int)Product.Tonic);
                Assert.AreEqual(0, hero.Tonics);
                game.ShowPanel(PanelId.Crafting);
                game.Actions.MakeRecipe((int)Product.Tonic);
                Assert.AreEqual(1, hero.Tonics);
                hero.Life = 1;
                game.Actions.DrinkRemedy(true);
                Assert.AreEqual(0, hero.Tonics);
                Assert.Greater(hero.Life, 1);
                game.ShowPanel(PanelId.None);
                for (int i = 0; i < 10; i++) Assert.True(game.TryCollectJunk(i % 3, 1));
                Assert.AreEqual(initial.PickupRadius + .35f, game.Combat.Stats.PickupRadius);
                var hit = new HitEvent
                {
                    Target = game.Monsters.Monsters[0],
                    Hit = new CombatHitInfo { Faction = Faction.Player, Flags = HitFlags.Spell },
                    Result = new HitResult { DamageDealt = 5 }
                };
                for (int i = 0; i < 5; ++i) game.Events.Publish(hit);
                Assert.AreEqual(initial.SpellDamagePercent + 5, game.Combat.Stats.SpellDamagePercent, .001);
                hit.Hit.Flags |= HitFlags.LegendaryProc;
                game.Events.Publish(hit);
                Assert.AreEqual(5, hero.Practice[(int)PracticeKind.Spellcraft]);
            }
            finally
            {
                Object.Destroy(root);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            yield return null;
        }
    }
}

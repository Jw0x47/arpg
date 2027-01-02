using System.Collections;
using System.IO;
using System.Reflection;
using Ashenfall.Core;
using Ashenfall.Game;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class HarvestSalvageFlowTests
    {
        [UnityTest]
        public IEnumerator InventoryRecyclesJunkAndUnlockedGearOnly()
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.True(HarvestDesign.TryParse(asset.text, out var design, out var error), error);
            var dir = Path.Combine(new SaveManager().DirectoryPath, System.Guid.NewGuid().ToString("N"));
            var root = new GameObject("Salvage test");
            try
            {
                var game = root.AddComponent<AshenfallGameDirector>();
                typeof(AshenfallGameDirector).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(game, new object[] { new SaveManager(dir), true, design });
                Assert.True(game.NewGame(0, seed: 521));
                Assert.True(game.TryCollectJunk(2, 20));
                Assert.False(game.TryCollectJunk(1, 1));
                game.Actions.SalvageJunk();
                Assert.AreEqual(20, game.Hero.JunkCount);
                game.ShowPanel(PanelId.Inventory);
                game.Actions.SalvageJunk();
                Assert.AreEqual(20, game.Hero.Scrap);
                game.Actions.UpgradeSalvageTool();
                Assert.AreEqual(1, game.Hero.SalvageTier);
                var helm = new ItemGenerator(521).Generate(1, Rarity.Magic, Slot.Helm);
                helm.Locked = true;
                Assert.True(InventoryService.TryAdd(game.Hero, helm));
                game.Actions.Salvage(0);
                Assert.AreEqual(1, game.Hero.Inventory.Count);
                game.Actions.ToggleLock(0);
                game.Actions.Salvage(0);
                Assert.Zero(game.Hero.Inventory.Count);
                Assert.Greater(game.Hero.Scrap, 0);
                game.ShowPanel(PanelId.None);
                Assert.True(game.TryCollectJunk(1, 4));
                Assert.True(game.ReturnToTitle());
                Assert.True(game.Continue(0));
                Assert.AreEqual(4, game.Hero.TornCloth);
                Assert.AreEqual(1, game.Hero.SalvageTier);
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

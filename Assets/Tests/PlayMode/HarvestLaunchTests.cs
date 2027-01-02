using System.Collections;
using System.IO;
using Ashenfall.Game;
using Ashenfall.Persistence;
using NUnit.Framework;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class HarvestLaunchTests
    {
        [UnityTest]
        public IEnumerator MainSceneDefaultsToDistrictsAndIsolatesEmberholdSaves()
        {
            var storage = new SaveManager();
            int slot = 1;
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByName("Main");
            try
            {
                GameBootstrapper bootstrapper = null;
                foreach (var root in scene.GetRootGameObjects())
                    if (root.TryGetComponent(out bootstrapper)) break;
                Assert.IsNotNull(bootstrapper);
                var director = bootstrapper.Director;
                Assert.True(director.NewGame(slot, seed: 514));
                Assert.True(director.Layout.IsHarvest);
                Assert.GreaterOrEqual(director.Layout.Rooms.Count, 18);
                Assert.AreEqual("Harvest", director.Data.AreaName);
                Assert.False(storage.HasSlotFile(slot));
                Assert.True(new SaveManager(Path.Combine(storage.DirectoryPath, "Harvest")).HasSlotFile(slot));
            }
            finally
            {
                SceneManager.UnloadSceneAsync(scene);
            }
            while (scene.isLoaded) yield return null;
        }
    }
}

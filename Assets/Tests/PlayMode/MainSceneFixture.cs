using System;
using System.Collections;
using System.IO;
using System.Linq;
using Ashenfall.Core;
using Ashenfall.Game;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Ashenfall.Tests.PlayMode
{
    public abstract class MainSceneFixture
    {
        const string SaveVariable = "ASHENFALL_SAVE_DIR";
        string previous, directory, previousEmberhold;
        Scene scene;
        protected AshenfallGameDirector Game;
        protected CharacterState Hero => Game.Hero;
        protected Transform Eye => Game.Data.Camera.transform;

        [UnitySetUp]
        public IEnumerator LoadMain()
        {
            // The legacy vault suite explicitly exercises Emberhold.
            previousEmberhold = Environment.GetEnvironmentVariable("ASHENFALL_TEST_VAULTS");
            Environment.SetEnvironmentVariable("ASHENFALL_TEST_VAULTS", "1");
            previous = Environment.GetEnvironmentVariable(SaveVariable);
            directory = Path.Combine(Path.GetTempPath(), "ashenfall-play-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable(SaveVariable, directory);
            yield return LoadScene();
            Assert.IsTrue(Game.Data.Saves.All(s => s == null));
        }

        // Keep the isolated save directory but discard the entire live session.
        protected IEnumerator LoadScene()
        {
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Additive);
            scene = SceneManager.GetSceneByName("Main");
            Game = scene.GetRootGameObjects().Single(o => o.GetComponent<GameBootstrapper>())
                .GetComponent<GameBootstrapper>().Director;
            Assert.AreEqual(GameState.Title, Game.State);
        }

        [UnityTearDown]
        public IEnumerator UnloadMain()
        {
            Environment.SetEnvironmentVariable("ASHENFALL_TEST_VAULTS", previousEmberhold);
            Environment.SetEnvironmentVariable(SaveVariable, previous);
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
            Assert.IsFalse(Game);
            Assert.AreEqual(1, Time.timeScale);
            Assert.IsNull(UnityEngine.Object.FindAnyObjectByType<WorldRuntime>());
        }

        protected void StartHero(bool hardcore = false, int slot = 0, int seed = 701, string name = "Wayfarer")
        {
            Assert.IsTrue(Game.NewGame(slot, name, hardcore, seed));
            Assert.AreEqual(GameState.Sanctuary, Game.State);
            Assert.AreEqual(string.IsNullOrWhiteSpace(name) ? "Wayfarer" : name.Trim(), Hero.Name);
            Assert.AreSame(Game.Rig.Camera, Game.Data.Camera);
        }

        protected void Look(Vector3 target)
        {
            var euler = Quaternion.LookRotation(target - Eye.position).eulerAngles;
            Game.Rig.SetLook(euler.y, Mathf.DeltaAngle(0, euler.x));
            Physics.SyncTransforms();
        }

        protected void Cast(Vector3 target, SkillSlot slot = SkillSlot.LMB)
        {
            Look(target);
            Assert.IsTrue(Game.Combat.TryCast(slot, Eye.position, Eye.forward), $"Cast {slot} at {target}");
        }

        protected void Use(WorldObject obj, bool approach = true)
        {
            if (approach) Game.Rig.Motor.Teleport(obj.transform.position + Vector3.back * 2.3f);
            // Aim at the interaction point below a chest's nameplate so adjacent drops don't intercept G.
            Look(obj.Kind == WorldObjectKind.Loot ? obj.LabelPosition :
                Vector3.Lerp(obj.transform.position, obj.LabelPosition, .65f));
            Assert.AreSame(obj, Game.World.Focus(Eye), obj.Prompt);
            Assert.IsTrue(Game.Interact());
        }

        protected void Use(WorldObjectKind kind, bool approach = true) =>
            Use(Game.World.Objects.First(o => o.Kind == kind && o.Available), approach);

        protected void Equip(ItemData item)
        {
            Hero.Inventory.Add(item);
            Game.ShowPanel(PanelId.Inventory);
            Game.Actions.Equip(Hero.Inventory.Count - 1);
            Assert.AreSame(item, Hero.Equipment[(int)item.Slot]);
            Game.ShowPanel(PanelId.None);
        }

        protected HitResult Damage(float amount) => Game.Combat.TakeDamage(new CombatHitInfo
        {
            Faction = Faction.Enemy, Flags = HitFlags.DamageOverTime, Damage = amount
        });
    }
}

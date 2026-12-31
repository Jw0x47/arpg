using System;
using Ashenfall.AI;
using Ashenfall.Combat;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.Player;
using Ashenfall.Presentation;
using Ashenfall.Progression;
using Ashenfall.UI;
using Ashenfall.World;
using UnityEngine;

namespace Ashenfall.Game
{
    // Route menu shortcuts before the first person rig reads held buttons.
    [DefaultExecutionOrder(-100)]
    public sealed partial class AshenfallGameDirector : MonoBehaviour
    {
        public GameState State => Data.State;
        public CharacterState Hero => Data.Hero;
        public DungeonLayoutData Layout => Data.Layout;
        public WorldRuntime World { get; private set; }
        public FirstPersonCameraRig Rig { get; private set; }
        public CombatEngine Combat => Rig ? Rig.Combat : null;
        public MonsterDirector Monsters { get; private set; }
        public AshenfallUI UI { get; private set; }
        public UiData Data { get; } = new();
        public UiActions Actions { get; private set; }
        public IGameEventBus Events { get; private set; }
        public SpatialAudioDirector Sound { get; private set; }
        public SaveData Current { get; private set; }

        SaveManager storage;
        ItemGenerator items;
        DeterministicRng rolls;
        Camera titleCamera;
        VfxPoolDirector effects;
        bool automated, victory, memorialSaved, optionsChanged;
        bool Playing => State is GameState.Sanctuary or GameState.Dungeon or GameState.Rift;
        GameState AreaState => Layout.Act switch
        {
            ActId.Sanctuary => GameState.Sanctuary,
            ActId.AstralRift => GameState.Rift,
            _ => GameState.Dungeon
        };

        internal void Initialize(SaveManager saves, bool demo)
        {
            automated = demo;
            storage = saves;
            UI = gameObject.AddComponent<AshenfallUI>();
            Sound = gameObject.AddComponent<SpatialAudioDirector>();
            effects = gameObject.AddComponent<VfxPoolDirector>();
            Monsters = gameObject.AddComponent<MonsterDirector>();
            Actions = BindActions();
            Data.BuyPrice = InventoryService.Price;
            Data.SellPrice = item => InventoryService.Price(item) / 4;
            Data.GamblePrice = _ => ItemGenerator.GamblePrice(Hero);
            Array.Fill(Data.FlaskCapacity, CombatEngine.MaxCharges);
            titleCamera = new GameObject("Emberhold Vista").AddComponent<Camera>();
            titleCamera.transform.SetParent(transform, false);
            titleCamera.gameObject.AddComponent<AudioListener>();
            titleCamera.transform.SetPositionAndRotation(new Vector3(0, 3, -11), Quaternion.Euler(-5, 0, 0));
            ShowTitle();
        }

        // Session isolation also protects a new hero from deferred Unity Destroy callbacks.
        void NewSession()
        {
            Disconnect();
            Events = new GameEventBus();
            Sound.Bind(Events);
            effects.Bind(Events);
            UI.Bind(Data, Actions, Events);
            Events.Subscribe<PanelRequestedEvent>(PanelRequested);
            Events.Subscribe<TravelRequestedEvent>(ExitUsed);
            Events.Subscribe<MonsterKilledEvent>(Killed);
            Events.Subscribe<EquipmentChangedEvent>(EquipmentChanged);
            Events.Subscribe<HitEvent>(Hit);
            Events.Subscribe<ShrineActivatedEvent>(Shrine);
            Events.Subscribe<VaultInteractionEvent>(VaultInteraction);
            Events.Subscribe<VaultLootEvent>(VaultLoot);
            Events.Subscribe<SpawnerEvent>(Spawner);
        }

        void Disconnect()
        {
            if (Events == null) return;
            Events.Unsubscribe<PanelRequestedEvent>(PanelRequested);
            Events.Unsubscribe<TravelRequestedEvent>(ExitUsed);
            Events.Unsubscribe<MonsterKilledEvent>(Killed);
            Events.Unsubscribe<EquipmentChangedEvent>(EquipmentChanged);
            Events.Unsubscribe<HitEvent>(Hit);
            Events.Unsubscribe<ShrineActivatedEvent>(Shrine);
            Events.Unsubscribe<VaultInteractionEvent>(VaultInteraction);
            Events.Unsubscribe<VaultLootEvent>(VaultLoot);
            Events.Unsubscribe<SpawnerEvent>(Spawner);
        }

        void OnDestroy()
        {
            Disconnect();
            if (World) World.Clear();
            if (Rig) Rig.SetInputEnabled(false);
            Time.timeScale = 1;
        }

        void OnApplicationQuit()
        {
            if (Current != null && !automated) Save();
        }

        void ShowTitle()
        {
            ClearArea();
            if (Rig)
            {
                Rig.gameObject.SetActive(false);
                Destroy(Rig.gameObject);
                Rig = null;
            }
            Current = null;
            Data.Hero = null;
            Data.Nodes.Clear();
            NewSession();
            SetState(GameState.Title);
            Time.timeScale = 1;
            titleCamera.gameObject.SetActive(true);
            World = WorldRuntime.Build(DungeonGenerator3D.Generate(ActId.Sanctuary, 1, 1), Events,
                new WorldHooks { Npc = BuildNpc });
            titleCamera.clearFlags = CameraClearFlags.SolidColor;
            titleCamera.backgroundColor = World.Background;
            Data.Camera = titleCamera;
            for (int i = 0; i < Data.Saves.Length; i++)
            {
                Data.Saves[i] = storage.Load(i);
                if (storage.LastError != null) UI.Notify($"Slot {i+1} could not be read. {storage.LastError}");
            }
            Sound.ApplyOptions(Data.Options);
        }

        public bool ReturnToTitle()
        {
            if (Current == null || UI.Panel == PanelId.VaultSummary || !Save()) return false;
            ShowTitle();
            return true;
        }

        public bool NewGame(int slot, Class heroClass, bool hardcore = false, int? seed = null)
        {
            if (State != GameState.Title || (uint)slot >= GameLimits.SaveSlots ||
                (uint)heroClass > (uint)Class.Shadowblade || storage.Load(slot) != null) return false;
            var data = new SaveData
            {
                SlotIndex = slot, Seed = seed ?? Guid.NewGuid().GetHashCode(), Options = Data.Options,
                Character = ProgressionService.Create(heroClass, heroClass switch
                {
                    Class.Vanguard => "Rowan", Class.Spellweaver => "Elara", _ => "Corvin"
                }, hardcore)
            };
            if (!storage.Save(data)) return StorageError();
            StartHero(data);
            return true;
        }

        public bool Continue(int slot)
        {
            if (State != GameState.Title) return false;
            var save = storage.Load(slot);
            if (!SaveManager.CanPlay(save)) return false;
            if (optionsChanged) save.Options = Data.Options;
            StartHero(save);
            return true;
        }

        public bool Delete(int slot)
        {
            if (State != GameState.Title || (uint)slot >= Data.Saves.Length) return false;
            if (!storage.Delete(slot)) return StorageError();
            Data.Saves[slot] = null;
            return true;
        }

        bool StorageError()
        {
            UI.Notify("Save error • " + storage.LastError);
            return false;
        }

        public bool Save()
        {
            if (Current == null) return false;
            if (memorialSaved) return true;
            if (!storage.Save(Current)) return StorageError();
            memorialSaved = Hero.Hardcore && Hero.IsDead;
            return true;
        }

        void StartHero(SaveData save)
        {
            ClearArea();
            titleCamera.gameObject.SetActive(false);
            NewSession();
            optionsChanged = memorialSaved = false;
            Current = Data.Saves[save.SlotIndex] = save;
            Data.Hero = save.Character;
            Data.Options = save.Options;
            InventoryService.ResolveHands(Hero);
            EnsureBounties();
            Sound.ApplyOptions(Data.Options);
            Data.Stash = storage.LoadStash();
            bool stashError = storage.LastError != null;
            items = new ItemGenerator(save.Seed);
            rolls = new DeterministicRng(save.Seed ^ 8351);
            Rig = new GameObject(Hero.Name).AddComponent<FirstPersonCameraRig>();
            Rig.transform.SetParent(transform, false);
            Rig.Initialize(Hero, ProgressionService.ResolveStats(Hero), Events, Data.Options, save.Seed);
            Data.Camera = Rig.Camera;
            Data.Camera.gameObject.AddComponent<AudioListener>();
            Data.Camera.clearFlags = CameraClearFlags.SolidColor;
            RefreshStats();
            // Campaign saves resume at the floor entrance. Consumed rifts are single expeditions.
            if (!Combat.IsAlive || Hero.Act == ActId.AstralRift || !Hero.Waypoints.Contains(Hero.Act))
                Enter(ActId.Sanctuary);
            else Enter(Hero.Act, Mathf.Clamp(Hero.Floor, 1, 2));
            RestoreSummary();
            if (stashError) UI.Notify("Shared stash could not be read. Transfers unavailable.");
        }

        void ClearArea()
        {
            ResetVault();
            if (Monsters) Monsters.Clear();
            if (World) World.Clear();
            if (Rig) Combat.ClearEffects();
            if (effects) effects.GetComponentInChildren<ParticleSystem>()?.Clear();
            World = null;
            Data.Layout = null;
            Data.Target = null;
            Data.Prompt = Data.Status = Data.AreaName = Data.Objective = null;
            Data.Markers.Clear();
            Data.Stock.Clear();
            Data.RiftProgress = Data.ExperienceFraction = 0;
            victory = false;
        }

        static void BuildNpc(Transform parent, string name) => ArticulatedModelBuilder.Npc(parent, name);

        static void BuildMonster(MonsterActor actor)
        {
            var model = ArticulatedModelBuilder.Monster(actor.transform, actor.Data, actor.Height);
            actor.BindAnimation(model.Attack, model.Flinch, model.Die);
        }

        void Enter(ActId act, int floor = 1, WaystoneData stone = null, DungeonLayoutData vault = null)
        {
            SetState(GameState.Loading);
            ClearArea();
            UI.Bind(Data, Actions, Events);
            Data.Layout = vault ?? DungeonGenerator3D.Generate(act, floor, Current.Seed, stone);
            Hero.Act = act;
            Hero.Floor = Layout.Floor;
            if (Layout.IsVault) BeginVault();
            if (act == ActId.Sanctuary)
            {
                Combat.RestoreFull();
                Data.Stock = items.VendorStock(Hero.Level);
            }
            Combat.RecoveryMultiplier = stone?.Modifiers.Contains(WaystoneModifier.ReducedRecovery) == true ? .5f : 1;
            Rig.Motor.Teleport(Layout.PlayerSpawn);
            Rig.SetLook(0, 0);
            Monsters.Initialize(Layout, Combat, Events, BuildMonster, Layout.IsVault ? Hero.Level : 0);
            World = WorldRuntime.Build(Layout, Events, new WorldHooks
            {
                Player = Rig.transform, Npc = BuildNpc, Spawn = spawn => Monsters.Spawn(spawn),
                Pickup = Pickup, Reward = Reward, Notify = UI.Notify,
                PatronCompleted = PatronCompleted, BrazierCompleted = BrazierCompleted
            });
            World.SetFilter(Hero.LootFilter);
            Data.Camera.backgroundColor = World.Background;
            Monsters.SpawnLayout();
            Physics.SyncTransforms();
            Data.AreaName = Layout.IsVault ? $"Vault  /  Level {Monsters.Level}" : act switch
            {
                ActId.Sanctuary => "Emberhold Sanctuary",
                ActId.SunkenCatacombs => "Sunken Catacombs  /  " + floor,
                ActId.FrostspireBastion => "Frostspire Bastion  /  " + floor,
                ActId.CinderforgeCaldera => "Cinderforge Caldera  /  " + floor,
                _ => "Astral Rift  /  Tier " + stone.Tier
            };
            Resume();
            RefreshHud();
        }

        public bool Travel(ActId act)
        {
            if ((!Playing && State != GameState.Paused) || !Combat.IsAlive || Layout.IsVault ||
                UI.Panel == PanelId.VaultSummary ||
                (uint)act >= (uint)ActId.AstralRift || act != ActId.Sanctuary && !Hero.Waypoints.Contains(act))
                return false;
            Enter(act);
            Save();
            return true;
        }

        public bool OpenRift(int index)
        {
            if (!AtDevice() || (uint)index >= Hero.Waystones.Count) return false;
            var stone = Hero.Waystones[index];
            Hero.Waystones.RemoveAt(index);
            Enter(ActId.AstralRift, 1, stone);
            Save();
            return true;
        }

        void ExitUsed(TravelRequestedEvent e)
        {
            if (!Playing || !Combat.IsAlive) return;
            if (e.Act == ActId.Sanctuary && victory) Travel(e.Act);
            else if (e.Act == Hero.Act && e.Floor == 2 && Hero.Floor == 1 && State == GameState.Dungeon)
            {
                Enter(e.Act, 2);
                Save();
            }
        }

        void Hit(HitEvent e)
        {
            if (Playing && ReferenceEquals(e.Target, Combat) && e.Result.Killed) Die();
        }

        void Die()
        {
            Hero.IsDead = true;
            Hero.Life = 0;
            if (run != null)
            {
                FinishVault(false);
                return;
            }
            Pause(GameState.Dead);
            Save();
        }

        public bool Respawn()
        {
            if (State != GameState.Dead || Hero.Hardcore) return false;
            Enter(ActId.Sanctuary);
            Save();
            return true;
        }

        public bool ContinueVictory()
        {
            if (State != GameState.Victory) return false;
            Resume();
            UI.Notify("Collect your spoils, then use the exit to return to Emberhold.");
            return true;
        }

        void SetState(GameState state)
        {
            var previous = State;
            Data.State = state;
            if (previous != state)
                Events.Publish(new StateChangedEvent { Previous = previous, Current = state });
        }

        void Pause(GameState state, PanelId panel = PanelId.None)
        {
            UI.OverlayMap = false;
            UI.Show(panel);
            Rig.SetInputEnabled(false);
            Combat.Paused = Monsters.Paused = World.Paused = true;
            Time.timeScale = 0;
            SetState(state);
        }

        void Resume()
        {
            UI.Show(PanelId.None);
            Time.timeScale = 1;
            Combat.Paused = Monsters.Paused = World.Paused = false;
            Rig.SetInputEnabled(!automated && !Input.GetMouseButton(0) && !Input.GetMouseButton(1));
            SetState(AreaState);
        }
    }
}

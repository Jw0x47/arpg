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
        HarvestDesign harvest;
        bool InHarvest => Layout?.IsHarvest == true;
        ItemGenerator items;
        DeterministicRng rolls;
        Camera titleCamera;
        VfxPoolDirector effects;
        bool automated, memorialSaved, optionsChanged;
        bool Playing => State is GameState.Sanctuary or GameState.Rift;
        GameState AreaState => Layout.IsVault ? GameState.Rift : GameState.Sanctuary;

        internal void Initialize(SaveManager saves, bool demo, HarvestDesign design = null)
        {
            catalogue = harvest = design;
            Data.ExpeditionName = design?.Name;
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
            titleCamera.clearFlags = CameraClearFlags.SolidColor;
            if (catalogue == null)
            {
                World = WorldRuntime.Build(DungeonGenerator3D.Generate(ActId.Sanctuary, 1, 1), Events,
                    new WorldHooks { Npc = BuildNpc });
                titleCamera.backgroundColor = World.Background;
            }
            else
            {
                World = null;
                titleCamera.backgroundColor = new Color(.035f, .055f, .086f);
            }
            Data.Camera = titleCamera;
            for (int i = 0; i < Data.Saves.Length; i++)
            {
                Data.Saves[i] = storage.Load(i);
                Data.SaveErrors[i] = Data.Saves[i] == null && storage.HasSlotFile(i) ? storage.LastError : null;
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

        public bool NewGame(int slot, string name = "Wayfarer", bool hardcore = false, int? seed = null)
        {
            if (State != GameState.Title || (uint)slot >= GameLimits.SaveSlots ||
                storage.HasSlotFile(slot)) return false;
            string cleanName = string.IsNullOrWhiteSpace(name) ? "Wayfarer" : name.Trim();
            if (cleanName.Length > 18) cleanName = cleanName[..18];
            var data = new SaveData
            {
                SlotIndex = slot, Seed = SaveData.NormalizeSeed(seed ?? Guid.NewGuid().GetHashCode()), Options = Data.Options,
                Character = ProgressionService.Create(cleanName, hardcore)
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
            Data.SaveErrors[slot] = null;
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
            if (departure != null)
            {
                departure.Options = Current.Options;
                return storage.Save(departure) || StorageError();
            }
            if (!storage.Save(Current)) return StorageError();
            memorialSaved = Current.Character.Hardcore && Current.Character.IsDead;
            return true;
        }

        void StartHero(SaveData save)
        {
            ClearArea();
            titleCamera.gameObject.SetActive(false);
            NewSession();
            optionsChanged = memorialSaved = false;
            Current = Data.Saves[save.SlotIndex] = save;
            save.Character?.EnsureArrays();
            Data.Hero = save.Character;
            Data.Options = save.Options;
            InventoryService.ResolveHands(Hero);
            RestoreKit();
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
            Enter();
            if (!InHarvest) RestoreSummary();
            if (stashError) UI.Notify("Shared stash could not be read. Transfers unavailable.");
        }

        void ClearArea()
        {
            Data.Away = false;
            departure = null;
            Data.Journal = null;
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
        }

        static void BuildNpc(Transform parent, string name) => ArticulatedModelBuilder.Npc(parent, name);

        static void BuildMonster(MonsterActor actor)
        {
            var model = ArticulatedModelBuilder.Monster(actor.transform, actor.Data, actor.Height);
            actor.BindAnimation(model.Attack, model.Flinch, model.Die);
        }

        void Enter(DungeonLayoutData vault = null)
        {
            SetState(GameState.Loading);
            ClearArea();
            UI.Bind(Data, Actions, Events);
            if (catalogue != null) PrepareDistrict();
            else Data.Layout = vault ?? DungeonGenerator3D.Generate(ActId.Sanctuary, 1, Current.Seed);
            Hero.Act = Layout.Act;
            Hero.Floor = Layout.Floor;
            if (Layout.IsVault) BeginVault();
            else
            {
                Combat.RestoreFull();
                Data.Stock = items.VendorStock(Hero.Level);
            }
            Rig.Motor.Teleport(Layout.PlayerSpawn);
            Rig.SetLook(0, 0);
            Monsters.Initialize(Layout, Combat, Events, BuildMonster, InHarvest ? 1 + (Hero.Level - 1) / 2 : Layout.IsVault ? Hero.Level : 0);
            var hooks = new WorldHooks
            {
                Player = Rig.transform, Npc = BuildNpc, Spawn = spawn => Monsters.Spawn(spawn),
                Pickup = Pickup, CanAutoPickup = () => (Running || InHarvest && Playing) && Hero.Inventory.Count < InventoryService.Capacity(Hero),
                PickupRadius = () => Mathf.Clamp(GameLimits.BasePickupRadius + Data.Stats.PickupRadius, .5f, 12f),
                SourceOpened = SourceOpened, Notify = UI.Notify,
                LivingGuard = GuardAlive, ToolTier = () => Hero.SalvageTier,
                CollectResource = CollectDistrictResource, RollEquipment = DistrictEquipment,
                PatronCompleted = PatronCompleted, BrazierCompleted = BrazierCompleted
            };
            World = InHarvest
                ? WorldRuntime.BuildHarvest(harvest, Layout, Events, hooks, reward =>
                    items.Generate(Hero.Level, reward ? Rarity.Rare : Rarity.Magic))
                : WorldRuntime.Build(Layout, Events, hooks);
            if (InHarvest) InstallMarket();
            World.SetFilter(Hero.LootFilter);
            Data.Camera.backgroundColor = World.Background;
            Monsters.SpawnLayout();
            Physics.SyncTransforms();
            Data.AreaName = InHarvest ? harvest.Name : Layout.IsVault ? $"{ThemeDisplayName(Layout.Theme)}  •  Lv {Monsters.Level}" : "Emberhold Sanctuary";
            Resume();
            RefreshHud();
        }

        public bool Travel(ActId act)
        {
            if (InHarvest || act != ActId.Sanctuary || (!Playing && State != GameState.Paused) ||
                !Combat.IsAlive || Layout.IsVault || UI.Panel == PanelId.VaultSummary) return false;
            Enter();
            Save();
            return true;
        }

        public bool OpenRift(int index) => false;

        void Hit(HitEvent e)
        {
            TrainDistrictHit(e);
            if (Playing && ReferenceEquals(e.Target, Combat) && e.Result.Killed) Die();
        }

        void Die()
        {
            if (InHarvest) { FailDistrict(false); return; }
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
            if (InHarvest) { RestartDistrict(Current); return true; }
            Enter();
            Save();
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

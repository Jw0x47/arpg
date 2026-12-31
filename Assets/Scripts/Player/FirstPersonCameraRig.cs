using Ashenfall.Core;
using Ashenfall.Combat;
using UnityEngine;

namespace Ashenfall.Player
{
    [DefaultExecutionOrder(-50)]
    public sealed class FirstPersonCameraRig : MonoBehaviour
    {
        public CombatEngine Combat { get; private set; }
        public FirstPersonMotor Motor { get; private set; }
        public FirstPersonViewModelRig View { get; private set; }
        public Camera Camera { get; private set; }
        public OptionsData Options { get; set; }
        public bool InputEnabled { get; private set; }
        public float Pitch { get; private set; }
        public float Trauma { get; private set; }
        public float BowDraw { get; private set; }
        public float HunterSeconds { get; private set; }
        bool hunterEnabled;
        public bool HunterEnabled
        {
            get => hunterEnabled;
            set
            {
                hunterEnabled = value;
                if (!value) HunterSeconds = 0;
            }
        }

        bool CanUseHunter => HunterEnabled && Combat && Combat.IsAlive && !Combat.Paused && !Combat.Frozen;

        public bool TryHunterPulse()
        {
            if (!CanUseHunter) return false;
            HunterSeconds = GameLimits.HunterPulseSeconds;
            bus.Publish(new HunterPulseEvent
            {
                Origin = transform.position, Filter = Combat.Hero.HunterFilter, Duration = HunterSeconds
            });
            return true;
        }

        public bool CycleHunterFilter()
        {
            if (!CanUseHunter) return false;
            var filter = Combat.Hero.HunterFilter;
            Combat.Hero.HunterFilter = filter >= HunterFilter.Spawners ? HunterFilter.All : filter + 1;
            return true;
        }

        static readonly (KeyCode key, SkillSlot slot)[] Abilities =
        {
            (KeyCode.Q, SkillSlot.Q), (KeyCode.E, SkillSlot.E), (KeyCode.F, SkillSlot.F)
        };
        IGameEventBus bus;
        float yaw, roll, stopUntil, resumeScale, bob;

        public void Initialize(CharacterState hero, StatBlock resolved, IGameEventBus events, OptionsData options, int seed = 1)
        {
            Options = options ?? new OptionsData();
            bus = events;
            Combat = gameObject.AddComponent<CombatEngine>();
            Combat.Initialize(hero, resolved, events, seed);
            Motor = gameObject.AddComponent<FirstPersonMotor>();
            Camera = new GameObject("Eyes").AddComponent<Camera>();
            Camera.transform.SetParent(transform, false);
            Motor.Initialize(Combat, Camera.transform);
            Camera.transform.localPosition = Vector3.up * 1.62f;
            Camera.tag = "MainCamera";
            Camera.nearClipPlane = .045f;
            Camera.farClipPlane = 250;
            Camera.fieldOfView = Mathf.Clamp(Options.FieldOfView, 75, 110);
            View = Camera.gameObject.AddComponent<FirstPersonViewModelRig>();
            View.Initialize(Camera, Combat);
            SetLook(transform.eulerAngles.y, 0);
            bus.Subscribe<HitEvent>(OnHit);
            SetInputEnabled(true);
        }

        public void SetInputEnabled(bool enabled)
        {
            InputEnabled = enabled;
            if (!enabled)
            {
                Combat?.SetBlocking(false);
                BowDraw = 0;
                Resume();
            }
            if (!Application.isPlaying || Application.isBatchMode) return;
            Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !enabled;
        }

        void OnDisable()
        {
            if (InputEnabled) SetInputEnabled(false);
            Resume();
        }

        void OnDestroy() => bus?.Unsubscribe<HitEvent>(OnHit);

        public void SetLook(float yaw, float pitch)
        {
            this.yaw = yaw;
            Pitch = Mathf.Clamp(pitch, -86, 86);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            Camera.transform.localRotation = Quaternion.Euler(Pitch, 0, 0);
        }

        public void Shake(Vector3 direction, float strength)
        {
            Trauma = Mathf.Clamp01(Trauma + strength);
            roll = Vector3.Dot(transform.right, direction.normalized);
        }

        void OnHit(HitEvent e)
        {
            if (ReferenceEquals(e.Target, Combat))
            {
                float impact = e.Result.DamageDealt + e.Result.Absorbed;
                if (impact > 0)
                {
                    float kick = Mathf.Clamp(.42f + impact / Combat.MaxLife, .42f, .92f);
                    Trauma = Mathf.Max(Trauma, kick);
                    roll = Mathf.Sign(Vector3.Dot(transform.right, e.Hit.Direction));
                }
                else if (e.Result.Parried) Shake(e.Hit.Direction, .22f);
            }
            if (e.Hit.Source != gameObject || e.Result.DamageDealt <= 0 ||
                (e.Hit.Flags & (HitFlags.Melee | HitFlags.Critical | HitFlags.LegendaryProc)) !=
                (HitFlags.Melee | HitFlags.Critical)) return;
            Shake(-transform.forward, .46f);
            if (!Application.isPlaying || !InputEnabled || Time.timeScale <= 0 || stopUntil > 0) return;
            resumeScale = Time.timeScale;
            // A distinct near-zero value lets an external pause take ownership of zero.
            Time.timeScale = .0001f;
            stopUntil = Time.unscaledTime + .035f;
        }

        void Resume()
        {
            if (stopUntil > 0 && Time.timeScale == .0001f) Time.timeScale = resumeScale;
            stopUntil = 0;
        }

        void Update()
        {
            if (stopUntil > 0 && Time.unscaledTime >= stopUntil) Resume();
            if (!Combat || !Combat.IsAlive || Combat.Paused || Time.deltaTime <= 0) return;
            HunterSeconds = Mathf.Max(0, HunterSeconds - Time.deltaTime);
            bool input = InputEnabled && stopUntil == 0;
            var axes = Vector2.zero;
            if (input)
            {
                float k = Options.MouseSensitivity;
                SetLook(yaw + Input.GetAxisRaw("Mouse X") * k,
                    Pitch + Input.GetAxisRaw("Mouse Y") * k * (Options.InvertY ? 1 : -1));
                axes.x = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
                axes.y = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
                if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Alpha1))
                    Combat.UseFlask(FlaskId.Crimson);
                Combat.SetBlocking(Input.GetKey(KeyCode.Mouse1) || Input.GetKey(KeyCode.C));
                if (Input.GetKeyDown(KeyCode.H))
                {
                    if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) CycleHunterFilter();
                    else TryHunterPulse();
                }
            }
            Motor.Step(axes, input && Input.GetKey(KeyCode.LeftShift), input && Input.GetKeyDown(KeyCode.Space),
                input && (Input.GetKeyDown(KeyCode.LeftAlt) || Input.GetKeyDown(KeyCode.V)), Time.deltaTime);
            if (input) ReadSkills();
        }

        void ReadSkills()
        {
            var eye = Camera.transform;
            if (Combat.MainHand != WeaponType.Bow || Combat.Frozen || Combat.Traveling) BowDraw = 0;
            else if (Input.GetKey(KeyCode.Mouse1) || Input.GetKey(KeyCode.C))
            {
                BowDraw = Mathf.MoveTowards(BowDraw, 1, Time.deltaTime * 2.8f);
                return;
            }
            else if (BowDraw > 0)
            {
                Combat.TryPowerShot(eye.position, eye.forward, BowDraw);
                BowDraw = 0;
                return;
            }
            foreach (var (key, slot) in Abilities)
                if (Input.GetKey(key) && Combat.TryCast(slot, eye.position, eye.forward)) return;
            if (Input.GetKey(KeyCode.Mouse0)) Combat.TryCast(SkillSlot.LMB, eye.position, eye.forward);
        }

        void LateUpdate()
        {
            if (!Camera || !Combat) return;
            float dt = Time.deltaTime;
            Trauma = Mathf.Max(0, Trauma - dt * 1.85f);
            float intensity = Trauma * Trauma;
            float clock = Time.time * 50;
            float target = Mathf.Clamp(Options.FieldOfView, 75, 110) + (Motor.Dashing ? 13 : Motor.Sprinting ? 5 : 0) - BowDraw * 19;
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, target, dt * 13);
            bob = Mathf.Lerp(bob, Options.HeadBob && Motor.Grounded ? Mathf.Clamp01(Motor.Speed / 6) : 0, dt * 10);
            Camera.transform.localPosition = new Vector3(.022f * bob * Mathf.Cos(Motor.Stride),
                1.62f + Motor.StepOffset + .035f * bob * Mathf.Sin(2 * Motor.Stride), 0);
            Camera.transform.localRotation = Quaternion.Euler(Pitch + intensity * 4 * Mathf.Sin(clock),
                intensity * 3 * Mathf.Cos(1.33f * clock), roll * intensity * 11);
            View.Animate(dt, Motor.Stride, bob, BowDraw);
        }
    }
}

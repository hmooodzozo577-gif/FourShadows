using FourShadows.Audio;
using FourShadows.Cameras;
using FourShadows.Core;
using FourShadows.Data;
using FourShadows.Level;
using FourShadows.UI;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Bosses
{
    // Boss Arena mode (D12, brief 7.3). The boss waits at G. Crossing X closes the entrance gate, locks the
    // camera to the arena, shows the boss bar and switches to the boss music. On defeat: slow motion, both
    // gates open, the camera is released and F becomes reachable. After a Life-Swap (D2) the arena opens
    // again for the next ninja, who returns from C3; the boss keeps his HP and phase.
    public class BossArena : MonoBehaviour
    {
        public string bossId = "boss_finest_ninja";
        public Vector2 spawnPoint;
        public Rect arenaRect;
        public float floorY = 4f;
        public string entranceGateId = "arena_in";
        public string exitGateId = "arena_out";

        public static BossArena Instance { get; private set; }
        public BossBrain Boss { get; private set; }
        public bool Active { get; private set; }
        public bool BossDefeated { get; private set; }
        public event System.Action Started, Cleared;

        Gate entrance, exit;
        BossArenaTrigger trigger;
        bool introShown;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            foreach (var g in FindObjectsByType<Gate>(FindObjectsSortMode.None))
            {
                if (g.id == entranceGateId) entrance = g;
                if (g.id == exitGateId) exit = g;
            }
            trigger = FindFirstObjectByType<BossArenaTrigger>();
            var spec = Specs.Db.Boss(bossId);
            Boss = BossBrain.Create(spec, spawnPoint, arenaRect, floorY, transform);
            Boss.Health.Damaged += (_, __) => { if (Hud.Instance != null) Hud.Instance.SetBossHealth(Boss.Health.Fraction); };
            Boss.PhaseChanged += OnPhase;
            Boss.Defeated += OnDefeated;
            var dir = LevelDirector.Instance;
            if (dir != null)
            {
                dir.BossArenaEntered += Begin;
                dir.LifeSwapReset += OnLifeSwap;
            }
        }

        public void Begin()
        {
            if (Active || BossDefeated) return;
            Active = true;
            if (entrance != null) entrance.Close();
            if (CameraRig.Instance != null) CameraRig.Instance.LockToArena(arenaRect);
            var hud = Hud.Instance;
            if (hud != null)
            {
                hud.ShowBoss(Boss.Spec.displayName);
                hud.SetBossHealth(Boss.Health.Fraction);
                if (!introShown) hud.ShowBanner(Loc.T(Boss.Spec.displayName).ToUpperInvariant(), "Boss of the Bamboo Forest", Palette.Gold, 2.2f);
            }
            if (!introShown) Sfx.Play("sfx_boss_intro_gong", Boss.transform.position);
            introShown = true;
            PlayBossMusic(false);
            Boss.Engage();
            Debug.Log($"[Arena] fight starts: boss at {Boss.Health.current:0} HP, phase {Boss.Phase + 1}");
            Started?.Invoke();
        }

        // The bar follows the HP every frame of the fight: a hit that crosses a phase boundary is clamped
        // inside the boss's own Damaged handler, after the bar may already have read the unclamped value.
        void LateUpdate()
        {
            if (Active && Boss != null && Hud.Instance != null) Hud.Instance.SetBossHealth(Boss.Health.Fraction);
        }

        // B9: one intensity for phases 1-2, a higher one for phases 3-4; the switch keeps the bar position.
        void PlayBossMusic(bool keepPosition)
        {
            var dir = LevelDirector.Instance;
            if (dir == null || string.IsNullOrEmpty(dir.bossMusic)) return;
            AudioManager.PlayMusic(dir.bossMusic + (Boss.Phase >= 2 ? "_phase34" : "_phase12"), keepPosition);
        }

        void OnPhase(int phase)
        {
            if (phase == 2) PlayBossMusic(true);
            if (Hud.Instance != null)
                Hud.Instance.ShowBanner(Loc.F("PHASE {0}", phase + 1), Boss.Spec.phases[phase].favours switch
                {
                    "sword" => "Duel: punish the recoveries",
                    "smoke" => "Kunai storms and teleports",
                    "guns" => "He fights from the ledges",
                    "giant" => "Heavy charges: watch for the gold glint",
                    _ => "",
                }, Palette.Gold, 1.4f);
        }

        // D2: the next ninja comes back from C3; the boss waits with his HP and phase.
        void OnLifeSwap()
        {
            if (!Active || BossDefeated) return;
            Active = false;
            Boss.Disengage();
            if (entrance != null) entrance.Open();
            if (CameraRig.Instance != null) CameraRig.Instance.Unlock();
            if (Hud.Instance != null) Hud.Instance.HideBoss();
            if (trigger != null) trigger.ResetTrigger();
            var dir = LevelDirector.Instance;
            if (dir != null && !string.IsNullOrEmpty(dir.music)) AudioManager.PlayMusic(dir.music);
            Debug.Log($"[Arena] Life-Swap: the boss waits with {Boss.Health.current:0} HP in phase {Boss.Phase + 1}");
        }

        void OnDefeated(BossBrain b)
        {
            BossDefeated = true;
            Active = false;
            TimeController.SlowMotion(0.25f, 1.5f);
            AudioManager.StopMusic();
            AudioManager.PlaySting("mus_sting_boss_defeated");
            if (Hud.Instance != null)
            {
                Hud.Instance.SetBossHealth(0f);
                Hud.Instance.ShowBanner("BOSS DEFEATED", "The way through the forest is open", Palette.Gold, 3f);
            }
            StartCoroutine(OpenUp());
            Cleared?.Invoke();
        }

        System.Collections.IEnumerator OpenUp()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            if (exit != null) exit.Open();
            if (entrance != null) entrance.Open();
            if (CameraRig.Instance != null) CameraRig.Instance.Unlock();
            yield return new WaitForSecondsRealtime(1.5f);
            if (Hud.Instance != null) Hud.Instance.HideBoss();
            var dir = LevelDirector.Instance;
            if (dir != null && !string.IsNullOrEmpty(dir.music)) AudioManager.PlayMusic(dir.music);
        }
    }
}

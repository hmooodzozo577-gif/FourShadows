using System;
using System.Collections;
using System.Collections.Generic;
using FourShadows.Audio;
using FourShadows.Core;
using FourShadows.Data;
using FourShadows.Level;
using FourShadows.Player;
using FourShadows.VFX;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourShadows.Ninja
{
    // The global mechanic (D1, D2). At every level attempt the squad order is shuffled with a seeded random
    // order, and the seed is logged; QA can force a seed (-qa-seed) or an order (-qa-order). One ninja is
    // active at a time. When it falls: slow motion (0.25 for 0.8 s of real time), the banner
    // "FALLEN: name / NEXT: name", the next ninja at the last lit checkpoint with full HP and 1.5 s of
    // invulnerability, and every non-boss enemy back to its spawn state; a boss keeps its HP and phase.
    // When all four have fallen: MISSION FAILED, and the level restarts with the full squad, reshuffled.
    public class SquadManager : MonoBehaviour
    {
        public static SquadManager Instance { get; private set; }
        public static NinjaActor Active => Instance != null ? Instance.active : null;

        // Carried across a MISSION FAILED reload of the same scene, so the next attempt reshuffles.
        static int attempt;
        static string attemptScene;

        public int Seed { get; private set; }
        public int Attempt => attempt;
        public IReadOnlyList<string> Order => order;
        public IReadOnlyCollection<string> Fallen => fallen;
        public bool Swapping { get; private set; }
        public bool MissionFailed { get; private set; }
        public int SwapCount { get; private set; }

        public event Action<NinjaActor> ActiveChanged;
        public event Action<string, string> NinjaFell;     // fallen id, next id (null when none is left)
        public event Action MissionFailedStarted;

        readonly Dictionary<string, NinjaActor> actors = new Dictionary<string, NinjaActor>();
        readonly HashSet<string> fallen = new HashSet<string>();
        List<string> order = new List<string>();
        NinjaActor active;
        int activeIndex = -1;

        public static string DisplayName(string id) => Balance.Values.Ninja(id)?.displayName ?? id;

        void Awake()
        {
            Instance = this;
            string scene = gameObject.scene.name;
            if (attemptScene != scene) { attemptScene = scene; attempt = 0; }
            attempt++;
            SquadState.Provider = () => active != null ? (Vector2?)active.transform.position : null;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            InputHub.EnsureExists();
            var qaSeed = QaArgs.Seed;
            Seed = qaSeed.HasValue ? qaSeed.Value + (attempt - 1) : Environment.TickCount & 0x7FFFFFFF;
            var forced = QaArgs.Order;
            order = forced != null ? SquadOrder.FromForced(forced) : SquadOrder.Shuffle(Seed);
            Debug.Log($"[Squad] attempt {attempt} seed {Seed} order {string.Join(",", order)}{(forced != null ? " (forced by -qa-order)" : "")}");
            if (LevelDirector.Instance != null) LevelDirector.Instance.SeedRandom(Seed);

            foreach (var id in SquadOrder.Ninjas)
            {
                var a = NinjaActor.Create(id, transform);
                a.Died += OnNinjaDied;
                if (QaArgs.God) a.Health.godMode = true;
                actors[id] = a;
            }
            activeIndex = 0;
            Activate(order[0], SpawnPoint(), 0f, false);
        }

        public NinjaActor Get(string id) => actors.TryGetValue(id, out var a) ? a : null;

        Vector2 SpawnPoint() => LevelDirector.Instance != null ? LevelDirector.Instance.RespawnPoint : (Vector2)transform.position;

        void Activate(string id, Vector2 at, float invulnerable, bool announce)
        {
            foreach (var pair in actors) if (pair.Key != id) pair.Value.gameObject.SetActive(false);
            active = actors[id];
            active.Spawn(at, invulnerable);
            if (announce)
            {
                Vfx.Play("vfx_swap_burst", at + Vector2.up * 0.8f, 1, Palette.ForNinja(id));
                Sfx.Play("sfx_player_swap", at);
            }
            ActiveChanged?.Invoke(active);
        }

        void OnNinjaDied(NinjaActor who)
        {
            if (who != active || Swapping) return;
            fallen.Add(who.Id);
            string next = null;
            for (int i = activeIndex + 1; i < order.Count; i++)
                if (!fallen.Contains(order[i])) { next = order[i]; activeIndex = i; break; }
            Debug.Log($"[Squad] {who.Id} fell; next {next ?? "none"}");
            NinjaFell?.Invoke(who.Id, next);
            StartCoroutine(next != null ? SwapTo(next) : FailMission());
        }

        IEnumerator SwapTo(string next)
        {
            Swapping = true;
            var ls = Balance.Values.lifeSwap;
            TimeController.SlowMotion(ls.slowMotionTimeScale, ls.slowMotionRealSeconds);
            AudioManager.Duck(ls.slowMotionRealSeconds + 0.6f);
            yield return new WaitForSecondsRealtime(ls.slowMotionRealSeconds);
            if (LevelDirector.Instance != null) LevelDirector.Instance.ResetForLifeSwap();
            SwapCount++;
            Activate(next, SpawnPoint(), ls.nextNinjaInvulnerableSeconds, true);
            Swapping = false;
        }

        IEnumerator FailMission()
        {
            Swapping = true;
            MissionFailed = true;
            var ls = Balance.Values.lifeSwap;
            TimeController.SlowMotion(ls.slowMotionTimeScale, ls.slowMotionRealSeconds);
            AudioManager.StopMusic();
            AudioManager.PlaySting("mus_sting_mission_failed");
            MissionFailedStarted?.Invoke();
            Debug.Log($"[Squad] MISSION FAILED on attempt {attempt}; restarting with a reshuffled squad");
            yield return new WaitForSecondsRealtime(ls.missionFailedRealSeconds);
            if (!AutoRestart) yield break;
            SceneManager.LoadScene(gameObject.scene.name);
        }

        // Tests turn the reload off to inspect the failed state.
        public static bool AutoRestart = true;

        // Restart Level from the pause menu: a new attempt, reshuffled.
        public static void RestartLevel()
        {
            TimeController.ResetAll();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        // A new level starts with the whole squad and a fresh attempt count.
        public static void ResetAttempts() { attempt = 0; attemptScene = null; }
    }
}

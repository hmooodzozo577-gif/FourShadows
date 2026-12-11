using System;
using System.Collections.Generic;
using System.Linq;
using FourShadows.Audio;
using FourShadows.Core;
using UnityEngine;

namespace FourShadows.Level
{
    // Runs one level scene (mode 1, Platform & Combat): the player start, the three checkpoints (D9),
    // the respawn point, the level's hazards and enemies for the Life-Swap reset (D2), music and ambience,
    // and the boss arena and finish triggers. LevelBuilder places every object; this finds them at Awake.
    public class LevelDirector : MonoBehaviour
    {
        public static LevelDirector Instance { get; private set; }

        public string levelId;
        public string levelName;
        public string music, bossMusic, ambience;
        public Vector2 playerStart;
        public float killY = -6f;
        public Vector2 cameraMin, cameraMax;
        public bool hasCameraBounds;
        public Rect arenaRect;          // world units; zero size when the level has no boss arena
        public string bossId;
        // B8 ambient loops on the level camera: falling leaves above the view, fireflies and dust motes in it.
        public string[] ambientVfx = { "vfx_amb_leaves", "vfx_amb_fireflies", "vfx_amb_dust_motes" };

        public System.Random Rng { get; private set; } = new System.Random(1);
        public Transform DropParent { get; private set; }
        public Checkpoint[] Checkpoints { get; private set; } = Array.Empty<Checkpoint>();
        public Checkpoint LastLit { get; private set; }
        public Vector2 RespawnPoint => LastLit != null ? LastLit.RespawnPoint : playerStart;
        public bool Finished { get; private set; }
        public float StartedAt { get; private set; }

        public event Action<Checkpoint> CheckpointLit;
        public event Action BossArenaEntered;
        public event Action LevelFinished;
        public event Action LifeSwapReset;   // after enemies reset; the boss arena re-opens (D2)

        readonly List<Enemies.EnemyBrain> enemies = new List<Enemies.EnemyBrain>();

        void Awake()
        {
            Instance = this;
            LevelBounds.KillY = killY;
            LevelBounds.HasCamera = hasCameraBounds;
            LevelBounds.CameraMin = cameraMin;
            LevelBounds.CameraMax = cameraMax;
            DropParent = new GameObject("Drops").transform;
            VFX.Vfx.Preload();

            Checkpoints = FindObjectsByType<Checkpoint>(FindObjectsSortMode.None).OrderBy(c => c.transform.position.x).ToArray();
            for (int i = 0; i < Checkpoints.Length; i++)
            {
                Checkpoints[i].index = i + 1;
                Checkpoints[i].Activated += OnCheckpoint;
            }
            foreach (var t in FindObjectsByType<BossArenaTrigger>(FindObjectsSortMode.None)) t.Entered += () => BossArenaEntered?.Invoke();
            foreach (var f in FindObjectsByType<LevelFinish>(FindObjectsSortMode.None)) f.Reached += Finish;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            StartedAt = Time.time;
            enemies.Clear();
            enemies.AddRange(FindObjectsByType<Enemies.EnemyBrain>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            if (!string.IsNullOrEmpty(music)) AudioManager.PlayMusic(music);
            if (!string.IsNullOrEmpty(ambience)) AudioManager.PlayAmbience(ambience);
            StartAmbientVfx();
        }

        void StartAmbientVfx()
        {
            var cam = Camera.main;
            if (cam == null || ambientVfx == null) return;
            foreach (var id in ambientVfx)
            {
                // z 10 puts the effect on the level plane (the camera sits at z -10).
                var local = id == "vfx_amb_leaves" ? new Vector3(0f, cam.orthographicSize + 1.5f, 10f) : new Vector3(0f, 0f, 10f);
                VFX.Vfx.Attach(id, cam.transform, local);
            }
        }

        // B9 stems: the combat stem fades in while an enemy within 16 units is chasing or attacking.
        void Update()
        {
            var a = Ninja.SquadManager.Active;
            bool fight = false;
            if (a != null && !a.IsDead)
            {
                Vector2 p = a.transform.position;
                foreach (var e in enemies)
                {
                    if (e == null || !e.isActiveAndEnabled) continue;
                    var s = e.State;
                    if (s != FourShadows.Enemies.EnemyState.Chase && s != FourShadows.Enemies.EnemyState.Windup && s != FourShadows.Enemies.EnemyState.Attack && s != FourShadows.Enemies.EnemyState.Recover) continue;
                    if (((Vector2)e.transform.position - p).sqrMagnitude < 16f * 16f) { fight = true; break; }
                }
            }
            AudioManager.SetCombat(fight);
        }

        // The squad seed also drives enemy drops, so a QA run with a fixed seed is reproducible.
        public void SeedRandom(int seed) => Rng = new System.Random(seed ^ 0x5F3759DF);

        void OnCheckpoint(Checkpoint c)
        {
            LastLit = c;
            Debug.Log($"[Level] Checkpoint C{c.index} lit at x={c.transform.position.x:0.0}");
            CheckpointLit?.Invoke(c);
        }

        // D2: every non-boss enemy returns to its spawn state; hazards return to their start too.
        public void ResetForLifeSwap()
        {
            foreach (var e in enemies) if (e != null) e.ResetToSpawn();
            foreach (var b in FindObjectsByType<BreakableBridge>(FindObjectsSortMode.None)) b.Restore();
            foreach (var p in FindObjectsByType<Combat.Projectile>(FindObjectsSortMode.None)) Destroy(p.gameObject);
            foreach (var g in FindObjectsByType<Ninja.Grenade>(FindObjectsSortMode.None)) Destroy(g.gameObject);
            LifeSwapReset?.Invoke();
        }

        public IReadOnlyList<Enemies.EnemyBrain> Enemies => enemies;

        void Finish()
        {
            if (Finished) return;
            Finished = true;
            Debug.Log($"[Level] {levelId} finished after {Time.time - StartedAt:0.0} s of game time");
            LevelFinished?.Invoke();
        }
    }
}

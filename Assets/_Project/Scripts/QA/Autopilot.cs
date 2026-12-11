using System.Linq;
using FourShadows.Bosses;
using FourShadows.Core;
using FourShadows.Enemies;
using FourShadows.Level;
using FourShadows.Ninja;
using FourShadows.Player;
using UnityEngine;

namespace FourShadows.QA
{
    // A simple bot for the QA run (brief 9): it plays the active ninja through a level with a ScriptedInput.
    // It runs right, jumps at walls, gaps and spikes, waits for and rides moving platforms, attacks enemies
    // in range and fights the boss in the arena. It never teleports the ninja except as a logged "assist"
    // when it has made no progress for 8 s, and the QA summary reports how many assists were needed.
    public class Autopilot : MonoBehaviour
    {
        public ScriptedInput Input;
        public int Assists { get; private set; }
        public bool Enabled = true;
        public float MaxX { get; private set; }

        float progressAt, progressX, nextAttack, jumpHeldUntil, nextTrace;
        MovingPlatform[] platforms = new MovingPlatform[0];
        string lastScene;

        void Update()
        {
            var a = SquadManager.Active;
            if (!Enabled || Input == null || a == null || a.IsDead || !a.gameObject.activeInHierarchy || TimeController.Paused) { if (Input != null) Input.Held = default; return; }
            string scene = gameObject.scene.name + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (scene != lastScene) { lastScene = scene; platforms = FindObjectsByType<MovingPlatform>(FindObjectsSortMode.None); progressAt = Time.time; progressX = a.transform.position.x; }

            var c = a.Controller;
            Vector2 p = a.transform.position;
            MaxX = Mathf.Max(MaxX, p.x);
            var f = new InputFrame { moveX = 1f };

            // ---- boss arena ----
            var arena = BossArena.Instance;
            if (arena != null && arena.Active && arena.Boss != null && arena.Boss.State != BossState.Dead)
            {
                f = Fight(a, arena.Boss.transform.position, arena.Boss.State == BossState.Windup || arena.Boss.State == BossState.Active, 1.3f);
                progressAt = Time.time;
                Input.Held = f;
                return;
            }

            // ---- enemies ahead ----
            var dir = LevelDirector.Instance;
            if (dir != null)
            {
                float reach = Reach(a.Id);
                var enemy = dir.Enemies.Where(e => e != null && e.isActiveAndEnabled && e.State != EnemyState.Dead)
                    .OrderBy(e => Mathf.Abs(e.transform.position.x - p.x)).FirstOrDefault();
                if (enemy != null)
                {
                    Vector2 e = enemy.transform.position;
                    float dx = e.x - p.x;
                    // Only enemies on the same level: an enemy on a step one tile above or below is out of line for
                    // the Smoke's and the Guns' straight shots, and the bot used to stand and fire under it until
                    // the run timed out. Off-level enemies are left to the terrain logic, which climbs the step.
                    if (Mathf.Abs(dx) < reach + 0.4f && Mathf.Abs(e.y - p.y) < 0.5f && (dx > -0.5f || Mathf.Abs(dx) < 1.2f))
                    {
                        Trace($"fight {enemy.name} at ({e.x:0.0}, {e.y:0.0}) state {enemy.State} hp {enemy.Health.current:0}", p);
                        f = Fight(a, e, false, reach);
                        progressAt = Time.time;
                        Input.Held = f;
                        return;
                    }
                }
            }

            // ---- moving platforms (raft) ----
            foreach (var mp in platforms)
            {
                if (mp == null) continue;
                float startX = mp.origin.x - 1.5f;
                float endX = mp.origin.x + 1.5f + mp.points.Max(q => q.x);
                if (p.x < startX - 2.5f || p.x > endX + 1.5f) continue;
                float px = mp.transform.position.x;
                bool onRaft = c.Grounded && Mathf.Abs(p.x - px) < 1.6f && p.y > mp.transform.position.y - 0.3f && p.y < mp.transform.position.y + 0.6f;
                if (onRaft)
                {
                    // ride to the far end, then step off
                    f.moveX = px > endX - 2.0f ? 1f : (p.x < px - 0.3f ? 0.5f : 0f);
                    if (px > endX - 2.0f && p.x > px + 0.6f) { f.jumpPressed = true; Input.PressJump(); jumpHeldUntil = Time.time + 0.3f; }
                }
                else if (p.x < startX + 0.2f)
                {
                    // wait at the edge until the raft is here
                    bool here = Mathf.Abs(px - (startX + 1.6f)) < 0.7f;
                    f.moveX = here ? 1f : (p.x < startX - 0.9f ? 0.6f : 0f);
                }
                Trace($"platform {mp.name} at x {px:0.0}, start {startX:0.0}, end {endX:0.0}, on {onRaft}", p);
                progressAt = Time.time;
                f.jumpHeld = Time.time < jumpHeldUntil;
                Input.Held = f;
                return;
            }

            // ---- terrain: walls, gaps, spikes ----
            if (c.Grounded)
            {
                bool wall = Physics2D.Raycast(p + new Vector2(0f, 0.4f), Vector2.right, 1.1f, Layers.Solid)
                            || Physics2D.Raycast(p + new Vector2(0f, 1.2f), Vector2.right, 1.1f, Layers.Solid);
                // A pit: no ground within 4 u below a point just ahead of the body's centre. Jumping this late,
                // while the back foot is still on the edge, gives the slow Armored Giant the full length of
                // its jump (about 3.2 u at 5 u/s); probing 1 u ahead made it take off too early for a 3-tile pit.
                bool gap = !Physics2D.Raycast(p + new Vector2(0.2f, 0.3f), Vector2.down, 4f, Layers.Walkable);
                bool spikes = Physics2D.OverlapBox(p + new Vector2(1.6f, 0.3f), new Vector2(1.4f, 0.5f), 0f, Layers.Mask(Layers.Hazard)) != null;
                if (wall || gap || spikes)
                {
                    Input.PressJump();
                    jumpHeldUntil = Time.time + 0.45f;
                }
            }
            f.jumpHeld = Time.time < jumpHeldUntil;

            // ---- stuck: logged assist ----
            if (p.x > progressX + 0.6f) { progressX = p.x; progressAt = Time.time; }
            else if (Time.time - progressAt > 8f)
            {
                Assists++;
                var to = new Vector2(p.x + 3f, p.y + 3f);
                Debug.Log($"[QA] autopilot assist #{Assists}: no progress for 8 s at ({p.x:0.0}, {p.y:0.0}); moved to ({to.x:0.0}, {to.y:0.0})");
                c.Teleport(to);
                progressAt = Time.time;
                progressX = to.x;
            }
            Input.Held = f;
        }

        // Every 10 s the QA log says what the bot is doing, so a run that stalls can be read afterwards.
        void Trace(string what, Vector2 p)
        {
            if (Time.time < nextTrace) return;
            nextTrace = Time.time + 10f;
            Debug.Log($"[QA] autopilot at ({p.x:0.0}, {p.y:0.0}): {what}");
        }

        static float Reach(string id) => id switch
        {
            "smoke" => 6f,
            "guns" => 7f,
            "giant" => 1.9f,
            _ => 1.5f,
        };

        InputFrame Fight(NinjaActor a, Vector2 target, bool dangerous, float reachOverride)
        {
            var f = new InputFrame();
            Vector2 p = a.transform.position;
            float dx = target.x - p.x;
            float reach = Mathf.Max(Reach(a.Id), reachOverride);
            int face = dx >= 0 ? 1 : -1;
            if (Mathf.Abs(dx) > reach * 0.85f) f.moveX = face;
            else if (Mathf.Abs(dx) < 0.6f) f.moveX = -face;          // too close: step back to face him
            else if (a.Controller.Facing != face) f.moveX = face * 0.3f;
            if (a.Id == "giant" && dangerous && Mathf.Abs(dx) < 3f) { f.specialHeld = true; f.moveX = 0f; }
            if (Mathf.Abs(dx) <= reach + 0.3f && Time.time >= nextAttack && Mathf.Abs(target.y - p.y) < 2.2f)
            {
                if (a.Id == "guns") f.attackHeld = true;
                Input.PressAttack();
                nextAttack = Time.time + (a.Id == "sword" ? 0.2f : 0.3f);
            }
            if (a.Id == "guns" && a.Kit is GunsKit g && g.Mag != null && g.Mag.Rounds == 0) Input.PressReload();
            return f;
        }
    }
}

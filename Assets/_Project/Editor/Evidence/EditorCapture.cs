using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FourShadows.Enemies;
using FourShadows.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace FourShadows.EditorTools
{
    // Sets up Unity Editor views for the chapter 4 evidence (brief 9): for each shot it opens a scene,
    // selects and frames an object (hierarchy, inspector, scene view), then writes
    // Temp/EditorCapture/ready_<n>.json and waits for Tools/evidence/capture_editor.py to grab the editor
    // window and answer with done_<n>. It only reads the project; nothing is saved.
    //   Unity.exe -projectPath <project> -executeMethod FourShadows.EditorTools.EditorCapture.Run -capture-set M1
    public static class EditorCapture
    {
        class Shot
        {
            public string name, caption;
            public Action setup;
        }

        static readonly string Dir = Path.Combine(BalanceImporter.ProjectRoot(), "Temp", "EditorCapture");
        static List<Shot> shots;
        static int index, waitFrames;
        static bool waiting;
        static double deadline;

        public static void Run()
        {
            string set = ArgValue("-capture-set") ?? "M1";
            shots = Shots(set);
            if (Directory.Exists(Dir)) Directory.Delete(Dir, true);
            Directory.CreateDirectory(Dir);
            Debug.Log($"[EditorCapture] set {set}: {shots.Count} shots");
            index = -1;
            Next();
            EditorApplication.update += Tick;
        }

        static string ArgValue(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == flag) return args[i + 1];
            return null;
        }

        static void Next()
        {
            index++;
            waiting = false;
            if (index >= shots.Count)
            {
                File.WriteAllText(Path.Combine(Dir, "finished.txt"), "ok");
                Debug.Log("[EditorCapture] finished");
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
                return;
            }
            try
            {
                Type.GetType("UnityEditor.LogEntries,UnityEditor")?.GetMethod("Clear")?.Invoke(null, null);
                shots[index].setup();
            }
            catch (Exception ex) { Debug.LogException(ex); }
            RepaintAll();
            waitFrames = 120;
        }

        static void Tick()
        {
            if (!waiting)
            {
                if (--waitFrames % 20 == 0) RepaintAll();
                if (waitFrames > 0) return;
                var s = shots[index];
                File.WriteAllText(Path.Combine(Dir, $"ready_{index:00}.json"),
                    "{\"name\": \"" + s.name + "\", \"caption\": \"" + s.caption.Replace("\"", "'") + "\"}");
                waiting = true;
                deadline = EditorApplication.timeSinceStartup + 60;
                return;
            }
            if (File.Exists(Path.Combine(Dir, $"done_{index:00}.txt")) || EditorApplication.timeSinceStartup > deadline) Next();
        }

        static void RepaintAll()
        {
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            SceneView.RepaintAll();
        }

        // ---- helpers for shot setups ----

        static void Open(string scene)
        {
            string path = "Assets/_Project/Scenes/" + scene + ".unity";
            if (EditorSceneManager.GetActiveScene().path != path) EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        static SceneView View()
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv == null) sv = EditorWindow.GetWindow<SceneView>();
            sv.in2DMode = true;
            sv.drawGizmos = true;
            sv.Focus();
            return sv;
        }

        static void Select(UnityEngine.Object o, bool frame = true)
        {
            Selection.activeObject = o;
            if (o is GameObject go) EditorGUIUtility.PingObject(go);
            if (frame && o is GameObject) View().FrameSelected();
        }

        static void FrameRect(Vector2 center, float size)
        {
            var sv = View();
            sv.LookAt(new Vector3(center.x, center.y, 0f), Quaternion.identity, size, true, true);
        }

        static void Inspect(string assetPath, params string[] expand)
        {
            View();
            var a = AssetDatabase.LoadMainAssetAtPath(assetPath);
            var so = new SerializedObject(a);
            foreach (var path in expand)
            {
                bool collapse = path.StartsWith("!");          // "!path" folds a section away
                var p = so.FindProperty(collapse ? path.Substring(1) : path);
                if (p != null) p.isExpanded = !collapse;
            }
            Selection.activeObject = a;
            EditorGUIUtility.PingObject(a);
            EditorWindow.FocusWindowIfItsOpen(Type.GetType("UnityEditor.InspectorWindow,UnityEditor"));
        }

        static T First<T>() where T : UnityEngine.Object => UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID).FirstOrDefault();

        static List<Shot> Shots(string set)
        {
            var list = new List<Shot>();
            void Add(string name, string caption, Action setup) => list.Add(new Shot { name = name, caption = caption, setup = setup });

            if (set == "M1")
            {
                Add("M1_A_06_editor_balance_data", "Unity Editor: the Balance asset generated from Tools/data/balance.json by BalanceImporter. Every gameplay number in the inspector comes from the JSON, none is hard-coded.",
                    () => { Open(Core.GameFlow.Gym); Inspect("Assets/_Project/Data/Resources/Balance.asset", "Values", "Values.movement", "Values.ninjas", "Values.ninjas.Array.data[0]"); });
                Add("M1_A_07_editor_enemy_spawn_preview", "Unity Editor, Gym scene: an EnemySpawn selected. The inspector shows its spec id and facing; the scene view shows its edit-time shape preview with the violet enemy rim.",
                    () => { Open(Core.GameFlow.Gym); var e = First<EnemySpawn>(); Select(e.gameObject, false); FrameRect(e.transform.position + Vector3.up, 6f); });
                Add("M1_B_06_editor_gym_tilemap", "Unity Editor, Gym scene: the Ground tilemap selected (Tilemap, TilemapCollider2D used by the CompositeCollider2D), painted by LevelBuilder from the B5 map with the 16-mask rule tile.",
                    () => { Open(Core.GameFlow.Gym); var t = UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None).First(x => x.name == "Ground"); Select(t.gameObject, false); FrameRect(new Vector2(24f, 6f), 14f); });
                Add("M1_B_07_editor_gym_level_director", "Unity Editor, Gym scene: the generated hierarchy (camera rig, sky, grid, hazards, checkpoints, spawns, squad, HUD) with the LevelDirector inspector: level id, start, kill height, camera bounds, music.",
                    () => { Open(Core.GameFlow.Gym); var d = First<LevelDirector>(); Select(d.gameObject, false); FrameRect(new Vector2(60f, 8f), 34f); });
                Add("M1_C_07_editor_checkpoint", "Unity Editor, Gym scene: a lantern Checkpoint selected, with its trigger collider shown in the scene view. Lit checkpoints become the Life-Swap respawn point.",
                    () => { Open(Core.GameFlow.Gym); var c = UnityEngine.Object.FindObjectsByType<Checkpoint>(FindObjectsSortMode.None).OrderBy(x => x.transform.position.x).First(); Select(c.gameObject, false); FrameRect(c.transform.position + Vector3.up * 1.5f, 5f); });
                Add("M1_C_08_editor_enemy_specs", "Unity Editor: the Specs asset imported from the enemy and boss spec JSON (hp, speeds, sight, attack windups and cooldowns, drop chances) that drive EnemyBrain.",
                    () => { Open(Core.GameFlow.Gym); Inspect("Assets/_Project/Data/Resources/Specs.asset", "enemies", "enemies.Array.data[0]", "enemies.Array.data[0].attacks", "enemies.Array.data[0].attacks.Array.data[0]"); });
            }
            else if (set == "M2")
            {
                Add("M1_B_16_editor_level1_tilemap", "Unity Editor, L1_Forest scene: the Ground tilemap of Level 1 selected, painted by LevelBuilder from the B5 map L1_forest.txt (306 x 24 tiles), first section with the steps, pit and one-way ledge.",
                    () => { Open(Core.GameFlow.Forest); var t = UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None).First(x => x.name == "Ground"); Select(t.gameObject, false); FrameRect(new Vector2(24f, 8f), 14f); });
                Add("M1_B_17_editor_level1_director", "Unity Editor, L1_Forest scene: the generated hierarchy and the LevelDirector inspector (level id, start, three checkpoints, camera bounds, music and boss music), framed on the second section.",
                    () => { Open(Core.GameFlow.Forest); var d = First<LevelDirector>(); Select(d.gameObject, false); FrameRect(new Vector2(80f, 8f), 16f); });
                Add("M2_A_02_editor_boss_spec", "Unity Editor: the Specs asset with boss_finest_ninja imported from the boss spec JSON: 600 HP, four phases (450 / 300 / 150 HP) with the ninja each favours, attack weights, windups and recoveries.",
                    () => { Open(Core.GameFlow.Forest); Inspect("Assets/_Project/Data/Resources/Specs.asset", "!enemies", "bosses", "bosses.Array.data[0]", "bosses.Array.data[0].phases", "bosses.Array.data[0].phases.Array.data[1]"); });
                Add("M2_A_03_editor_boss_arena", "Unity Editor, L1_Forest scene: the BossArena object generated from the level meta (boss id, spawn point at G, arena rectangle, floor height, entrance and exit gate ids).",
                    () => { Open(Core.GameFlow.Forest); var a = First<Bosses.BossArena>(); Select(a.gameObject, false); FrameRect(new Vector2(278f, 9f), 11f); });
                Add("M2_B_02_editor_arena_tilemap", "Unity Editor, L1_Forest scene: the boss arena part of the Ground tilemap with its one-way ledges, framed from x 258 to 298.",
                    () => { Open(Core.GameFlow.Forest); var t = UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None).First(x => x.name == "Ground"); Select(t.gameObject, false); FrameRect(new Vector2(278f, 9f), 11f); });
                Add("M2_B_03_editor_arena_gate", "Unity Editor, L1_Forest scene: the arena entrance Gate (id arena_in, starts open) selected; it closes when the ninja crosses X and reopens after a Life-Swap or the boss defeat.",
                    () => { Open(Core.GameFlow.Forest); var g = UnityEngine.Object.FindObjectsByType<Gate>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(x => x.id == "arena_in"); Select(g.gameObject, false); FrameRect(g.transform.position + Vector3.up * 2f, 5f); });
                Add("M2_C_08_editor_arena_trigger", "Unity Editor, L1_Forest scene: the BossArenaTrigger at X selected with its trigger box; crossing it raises LevelDirector.BossArenaEntered and starts Boss Arena mode.",
                    () => { Open(Core.GameFlow.Forest); var x = First<BossArenaTrigger>(); Select(x.gameObject, false); FrameRect(x.transform.position + Vector3.up * 2f, 5f); });
            }
            return list;
        }
    }
}

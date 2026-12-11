using System;
using System.Collections.Generic;
using System.IO;
using FourShadows.Cameras;
using FourShadows.Core;
using FourShadows.Data;
using FourShadows.Enemies;
using FourShadows.Level;
using FourShadows.Ninja;
using FourShadows.Pickups;
using FourShadows.UI;
using FourShadows.VFX;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Tilemaps;

namespace FourShadows.EditorTools
{
    // Builds a level scene from its B5 files (brief 7.3 "Level"): a Tilemap with the RuleTile ground and its
    // composite collider, a one-way Tilemap with a PlatformEffector2D, every hazard, enemy, pickup,
    // checkpoint and trigger, the prompts, camera bounds, music and ambience, the squad, the camera and the
    // HUD. The map is validated first (B5 rules); a map that fails is not built.
    public static class LevelBuilder
    {
        // Change when the builder's output changes, so FSMenu rebuilds the level scenes.
        public const string Version = "m4.design2";

        public static (LevelMap map, LevelMeta meta, string mapPath, string metaPath) Load(string levelId)
        {
            string mapPath = Handoff.Resolve("levels/" + levelId + ".txt");
            string metaPath = Handoff.Resolve("levels/" + levelId + ".meta.json");
            if (mapPath == null || metaPath == null) throw new FileNotFoundException("Level files missing for " + levelId);
            var map = ApplyPatches(levelId, LevelMap.Parse(File.ReadAllText(mapPath)));
            var meta = LevelMeta.Parse(File.ReadAllText(metaPath));
            return (map, meta, mapPath, metaPath);
        }

        public static string PatchesPath => Path.Combine(BalanceImporter.ProjectRoot(), "Tools", "data", "level_patches.json");

        // Project-side tile fixes for a design map (each one logged, with its reason, in the patches file).
        static LevelMap ApplyPatches(string levelId, LevelMap map)
        {
            if (!File.Exists(PatchesPath)) return map;
            var root = Json.ParseObject(File.ReadAllText(PatchesPath));
            var list = root.A(levelId);
            if (list == null || list.Count == 0) return map;
            var tiles = new List<(Vector2Int, char)>();
            foreach (var item in list)
            {
                var d = (Dictionary<string, object>)item;
                var at = d.Floats("at");
                string tile = d.S("tile");
                if (at == null || at.Length < 2 || string.IsNullOrEmpty(tile)) continue;
                var cell = new Vector2Int((int)at[0], (int)at[1]);
                Debug.Log($"[LevelBuilder] {levelId}: tile ({cell.x}, {cell.y}) '{map[cell.x, cell.y]}' -> '{tile[0]}' ({d.S("reason")})");
                tiles.Add((cell, tile[0]));
            }
            return map.WithTiles(tiles);
        }

        public static void Build(string levelId, string scenePath, bool fullRules)
        {
            var (map, meta, mapPath, _) = Load(levelId);
            var result = LevelValidator.Validate(map, meta, fullRules);
            if (result.Errors.Count > 0)
                throw new InvalidDataException(levelId + " fails the B5 rules:\n" + string.Join("\n", result.Errors));
            Debug.Log($"[LevelBuilder] {levelId}: {map.Width}x{map.Height} from {Handoff.Describe(mapPath)}");

            TileArtBuilder.Build();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera.
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(CameraRig));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x1E, 0x2A, 0x44, 0xFF);
            var startTiles = map.FindAll('P');
            Vector2 start = startTiles.Count > 0 ? new Vector2(startTiles[0].x + 0.5f, startTiles[0].y) : new Vector2(2f, 3f);
            camGo.transform.position = new Vector3(start.x, start.y + 2f, -10f);

            // Background: the dusk gradient on the camera, then the parallax layers from the meta file (B6).
            BuildSky(meta, map, camGo.transform);
            BuildParallax(meta, start);

            // Tilemaps.
            var grid = new GameObject("Grid", typeof(Grid));
            var ground = CreateTilemap(grid.transform, "Ground", Layers.Ground, "Level", 0);
            var oneWay = CreateTilemap(grid.transform, "OneWay", Layers.OneWay, "Level", 1);
            var rule = AssetDatabase.LoadAssetAtPath<RuleTile>(TileArtBuilder.GroundRuleTilePath);
            var owL = AssetDatabase.LoadAssetAtPath<Tile>(TileArtBuilder.OneWayTilePath("l"));
            var owM = AssetDatabase.LoadAssetAtPath<Tile>(TileArtBuilder.OneWayTilePath("m"));
            var owR = AssetDatabase.LoadAssetAtPath<Tile>(TileArtBuilder.OneWayTilePath("r"));
            for (int x = 0; x < map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                {
                    if (map.IsSolid(x, y)) ground.SetTile(new Vector3Int(x, y, 0), rule);
                    else if (map.IsOneWay(x, y))
                    {
                        bool l = map.IsOneWay(x - 1, y), r = map.IsOneWay(x + 1, y);
                        oneWay.SetTile(new Vector3Int(x, y, 0), !l ? owL : !r ? owR : owM);
                    }
                }
            // Side walls beyond the map so the borders tile as solid (outside counts as solid, B6).
            for (int y = 0; y < map.Height + 6; y++)
                for (int k = 1; k <= 3; k++)
                {
                    if (map.IsSolid(0, Math.Min(y, map.Height - 1))) ground.SetTile(new Vector3Int(-k, y, 0), rule);
                    if (map.IsSolid(map.Width - 1, Math.Min(y, map.Height - 1))) ground.SetTile(new Vector3Int(map.Width - 1 + k, y, 0), rule);
                }
            BuildEdgeCaps(map, grid.transform);
            FinishColliders(ground.gameObject, oneWay: false);
            FinishColliders(oneWay.gameObject, oneWay: true);

            // Level director.
            var levelGo = new GameObject("Level");
            var director = levelGo.AddComponent<LevelDirector>();
            director.levelId = meta.id;
            director.levelName = meta.name;
            director.music = meta.music;
            director.bossMusic = meta.bossMusic;
            director.ambience = meta.ambience;
            director.playerStart = start;
            director.killY = -3f;
            director.hasCameraBounds = meta.cameraMax != Vector2.zero;
            director.cameraMin = meta.cameraMin;
            director.cameraMax = meta.cameraMax != Vector2.zero ? meta.cameraMax : new Vector2(map.Width, map.Height);
            director.bossId = meta.boss;
            if (meta.hasBossArena)
                director.arenaRect = Rect.MinMaxRect(meta.arenaX.x, meta.arenaY.x, meta.arenaX.y + 1, meta.arenaY.y + 1);

            var objects = new GameObject("Objects").transform;
            var hazards = new GameObject("Hazards").transform;
            var enemies = new GameObject("Enemies").transform;
            var pickups = new GameObject("Pickups").transform;
            var triggers = new GameObject("Triggers").transform;
            for (int x = 0; x < map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                    PlaceObject(map, meta, x, y, objects, hazards, enemies, pickups, triggers);

            // Set dressing from the meta file (B5 decor): sprites only, no colliders.
            BuildDecor(meta);

            // Prompts.
            var prompts = new GameObject("Prompts").transform;
            foreach (var pr in meta.prompts) if (pr.placed) CreatePrompt(prompts, pr);

            // Squad, HUD, events.
            var squad = new GameObject("Squad", typeof(SquadManager));
            squad.transform.position = start;
            new GameObject("HUD", typeof(Hud));
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            new GameObject("LevelMenus", typeof(FourShadows.UI.LevelMenus));

            // Boss Arena mode (D12): the boss waits at G; X starts the fight.
            if (meta.hasBossArena)
            {
                var g = map.FindAll('G');
                var arenaGo = new GameObject("BossArena");
                var arena = arenaGo.AddComponent<FourShadows.Bosses.BossArena>();
                arena.bossId = string.IsNullOrEmpty(meta.boss) ? "boss_finest_ninja" : meta.boss;
                arena.spawnPoint = g.Count > 0 ? new Vector2(g[0].x + 0.5f, g[0].y) : director.arenaRect.center;
                arena.floorY = g.Count > 0 ? g[0].y : director.arenaRect.yMin;
                arena.arenaRect = director.arenaRect;
                arena.entranceGateId = meta.arenaGates.Count > 0 ? meta.arenaGates[0] : "arena_in";
                arena.exitGateId = meta.arenaGates.Count > 1 ? meta.arenaGates[1] : "arena_out";
            }
            ExtraBuild?.Invoke(map, meta, director);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        // Later milestones add their parts (boss arena, pause menu, parallax) through this hook.
        public static Action<LevelMap, LevelMeta, LevelDirector> ExtraBuild;

        static Tilemap CreateTilemap(Transform parent, string name, int layer, string sortingLayer, int order)
        {
            var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer)) { layer = layer };
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<TilemapRenderer>();
            r.sortingLayerName = sortingLayer;
            r.sortingOrder = order;
            r.mode = TilemapRenderer.Mode.Chunk;
            return go.GetComponent<Tilemap>();
        }

        static void FinishColliders(GameObject go, bool oneWay)
        {
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;
            var tc = go.AddComponent<TilemapCollider2D>();
            tc.compositeOperation = Collider2D.CompositeOperation.Merge;
            var composite = go.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            composite.generationType = CompositeCollider2D.GenerationType.Synchronous;
            if (oneWay)
            {
                composite.usedByEffector = true;
                var eff = go.AddComponent<PlatformEffector2D>();
                eff.useOneWay = true;
                eff.surfaceArc = 160f;
                eff.useColliderMask = false;
            }
            else
            {
                composite.sharedMaterial = new PhysicsMaterial2D("Ground") { friction = 0f };
            }
        }

        static void PlaceObject(LevelMap map, LevelMeta meta, int x, int y, Transform objects, Transform hazards,
            Transform enemies, Transform pickups, Transform triggers)
        {
            char c = map[x, y];
            var foot = new Vector2(x + 0.5f, y);
            var o = meta.ObjectAt(x, y, c.ToString());
            switch (c)
            {
                case 'P':
                    // The design decor list places its own torii; the programmer-art one stands in otherwise.
                    if (!meta.decor.Exists(d => d.prop.Contains("torii")))
                        Prop(objects, "PlayerStart_Torii", foot, PropVisual.Kind.Torii, 4f, 4f);
                    break;
                case 'C':
                {
                    var go = Prop(objects, "Checkpoint", foot, PropVisual.Kind.Lantern, 1f, 1.7f);
                    go.layer = Layers.Trigger;
                    var box = go.AddComponent<BoxCollider2D>();
                    box.isTrigger = true;
                    box.size = new Vector2(1.6f, 3f);
                    box.offset = new Vector2(0f, 1.5f);
                    go.AddComponent<Checkpoint>();
                    break;
                }
                case '^':
                {
                    var go = Prop(hazards, "Spikes", foot, PropVisual.Kind.Spikes, 1f, 0.55f);
                    go.layer = Layers.Hazard;
                    var box = go.AddComponent<BoxCollider2D>();
                    box.isTrigger = true;
                    box.size = new Vector2(0.86f, 0.45f);
                    box.offset = new Vector2(0f, 0.22f);
                    go.AddComponent<Spikes>();
                    break;
                }
                case 'B':
                {
                    var go = Prop(hazards, "BridgePlank", new Vector2(x + 0.5f, y + 1f), PropVisual.Kind.Plank, 1f, 0.3f);
                    go.layer = Layers.Ground;
                    var box = go.AddComponent<BoxCollider2D>();
                    box.size = new Vector2(1f, 0.3f);
                    box.offset = new Vector2(0f, -0.15f);
                    var rb = go.AddComponent<Rigidbody2D>();
                    rb.bodyType = RigidbodyType2D.Static;
                    go.AddComponent<BreakableBridge>();
                    break;
                }
                case 'M':
                {
                    float width = o != null ? o.F("width", 3f) : 3f;
                    var origin = new Vector2(x + width * 0.5f, y + 1f);
                    var go = Prop(hazards, "MovingPlatform", origin, PropVisual.Kind.Raft, width, 0.4f);
                    go.layer = Layers.OneWay;
                    var rb = go.AddComponent<Rigidbody2D>();
                    rb.bodyType = RigidbodyType2D.Kinematic;
                    var box = go.AddComponent<BoxCollider2D>();
                    box.size = new Vector2(width, 0.4f);
                    box.offset = new Vector2(0f, -0.2f);
                    box.usedByEffector = true;
                    var eff = go.AddComponent<PlatformEffector2D>();
                    eff.useOneWay = true;
                    eff.surfaceArc = 160f;
                    eff.useColliderMask = false;
                    var mp = go.AddComponent<MovingPlatform>();
                    mp.origin = origin;
                    var pts = new List<Vector2>();
                    if (o != null)
                    {
                        foreach (var p in o.A("path") ?? new List<object>())
                        {
                            var v = (List<object>)p;
                            pts.Add(new Vector2((float)(double)v[0], (float)(double)v[1]));
                        }
                        mp.speed = o.F("speed", 2f);
                        mp.wait = o.F("wait", 0.5f);
                    }
                    if (pts.Count == 0 || pts[0] != Vector2.zero) pts.Insert(0, Vector2.zero);
                    mp.points = pts.ToArray();
                    break;
                }
                case 'L':
                {
                    float length = o != null ? o.F("length", 3f) : 3f;
                    var anchor = new Vector2(x + 0.5f, y + 0.5f);
                    var go = Prop(hazards, "SwingingLog", anchor, PropVisual.Kind.Log, 1.7f, length);
                    var swing = go.AddComponent<SwingingLog>();
                    swing.length = length;
                    swing.arc = o != null ? o.F("arc", 60f) : 60f;
                    swing.period = o != null ? o.F("period", 2.4f) : 2.4f;
                    swing.phase = (o != null ? o.F("phase", 0f) : 0f) * swing.period;   // phase is a fraction of the cycle
                    var body = new GameObject("LogBody") { layer = Layers.Hazard };
                    body.transform.SetParent(go.transform, false);
                    body.transform.localPosition = new Vector3(0f, -length, 0f);
                    var box = body.AddComponent<BoxCollider2D>();
                    box.isTrigger = true;
                    box.size = new Vector2(1.6f, 0.5f);
                    var rb = body.AddComponent<Rigidbody2D>();
                    rb.bodyType = RigidbodyType2D.Kinematic;
                    body.AddComponent<LogHazard>().swing = swing;
                    swing.log = body.transform;
                    break;
                }
                case 'D':
                {
                    var go = Prop(objects, "Gate_" + (o != null ? o.S("id") : x.ToString()), foot, PropVisual.Kind.Gate, 1f, 4f);
                    go.layer = Layers.Ground;
                    var box = go.AddComponent<BoxCollider2D>();
                    box.size = new Vector2(0.9f, 4f);
                    box.offset = new Vector2(0f, 2f);
                    var gate = go.AddComponent<Gate>();
                    gate.id = o != null ? o.S("id") : "gate_" + x;
                    gate.startsOpen = o != null && o.B("startsOpen");
                    gate.height = 4f;
                    break;
                }
                case 'k':
                {
                    var go = Prop(objects, "Switch", foot, PropVisual.Kind.Switch, 0.5f, 1f);
                    go.layer = Layers.Trigger;
                    var box = go.AddComponent<BoxCollider2D>();
                    box.isTrigger = true;
                    box.size = new Vector2(1f, 1.6f);
                    box.offset = new Vector2(0f, 0.8f);
                    go.AddComponent<GateSwitch>().opens = o != null ? o.S("opens") : null;
                    break;
                }
                case 'E':
                case 'A':
                {
                    var go = new GameObject(c == 'E' ? "Spawn_Swordsman" : "Spawn_Archer");
                    go.transform.SetParent(enemies, false);
                    go.transform.position = foot;
                    var s = go.AddComponent<EnemySpawn>();
                    s.specId = c == 'E' ? "enemy_swordsman" : "enemy_archer";
                    s.facing = -1;
                    break;
                }
                case '+':
                case '*':
                {
                    var go = new GameObject(c == '+' ? "Spawn_HealthScroll" : "Spawn_SpiritOrb");
                    go.transform.SetParent(pickups, false);
                    go.transform.position = foot;
                    go.AddComponent<PickupSpawn>().kind = c == '+' ? Drop.HealthScroll : Drop.SpiritOrb;
                    break;
                }
                case 'X':
                {
                    var go = new GameObject("BossArenaTrigger") { layer = Layers.Trigger };
                    go.transform.SetParent(triggers, false);
                    go.transform.position = new Vector2(x + 0.5f, map.Height * 0.5f);
                    var box = go.AddComponent<BoxCollider2D>();
                    box.isTrigger = true;
                    box.size = new Vector2(1f, map.Height);
                    go.AddComponent<BossArenaTrigger>();
                    break;
                }
                case 'G':
                {
                    var go = new GameObject("BossSpawn");
                    go.transform.SetParent(triggers, false);
                    go.transform.position = foot;
                    break;
                }
                case 'F':
                {
                    var go = Prop(triggers, "LevelFinish", foot, PropVisual.Kind.Finish, 1f, 3f);
                    go.layer = Layers.Trigger;
                    var box = go.AddComponent<BoxCollider2D>();
                    box.isTrigger = true;
                    box.size = new Vector2(1.5f, 4f);
                    box.offset = new Vector2(0f, 2f);
                    go.AddComponent<LevelFinish>();
                    break;
                }
            }
        }

        static GameObject Prop(Transform parent, string name, Vector2 at, PropVisual.Kind kind, float w, float h)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var v = go.AddComponent<PropVisual>();
            v.kind = kind;
            v.width = w;
            v.height = h;
            return go;
        }

        static void CreatePrompt(Transform parent, LevelMeta.Prompt pr)
        {
            Vector2Int at = pr.at;
            string text = pr.text, pad = pr.gamepadText;
            var go = new GameObject("Prompt", typeof(TextMeshPro));
            go.transform.SetParent(parent, false);
            // The design places a prompt on the tile where the player stands; the text floats above head height
            // so the ninja never covers it.
            go.transform.position = new Vector3(at.x + 0.5f, at.y + 2.9f, 0f);
            var t = go.GetComponent<TextMeshPro>();
            t.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontImporter.AssetPath("Inter SDF"))
                ?? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ProjectSetup.TmpFontAssetPath);
            t.text = text;
            t.fontSize = 3.2f;
            t.alignment = TextAlignmentOptions.Center;
            t.color = new Color32(0xEF, 0xE6, 0xD2, 0xFF);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(12f, 1.5f);
            t.sortingLayerID = SortingLayer.NameToID("Props");
            t.sortingOrder = 50;
            var p = go.AddComponent<WorldPrompt>();
            p.keyboardText = text;
            p.gamepadText = pad;
            p.showFor = pr.showFor;
            p.variantIds = new List<string>(pr.variants.Keys).ToArray();
            p.variantTexts = new List<string>(pr.variants.Values).ToArray();
        }

        // Decor props (B5 decor, design note): origin at (at.x + 0.5, at.y), the bottom centre of the tile.
        // The archer watch platforms and the torii stand behind the level; the arena gates are drawn by their
        // Gate objects, so their decor entries are skipped here.
        static void BuildDecor(LevelMeta meta)
        {
            if (meta.decor.Count == 0) return;
            var root = new GameObject("Decor").transform;
            foreach (var (prop, at, auto) in meta.decor)
            {
                if (prop.Contains("arena_gate")) continue;
                var sprite = Art.Has(prop) ? Art.Sprite(prop) : null;
                if (sprite == null) { Debug.LogWarning("[LevelBuilder] no art for decor " + prop); continue; }
                var go = new GameObject(prop + (auto ? "_auto" : ""));
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(at.x + 0.5f, at.y, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                bool back = prop.Contains("watch_platform") || prop.Contains("torii");
                sr.sortingLayerName = back ? "LevelBack" : "Props";
                sr.sortingOrder = back ? 0 : -20;
            }
        }

        // Grass and moss caps (P3 L1_edgecaps, origin bottom centre) on every open top surface of the ground,
        // the variant picked from the tile position so a rebuild gives the same level.
        static void BuildEdgeCaps(LevelMap map, Transform grid)
        {
            var caps = new List<Sprite>();
            for (int i = 0; i < 8; i++) if (Art.Has("L1_edgecaps_" + i)) caps.Add(Art.Sprite("L1_edgecaps_" + i));
            if (caps.Count == 0) return;
            var root = new GameObject("EdgeCaps").transform;
            root.SetParent(grid, false);
            for (int x = 0; x < map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                {
                    if (!map.IsSolid(x, y) || y + 1 >= map.Height || ".EA+*CPkGXF".IndexOf(map[x, y + 1]) < 0) continue;
                    int h = (x * 73856093) ^ (y * 19349663);
                    if (((h >> 3) & 7) == 0) continue;   // a few bare tiles
                    var go = new GameObject("cap");
                    go.transform.SetParent(root, false);
                    go.transform.position = new Vector3(x + 0.5f, y + 1f, 0f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = caps[(h & 0x7fffffff) % caps.Count];
                    sr.flipX = ((h >> 7) & 1) == 1;
                    sr.sortingLayerName = "Level";
                    sr.sortingOrder = 5;
                }
        }

        static void BuildParallax(LevelMeta meta, Vector2 start)
        {
            var go = new GameObject("Parallax", typeof(ParallaxBackdrop));
            var p = go.GetComponent<ParallaxBackdrop>();
            p.groundY = start.y;
            p.layers = meta.parallax.ConvertAll(l => new ParallaxBackdrop.Layer { id = l.layer, factor = l.factor }).ToArray();
        }

        // A full-screen dusk gradient behind everything, parented to the camera (B2 L1 sky colours).
        static void BuildSky(LevelMeta meta, LevelMap map, Transform camera)
        {
            var go = new GameObject("Sky", typeof(SkyGradient));
            go.transform.SetParent(camera, false);
            go.transform.localPosition = new Vector3(0f, 0f, 10f);
        }
    }
}

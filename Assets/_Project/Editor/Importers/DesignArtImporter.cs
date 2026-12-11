using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FourShadows.Data;
using FourShadows.VFX;
using UnityEditor;
using UnityEngine;

namespace FourShadows.EditorTools
{
    // Imports the design packages' art (brief B1, B3, B4, B6, B7, B10) after Tools/art/build_design_art.py
    // has drawn the SVGs into Assets/_Project/Art/Design/ and written art_index.json:
    //  - sets every PNG's sprite settings: pixels per unit (200 for 2x art, 100 for 1x), pivot, 9-slice border;
    //  - fills Resources/ArtLibrary (sprite by design id) for the game's code;
    //  - bakes each rig with its .anim.json clips (inherited clips included) into a RigData asset and lists
    //    the rigs in Resources/RigLibrary.
    // Missing files are reported, never invented. Running it twice changes nothing.
    public static class DesignArtImporter
    {
        public const string Root = "Assets/_Project/Art/Design";
        public const string IndexPath = Root + "/art_index.json";
        const string ResourcesFolder = "Assets/_Project/Art/Resources";
        const string RigFolder = Root + "/RigAssets";

        // Art the game does not draw (report and future-level concepts) stays out of the build.
        static readonly HashSet<string> NotInGame = new HashSet<string> { "concept", "board", "story_full" };

        [MenuItem("Four Shadows/Import Design Art")]
        public static void ImportMenu() => Batch.Run("DesignArtImporter.Import", Import);

        public static bool HasDesignArt => File.Exists(Path.Combine(BalanceImporter.ProjectRoot(), IndexPath));

        public static void Import()
        {
            if (!HasDesignArt)
            {
                Debug.LogWarning("[DesignArt] " + IndexPath + " not found: run Tools/art/build_design_art.py first. The game keeps its placeholder art.");
                return;
            }
            var index = Json.ParseObject(File.ReadAllText(Path.Combine(BalanceImporter.ProjectRoot(), IndexPath)));
            var sprites = index.TryGetValue("sprites", out var s) ? (List<object>)s : new List<object>();
            var rigs = index.TryGetValue("rigs", out var r) ? (List<object>)r : new List<object>();

            int changed = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (Dictionary<string, object> e in sprites)
                    changed += Configure(Root + "/" + (string)e["file"], e.F("ppu", 200f), Vec2(e, "pivot", new Vector2(0.5f, 0.5f)),
                        Border(e), (string)e["kind"]) ? 1 : 0;
                foreach (Dictionary<string, object> rig in rigs)
                {
                    foreach (Dictionary<string, object> p in (List<object>)rig["parts"])
                        changed += Configure(Root + "/" + (string)p["file"], 200f, Vec2(p, "spritePivot", new Vector2(0.5f, 0.5f)), Vector4.zero, "rig") ? 1 : 0;
                    changed += Configure(Root + "/" + (string)rig["bind"], 200f, Vec2(rig, "bindPivot", new Vector2(0.5f, 0f)), Vector4.zero, "rig") ? 1 : 0;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            if (changed > 0) AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[DesignArt] sprite settings: {changed} changed, {sprites.Count} sprites, {rigs.Count} rigs");

            BuildArtLibrary(sprites, rigs);
            BuildRigs(rigs);
            AssetDatabase.SaveAssets();
            VFX.Art.Reload();
        }

        static Vector2 Vec2(Dictionary<string, object> o, string key, Vector2 fallback)
        {
            if (o.TryGetValue(key, out var v) && v is List<object> l && l.Count >= 2) return new Vector2((float)(double)l[0], (float)(double)l[1]);
            return fallback;
        }

        static Vector4 Border(Dictionary<string, object> e)
        {
            if (e.TryGetValue("border", out var v) && v is List<object> l && l.Count == 4)
                return new Vector4((float)(double)l[0], (float)(double)l[1], (float)(double)l[2], (float)(double)l[3]);
            return Vector4.zero;
        }

        // Returns true when the importer settings had to change.
        static bool Configure(string path, float ppu, Vector2 pivot, Vector4 border, string kind)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null)
            {
                if (!File.Exists(Path.Combine(BalanceImporter.ProjectRoot(), path))) Debug.LogWarning("[DesignArt] missing PNG: " + path);
                else { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); ti = AssetImporter.GetAtPath(path) as TextureImporter; }
                if (ti == null) return false;
            }
            bool big = kind == "parallax" || kind == "story" || kind == "keyart";
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            bool dirty = false;
            var mesh = kind == "rig" || kind == "prop" ? SpriteMeshType.Tight : SpriteMeshType.FullRect;
            var wrap = kind == "parallax" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (st.textureType != TextureImporterType.Sprite) { st.textureType = TextureImporterType.Sprite; dirty = true; }
            if (st.spriteMode != (int)SpriteImportMode.Single) { st.spriteMode = (int)SpriteImportMode.Single; dirty = true; }
            if (!Mathf.Approximately(st.spritePixelsPerUnit, ppu)) { st.spritePixelsPerUnit = ppu; dirty = true; }
            if (st.spriteAlignment != (int)SpriteAlignment.Custom) { st.spriteAlignment = (int)SpriteAlignment.Custom; dirty = true; }
            if ((st.spritePivot - pivot).sqrMagnitude > 1e-8f) { st.spritePivot = pivot; dirty = true; }
            if (st.spriteBorder != border) { st.spriteBorder = border; dirty = true; }
            if (st.spriteMeshType != mesh) { st.spriteMeshType = mesh; dirty = true; }
            if (!st.alphaIsTransparency) { st.alphaIsTransparency = true; dirty = true; }
            if (st.mipmapEnabled) { st.mipmapEnabled = false; dirty = true; }
            if (st.filterMode != FilterMode.Bilinear) { st.filterMode = FilterMode.Bilinear; dirty = true; }
            if (st.wrapMode != wrap) { st.wrapMode = wrap; dirty = true; }
            if (dirty) ti.SetTextureSettings(st);
            if (ti.maxTextureSize != 4096) { ti.maxTextureSize = 4096; dirty = true; }
            var compression = big ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            if (kind == "rig" || kind == "prop" || kind == "tile" || kind == "edgecap") compression = TextureImporterCompression.CompressedHQ;
            if (ti.textureCompression != compression) { ti.textureCompression = compression; dirty = true; }
            if (dirty) ti.SaveAndReimport();
            return dirty;
        }

        static Sprite LoadSprite(string file) => AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/" + file);

        static void BuildArtLibrary(List<object> sprites, List<object> rigs)
        {
            ProjectSetup.EnsureFolder(ResourcesFolder);
            string path = ResourcesFolder + "/ArtLibrary.asset";
            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>(path);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<ArtLibrary>();
                AssetDatabase.CreateAsset(lib, path);
            }
            var entries = new List<ArtLibrary.Entry>();
            int missing = 0;
            foreach (Dictionary<string, object> e in sprites)
            {
                if (NotInGame.Contains((string)e["kind"])) continue;
                var sp = LoadSprite((string)e["file"]);
                if (sp == null) { missing++; Debug.LogWarning("[DesignArt] no sprite for " + e["id"]); continue; }
                entries.Add(new ArtLibrary.Entry { id = (string)e["id"], sprite = sp });
            }
            foreach (Dictionary<string, object> rig in rigs)
            {
                var sp = LoadSprite((string)rig["bind"]);
                if (sp != null) entries.Add(new ArtLibrary.Entry { id = "rig_" + rig["rig"], sprite = sp });
            }
            entries.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            bool same = lib.sprites.Count == entries.Count && !lib.sprites.Where((x, i) => x.id != entries[i].id || x.sprite != entries[i].sprite).Any();
            if (!same)
            {
                lib.sprites = entries;
                EditorUtility.SetDirty(lib);
            }
            Debug.Log($"[DesignArt] ArtLibrary: {entries.Count} sprites ({missing} missing)");
        }

        // ---------------------------------------------------------------- rigs (B3) and clips (B4)

        static void BuildRigs(List<object> rigs)
        {
            ProjectSetup.EnsureFolder(RigFolder);
            ProjectSetup.EnsureFolder(ResourcesFolder);
            string libPath = ResourcesFolder + "/RigLibrary.asset";
            var lib = AssetDatabase.LoadAssetAtPath<RigLibrary>(libPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<RigLibrary>();
                AssetDatabase.CreateAsset(lib, libPath);
            }
            var list = new List<RigData>();
            foreach (Dictionary<string, object> rig in rigs)
            {
                var data = BakeRig(rig);
                if (data != null) list.Add(data);
            }
            lib.rigs = list;
            EditorUtility.SetDirty(lib);
        }

        static RigData BakeRig(Dictionary<string, object> rig)
        {
            string id = (string)rig["rig"];
            string path = RigFolder + "/" + id + ".asset";
            var data = AssetDatabase.LoadAssetAtPath<RigData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<RigData>();
                AssetDatabase.CreateAsset(data, path);
            }
            data.rigId = id;
            data.height = rig.F("height", 1.5f);
            data.bindSprite = LoadSprite((string)rig["bind"]);

            var partList = (List<object>)rig["parts"];
            var names = partList.Select(p => (string)((Dictionary<string, object>)p)["name"]).ToList();
            var parts = new List<RigData.Part>();
            foreach (Dictionary<string, object> p in partList)
            {
                string parent = p.TryGetValue("parent", out var pr) ? pr as string : "";
                parts.Add(new RigData.Part
                {
                    name = (string)p["name"],
                    parent = string.IsNullOrEmpty(parent) ? -1 : names.IndexOf(parent),
                    pivot = Vec2(p, "pivot", Vector2.zero),
                    z = (int)p.F("z", 0f),
                    sprite = LoadSprite((string)p["file"]),
                });
                if (!string.IsNullOrEmpty(parent) && names.IndexOf(parent) < 0)
                    Debug.LogWarning($"[DesignArt] {id}: part {p["name"]} names a missing parent {parent}");
            }
            data.parts = parts.ToArray();

            var locs = new List<RigData.Locator>();
            if (rig.TryGetValue("locators", out var lv) && lv is Dictionary<string, object> lmap)
                foreach (var kv in lmap)
                {
                    var l = (Dictionary<string, object>)kv.Value;
                    locs.Add(new RigData.Locator { name = kv.Key, part = names.IndexOf((string)l["part"]), position = new Vector2(l.F("x"), l.F("y")) });
                }
            data.locators = locs.ToArray();

            var clips = LoadClips(id, new HashSet<string>());
            data.clips = clips.Values.Select(c => BakeClip(c.name, c.json, names, id)).OrderBy(c => c.name, StringComparer.Ordinal).ToArray();
            EditorUtility.SetDirty(data);
            Debug.Log($"[DesignArt] rig {id}: {data.parts.Length} parts, {data.locators.Length} locators, {data.clips.Length} clips");
            return data;
        }

        // Clips of a rig's .anim.json with the clips of the file it inherits (the rig's own clips win).
        static Dictionary<string, (string name, Dictionary<string, object> json)> LoadClips(string animId, HashSet<string> seen)
        {
            var result = new Dictionary<string, (string, Dictionary<string, object>)>();
            if (!seen.Add(animId)) return result;
            string file = Handoff.Resolve("specs/anim/" + animId + ".anim.json");
            if (file == null)
            {
                if (seen.Count == 1) Debug.LogWarning("[DesignArt] no specs/anim/" + animId + ".anim.json; the rig keeps its bind pose");
                return result;
            }
            var json = Json.ParseObject(File.ReadAllText(file));
            if (json.TryGetValue("inherits", out var inh) && inh is string parent)
                foreach (var kv in LoadClips(parent, seen)) result[kv.Key] = kv.Value;
            if (json.TryGetValue("clips", out var c) && c is Dictionary<string, object> cm)
                foreach (var kv in cm) result[kv.Key] = (kv.Key, (Dictionary<string, object>)kv.Value);
            return result;
        }

        static RigData.Ease EaseOf(string e) => e switch
        {
            "linear" => RigData.Ease.Linear,
            "step" => RigData.Ease.Step,
            "in" => RigData.Ease.In,
            "out" => RigData.Ease.Out,
            _ => RigData.Ease.InOut,
        };

        static RigData.Clip BakeClip(string name, Dictionary<string, object> c, List<string> parts, string rigId)
        {
            var clip = new RigData.Clip { name = name, length = c.F("length", 1f), loop = c.TryGetValue("loop", out var lp) && lp is bool b && b };
            var keys = c.TryGetValue("keys", out var k) ? (List<object>)k : new List<object>();
            var tracks = new Dictionary<(int, RigData.Field), (List<float> t, List<float> v, List<RigData.Ease> e)>();
            var unknown = new HashSet<string>();
            foreach (Dictionary<string, object> key in keys)
            {
                float t = key.F("t");
                var ease = EaseOf(key.TryGetValue("ease", out var ev) ? ev as string : null);
                if (!(key.TryGetValue("pose", out var pv) && pv is Dictionary<string, object> pose)) continue;
                foreach (var kv in pose)
                {
                    int pi = parts.IndexOf(kv.Key);
                    if (pi < 0) { unknown.Add(kv.Key); continue; }
                    var f = (Dictionary<string, object>)kv.Value;
                    void Add(RigData.Field field, float value)
                    {
                        if (!tracks.TryGetValue((pi, field), out var tr)) tracks[(pi, field)] = tr = (new List<float>(), new List<float>(), new List<RigData.Ease>());
                        tr.t.Add(t); tr.v.Add(value); tr.e.Add(ease);
                    }
                    if (f.TryGetValue("rot", out var rv) && rv is double rot) Add(RigData.Field.Rot, (float)rot);
                    if (f.TryGetValue("pos", out var ps) && ps is List<object> pl && pl.Count >= 2) { Add(RigData.Field.PosX, (float)(double)pl[0]); Add(RigData.Field.PosY, (float)(double)pl[1]); }
                    if (f.TryGetValue("scale", out var sc) && sc is List<object> sl && sl.Count >= 2) { Add(RigData.Field.ScaleX, (float)(double)sl[0]); Add(RigData.Field.ScaleY, (float)(double)sl[1]); }
                }
            }
            // Parts a rig does not have (the shared ninja clips name the scarf, which only Sword wears) are skipped.
            clip.tracks = tracks.OrderBy(kv => kv.Key.Item1).ThenBy(kv => kv.Key.Item2).Select(kv =>
            {
                var order = Enumerable.Range(0, kv.Value.t.Count).OrderBy(i => kv.Value.t[i]).ToArray();
                return new RigData.Track
                {
                    part = kv.Key.Item1, field = kv.Key.Item2,
                    times = order.Select(i => kv.Value.t[i]).ToArray(),
                    values = order.Select(i => kv.Value.v[i]).ToArray(),
                    eases = order.Select(i => kv.Value.e[i]).ToArray(),
                };
            }).ToArray();
            var events = new List<RigData.ClipEvent>();
            if (c.TryGetValue("events", out var evs) && evs is List<object> el)
                foreach (Dictionary<string, object> e in el)
                    events.Add(new RigData.ClipEvent
                    {
                        t = e.F("t"),
                        type = e.TryGetValue("type", out var ty) ? ty as string : "",
                        id = e.TryGetValue("id", out var eid) ? eid as string : "",
                        json = MiniWrite(e),
                    });
            clip.events = events.ToArray();
            return clip;
        }

        static string MiniWrite(object v)
        {
            switch (v)
            {
                case null: return "null";
                case string s: return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
                case bool b: return b ? "true" : "false";
                case double d: return d.ToString(System.Globalization.CultureInfo.InvariantCulture);
                case List<object> l: return "[" + string.Join(",", l.Select(MiniWrite)) + "]";
                case Dictionary<string, object> o: return "{" + string.Join(",", o.Select(kv => MiniWrite(kv.Key) + ":" + MiniWrite(kv.Value))) + "}";
                default: return "\"" + v + "\"";
            }
        }
    }
}

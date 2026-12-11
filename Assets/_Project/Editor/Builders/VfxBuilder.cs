using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FourShadows.Data;
using FourShadows.VFX;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FourShadows.EditorTools
{
    // Builds the B8 effects from their data. Copies the particle textures (art/vfx/tex_*.png) into
    // Art/VFX/Textures, makes one material per texture and blend, turns each specs/vfx/<id>.json recipe into a
    // ParticleSystem prefab in Prefabs/VFX and lists them in Resources/VfxLibrary. A design delivery replaces a
    // placeholder file of the same name (Handoff). A step of FSMenu.BuildEverything; a second run rewrites the
    // same assets with the same content.
    //
    // Recipe to particle system:
    //   circle/edge shapes: a circle arc from angle[0] to angle[1] (edge: radius = length / 2); particles start
    //     anywhere inside it and move outwards, so the arc is also their direction.
    //   box shapes (the ambient effects): particles start anywhere in the box; their velocity is drawn from the
    //     angle and speed ranges by the velocity module.
    //   gravity is a multiple of the project's 2D gravity; drag uses the limit-velocity module.
    //   One-shot effects simulate in local space (so Vfx can mirror them); loops simulate in world space and
    //   are prewarmed, so an ambient effect is already full when the level starts.
    public static class VfxBuilder
    {
        public const string TextureFolder = "Assets/_Project/Art/VFX/Textures";
        public const string MaterialFolder = "Assets/_Project/Art/VFX/Materials";
        public const string PrefabFolder = "Assets/_Project/Prefabs/VFX";
        public const string ShaderPath = "Assets/_Project/Art/VFX/Shaders/ParticleUnlit.shader";
        public const string LibraryPath = "Assets/_Project/Data/Resources/VfxLibrary.asset";

        [MenuItem("Four Shadows/Build VFX")]
        public static void Build()
        {
            ImportTextures();
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) throw new FileNotFoundException("particle shader missing: " + ShaderPath);
            ProjectSetup.EnsureFolder(MaterialFolder);
            ProjectSetup.EnsureFolder(PrefabFolder);
            ProjectSetup.EnsureFolder(Path.GetDirectoryName(LibraryPath).Replace('\\', '/'));

            var lib = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<VfxLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }

            var entries = new List<VfxLibrary.Entry>();
            int fromDesign = 0;
            foreach (var path in Handoff.List("specs/vfx", "vfx_*.json"))
            {
                var r = Json.ParseObject(File.ReadAllText(path));
                string id = r.S("id", Path.GetFileNameWithoutExtension(path));
                if (!Handoff.IsPlaceholder(path)) fromDesign++;
                var go = new GameObject(id);
                try
                {
                    var ps = go.AddComponent<ParticleSystem>();
                    Configure(ps, r, Material(shader, r.S("texture", "tex_soft_round"), r.S("blend", "alpha")));
                    var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabFolder + "/" + id + ".prefab");
                    entries.Add(new VfxLibrary.Entry { id = id, prefab = prefab, loop = r.B("loop"), tintable = Tintable(r, !Handoff.IsPlaceholder(path)) });
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
            lib.effects = entries.OrderBy(e => e.id).ToList();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"[VfxBuilder] VfxLibrary lists {entries.Count} effects ({entries.Count(e => e.loop)} looping, " +
                      $"{entries.Count(e => e.tintable)} tintable); {fromDesign} recipes from the design side, the rest placeholders");
        }

        // ---- textures and materials ----

        static void ImportTextures()
        {
            ProjectSetup.EnsureFolder(TextureFolder);
            string root = BalanceImporter.ProjectRoot();
            // Placeholder PNGs, replaced by the design textures (P4 SVGs rasterised into Art/Design/VFX by
            // Tools/art/build_design_art.py) when they exist.
            var sources = new SortedDictionary<string, string>();
            foreach (var src in Handoff.List("art/vfx", "tex_*.png")) sources[Path.GetFileName(src)] = src;
            string design = Path.Combine(root, DesignArtImporter.Root, "VFX");
            if (Directory.Exists(design))
                foreach (var src in Directory.GetFiles(design, "tex_*.png")) sources[Path.GetFileName(src)] = src;
            foreach (var src in sources.Values)
            {
                string rel = TextureFolder + "/" + Path.GetFileName(src);
                string dst = Path.Combine(root, rel);
                byte[] bytes = File.ReadAllBytes(src);
                if (File.Exists(dst) && File.ReadAllBytes(dst).SequenceEqual(bytes)) continue;
                File.WriteAllBytes(dst, bytes);
                AssetDatabase.ImportAsset(rel, ImportAssetOptions.ForceUpdate);
            }
        }

        static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        static Material Material(Shader shader, string texture, string blend)
        {
            bool add = blend == "add";
            string path = $"{MaterialFolder}/mat_{texture}_{(add ? "add" : "alpha")}.mat";
            if (Materials.TryGetValue(path, out var cached) && cached != null) return cached;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + texture + ".png");
            if (tex == null) throw new FileNotFoundException("VFX texture missing: " + texture);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.mainTexture = tex;
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(add ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            Materials[path] = mat;
            return mat;
        }

        // ---- recipe to particle system ----

        public static void Configure(ParticleSystem ps, Dictionary<string, object> r, Material material)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            bool loop = r.B("loop");
            float[] life = Pair(r, "lifetime", 0.5f), speed = Pair(r, "speed", 1f), size = Pair(r, "size", 0.3f);
            float[] angle = Pair(r, "angle", 0f, 360f), rot = Pair(r, "rotation", 0f), spin = Pair(r, "spin", 0f);
            float rate = r.F("rate");

            var main = ps.main;
            main.playOnAwake = false;
            main.duration = Mathf.Max(0.05f, r.F("duration", 1f));
            main.loop = loop;
            main.prewarm = loop;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life[0], life[1]);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed[0], speed[1]);
            main.startSize = new ParticleSystem.MinMaxCurve(size[0], size[1]);
            main.startRotation = new ParticleSystem.MinMaxCurve(rot[0] * Mathf.Deg2Rad, rot[1] * Mathf.Deg2Rad);
            main.startColor = Color.white;
            main.gravityModifier = r.F("gravity") * Physics2D.gravity.magnitude / Mathf.Max(0.01f, Physics.gravity.magnitude);
            main.simulationSpace = loop ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.stopAction = ParticleSystemStopAction.None;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
            var bursts = new List<ParticleSystem.Burst>();
            int burstMax = 0;
            foreach (var b in r.A("bursts") ?? new List<object>())
            {
                var d = (Dictionary<string, object>)b;
                var c = d.Floats("count") ?? new[] { 1f, 1f };
                short lo = (short)Mathf.RoundToInt(c[0]), hi = (short)Mathf.RoundToInt(c.Length > 1 ? c[1] : c[0]);
                bursts.Add(new ParticleSystem.Burst(d.F("t"), lo, hi));
                burstMax += hi;
            }
            emission.SetBursts(bursts.ToArray());
            main.maxParticles = r.I("maxParticles", Mathf.Max(4, burstMax + Mathf.CeilToInt(rate * life[1] * 1.3f) + 2));

            var s = r.O("shape");
            string type = s.S("type", "circle");
            var shape = ps.shape;
            shape.enabled = true;
            var vel = ps.velocityOverLifetime;
            if (type == "box")
            {
                var box = s.Floats("size") ?? new[] { 1f, 1f };
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(box[0], box.Length > 1 ? box[1] : box[0], 0f);
                main.startSpeed = 0f;
                var (x0, x1, y0, y1) = VelocityRange(angle, speed);
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(x0, x1);
                vel.y = new ParticleSystem.MinMaxCurve(y0, y1);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = Mathf.Max(0.01f, type == "edge" ? s.F("length", 1f) * 0.5f : s.F("radius", 0.05f));
                shape.radiusThickness = 1f;
                shape.arc = Mathf.Clamp(angle[1] - angle[0], 0.5f, 360f);
                shape.arcMode = ParticleSystemShapeMultiModeValue.Random;
                shape.rotation = new Vector3(0f, 0f, angle[0]);
                vel.enabled = false;
            }

            var sizeLife = ps.sizeOverLifetime;
            var sizeCurve = Curve(r.A("sizeOverLife"), out float sizeMul);
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(sizeMul, sizeCurve);

            var colourLife = ps.colorOverLifetime;
            colourLife.enabled = true;
            colourLife.color = new ParticleSystem.MinMaxGradient(Gradient(r.A("colorOverLife")));

            var rotLife = ps.rotationOverLifetime;
            rotLife.enabled = spin[0] != 0f || spin[1] != 0f;
            rotLife.z = new ParticleSystem.MinMaxCurve(spin[0] * Mathf.Deg2Rad, spin[1] * Mathf.Deg2Rad);

            float drag = r.F("drag");
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = drag > 0f;
            limit.limit = 1000f;
            limit.dampen = 0f;
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;

            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = material;
            pr.alignment = ParticleSystemRenderSpace.View;
            if (r.S("render") == "stretch")
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.lengthScale = 1f;
                pr.velocityScale = r.F("lengthScale", 0.1f);
                pr.cameraVelocityScale = 0f;
            }
            else pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.sortingLayerName = r.S("sortingLayer", "VFX");
            pr.sortingOrder = 0;
            pr.maxParticleSize = 2f;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        static float[] Pair(Dictionary<string, object> r, string key, float a, float? b = null)
        {
            var v = r.Floats(key);
            if (v == null || v.Length == 0) return new[] { a, b ?? a };
            return new[] { v[0], v.Length > 1 ? v[1] : v[0] };
        }

        // The box of velocities that covers every direction in the arc at every speed in the range.
        static (float, float, float, float) VelocityRange(float[] angle, float[] speed)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            for (int i = 0; i <= 16; i++)
            {
                float a = Mathf.Lerp(angle[0], angle[1], i / 16f) * Mathf.Deg2Rad;
                foreach (float v in speed)
                {
                    float x = Mathf.Cos(a) * v, y = Mathf.Sin(a) * v;
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                    y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                }
            }
            return (x0, x1, y0, y1);
        }

        // [[t, v], ...] as a curve with straight segments, scaled so its largest value is 1 (multiplier out).
        static AnimationCurve Curve(List<object> pairs, out float multiplier)
        {
            var pts = (pairs ?? new List<object>()).Select(p => (List<object>)p)
                .Select(p => new Vector2(Convert.ToSingle(p[0]), Convert.ToSingle(p[1]))).OrderBy(p => p.x).ToList();
            if (pts.Count == 0) pts.Add(new Vector2(0f, 1f));
            if (pts.Count == 1) pts.Add(new Vector2(1f, pts[0].y));
            multiplier = Mathf.Max(0.001f, pts.Max(p => p.y));
            var keys = new Keyframe[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                float v = pts[i].y / multiplier;
                float inT = i > 0 ? Slope(pts[i - 1], pts[i], multiplier) : 0f;
                float outT = i < pts.Count - 1 ? Slope(pts[i], pts[i + 1], multiplier) : 0f;
                keys[i] = new Keyframe(pts[i].x, v, i > 0 ? inT : outT, i < pts.Count - 1 ? outT : inT);
            }
            return new AnimationCurve(keys);
        }

        static float Slope(Vector2 a, Vector2 b, float m) => Mathf.Approximately(b.x, a.x) ? 0f : (b.y - a.y) / m / (b.x - a.x);

        static List<(float t, Color c)> Keys(List<object> pairs) =>
            (pairs ?? new List<object>()).Select(p => (List<object>)p)
                .Select(p => (Convert.ToSingle(p[0]), Palette.Hex((string)p[1]))).OrderBy(k => k.Item1).ToList();

        static Gradient Gradient(List<object> pairs)
        {
            var keys = Keys(pairs);
            if (keys.Count == 0) keys = new List<(float, Color)> { (0f, Color.white), (1f, new Color(1f, 1f, 1f, 0f)) };
            var g = new Gradient();
            g.SetKeys(keys.Take(8).Select(k => new GradientColorKey(new Color(k.c.r, k.c.g, k.c.b), k.t)).ToArray(),
                      keys.Take(8).Select(k => new GradientAlphaKey(k.c.a, k.t)).ToArray());
            return g;
        }

        // Neutral recipe colours (white or grey): a caller's tint decides the effect's colour.
        // The design VFX package (P4) says which effects take a colour from the caller: "ownerTint": true (the
        // ninja's colour) or a "tintParam" (an event colour, such as the telegraph glint). Its other effects keep
        // their own colours. Placeholder recipes have no such flag: neutral (white or grey) colours take a tint.
        static bool Tintable(Dictionary<string, object> r, bool fromDesign)
        {
            if (r.B("ownerTint") || !string.IsNullOrEmpty(r.S("tintParam"))) return true;
            return !fromDesign && Neutral(r);
        }

        static bool Neutral(Dictionary<string, object> r) =>
            Keys(r.A("colorOverLife")).All(k => Mathf.Max(k.c.r, k.c.g, k.c.b) - Mathf.Min(k.c.r, k.c.g, k.c.b) < 0.2f);
    }

    public class VfxTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(VfxBuilder.TextureFolder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}

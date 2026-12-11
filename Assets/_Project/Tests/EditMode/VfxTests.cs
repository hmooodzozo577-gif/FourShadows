using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FourShadows.VFX;
using NUnit.Framework;
using UnityEngine;

namespace FourShadows.Tests
{
    // B8: every effect id the game plays has a built prefab; looping effects are marked as loops (so Vfx never
    // pools them); every prefab has a particle system with a textured material on a real sorting layer.
    public class VfxTests
    {
        static VfxLibrary Library()
        {
            var lib = Resources.Load<VfxLibrary>("VfxLibrary");
            Assert.IsNotNull(lib, "Resources/VfxLibrary exists (FSMenu.BuildEverything -> VfxBuilder)");
            return lib;
        }

        // Ids in code, plus the ids the enemy and boss specs name (telegraphs, projectile hits, transitions).
        static HashSet<string> IdsUsed()
        {
            var ids = new HashSet<string>();
            // whole ids only, not prefixes such as "vfx_amb_", and not dictionary keys such as the QA scenario All["vfx_sheet"]
            var rx = new Regex("(?<!\\[)\"(vfx_[a-z0-9_]*[a-z0-9])\"");
            foreach (var f in Directory.GetFiles("Assets/_Project/Scripts", "*.cs", SearchOption.AllDirectories))
                foreach (Match m in rx.Matches(File.ReadAllText(f))) ids.Add(m.Groups[1].Value);
            var data = new Regex("\\b(vfx_[a-z0-9_]+)\\b");
            foreach (var f in new[] { "Assets/_Project/Data/Resources/Specs.asset", "Assets/_Project/Data/Resources/Balance.asset" })
                if (File.Exists(f))
                    foreach (Match m in data.Matches(File.ReadAllText(f))) ids.Add(m.Groups[1].Value);
            return ids;
        }

        [Test]
        public void EveryEffectIdUsed_HasAPrefab()
        {
            var have = new HashSet<string>(Library().effects.Where(e => e.prefab != null).Select(e => e.id));
            var missing = IdsUsed().Where(id => !have.Contains(id)).OrderBy(id => id).ToList();
            CollectionAssert.IsEmpty(missing, "effect ids with no prefab: " + string.Join(", ", missing));
        }

        [Test]
        public void LoopingEffects_AreMarkedAsLoops()
        {
            var lib = Library();
            foreach (var id in new[] { "vfx_lantern_flame", "vfx_hover", "vfx_amb_leaves", "vfx_amb_fireflies", "vfx_amb_dust_motes" })
            {
                var e = lib.effects.First(x => x.id == id);
                Assert.IsTrue(e.loop, id + " is a loop");
                Assert.IsTrue(e.prefab.GetComponent<ParticleSystem>().main.loop, id + " prefab loops");
            }
            Assert.IsFalse(lib.effects.First(x => x.id == "vfx_hit_spark").loop);
        }

        [Test]
        public void Prefabs_HaveATexturedMaterial_OnAKnownSortingLayer()
        {
            var layers = new HashSet<string>(SortingLayer.layers.Select(l => l.name));
            foreach (var e in Library().effects)
            {
                var ps = e.prefab.GetComponent<ParticleSystem>();
                Assert.IsNotNull(ps, e.id);
                Assert.IsFalse(ps.main.playOnAwake, e.id + " waits for Vfx.Play");
                var r = e.prefab.GetComponent<ParticleSystemRenderer>();
                Assert.IsNotNull(r.sharedMaterial, e.id + " material");
                Assert.IsNotNull(r.sharedMaterial.mainTexture, e.id + " texture");
                Assert.AreEqual("FourShadows/ParticleUnlit", r.sharedMaterial.shader.name, e.id + " shader");
                Assert.IsTrue(layers.Contains(r.sortingLayerName) && r.sortingLayerName != "Default", e.id + " sorting layer " + r.sortingLayerName);
            }
        }

        // Each one-shot effect, simulated to 40 % of its life, has particles of a visible size and opacity.
        [Test]
        public void OneShots_ShowVisibleParticles_AtFortyPercentOfTheirLife()
        {
            var report = new List<string>();
            var bad = new List<string>();
            foreach (var e in Library().effects.Where(x => !x.loop))
            {
                var go = Object.Instantiate(e.prefab);
                try
                {
                    var ps = go.GetComponent<ParticleSystem>();
                    float t = ps.main.startLifetime.constantMax * 0.4f;
                    ps.Simulate(t, true, true, true);
                    var parts = new ParticleSystem.Particle[ps.main.maxParticles];
                    int n = ps.GetParticles(parts);
                    float size = 0f, alpha = 0f;
                    for (int i = 0; i < n; i++)
                    {
                        size = Mathf.Max(size, parts[i].GetCurrentSize(ps));
                        alpha = Mathf.Max(alpha, parts[i].GetCurrentColor(ps).a / 255f);
                    }
                    Vector3 p = n > 0 ? parts[0].position : Vector3.zero;
                    report.Add($"{e.id}: n={n} size={size:0.00} alpha={alpha:0.00} pos0={p}");
                    if (n == 0 || size < 0.05f || alpha < 0.1f) bad.Add(e.id);
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
            Debug.Log("[VfxTests]\n" + string.Join("\n", report));
            CollectionAssert.IsEmpty(bad, "effects with no visible particles: " + string.Join(", ", bad) + "\n" + string.Join("\n", report));
        }

        [Test]
        public void NeutralEffects_AreTintable_ColouredOnesAreNot()
        {
            var lib = Library();
            // Design P4 flags: ownerTint (swap burst, dash trail) and tintParam (telegraph glint) take a colour.
            Assert.IsTrue(lib.effects.First(x => x.id == "vfx_swap_burst").tintable, "the swap burst takes the new ninja's colour");
            Assert.IsTrue(lib.effects.First(x => x.id == "vfx_dash_trail").tintable, "the dash trail takes the owner's colour");
            Assert.IsTrue(lib.effects.First(x => x.id == "vfx_telegraph_glint").tintable, "the glint takes the event colour (gold or enemy eye)");
            Assert.IsFalse(lib.effects.First(x => x.id == "vfx_hit_spark").tintable, "the design hit spark keeps its warm white");
            Assert.IsFalse(lib.effects.First(x => x.id == "vfx_slash_sword").tintable, "the sword slash keeps its blue");
            Assert.IsFalse(lib.effects.First(x => x.id == "vfx_stun_stars").tintable, "the stars keep their gold");
        }
    }
}

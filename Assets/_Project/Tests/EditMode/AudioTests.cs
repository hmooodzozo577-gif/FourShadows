using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FourShadows.Audio;
using NUnit.Framework;
using UnityEngine;

namespace FourShadows.Tests
{
    // B9: every cue id the game plays has a rendered clip, and the clips have the B9 format
    // (44.1 kHz; SFX mono, music and ambience stereo).
    public class AudioTests
    {
        static AudioLibrary Library()
        {
            var lib = Resources.Load<AudioLibrary>("AudioLibrary");
            Assert.IsNotNull(lib, "Resources/AudioLibrary exists (FSMenu.BuildEverything -> AudioImport)");
            return lib;
        }

        static HashSet<string> CueIdsInCode()
        {
            var ids = new HashSet<string>();
            var rx = new Regex("\"((?:sfx|mus|amb)_[a-z0-9_]+)\"");
            foreach (var f in Directory.GetFiles("Assets/_Project/Scripts", "*.cs", SearchOption.AllDirectories))
                foreach (Match m in rx.Matches(File.ReadAllText(f))) ids.Add(m.Groups[1].Value);
            foreach (var f in Directory.GetFiles("Assets/_Project/Data/Resources/Story", "*.json"))
                foreach (Match m in rx.Matches(File.ReadAllText(f))) ids.Add(m.Groups[1].Value);
            return ids;
        }

        [Test]
        public void EveryCueInCode_HasAClip()
        {
            var have = new HashSet<string>(Library().clips.Where(e => e.clip != null).Select(e => e.id));
            var missing = new List<string>();
            foreach (var id in CueIdsInCode())
            {
                bool ok = have.Contains(id) || have.Contains(id + "_1")
                          || (have.Contains(id + "_calm") && have.Contains(id + "_combat"))
                          || (have.Contains(id + "_phase12") && have.Contains(id + "_phase34"));
                if (!ok) missing.Add(id);
            }
            CollectionAssert.IsEmpty(missing, "cue ids with no rendered clip: " + string.Join(", ", missing));
        }

        [Test]
        public void LevelMusic_HasCalmAndCombatStems_AndBossHasTwoIntensities()
        {
            var have = new HashSet<string>(Library().clips.Select(e => e.id));
            Assert.IsTrue(have.Contains("mus_forest_explore_calm") && have.Contains("mus_forest_explore_combat"));
            Assert.IsTrue(have.Contains("mus_boss_finest_ninja_phase12") && have.Contains("mus_boss_finest_ninja_phase34"));
            Assert.IsTrue(have.Contains("amb_forest_dusk"));
            var calm = Library().clips.First(e => e.id == "mus_forest_explore_calm").clip;
            var combat = Library().clips.First(e => e.id == "mus_forest_explore_combat").clip;
            Assert.AreEqual(calm.samples, combat.samples, "stems are the same length, so they stay in sync");
        }

        [Test]
        public void Clips_Use44100Hz_SfxMono_MusicStereo()
        {
            foreach (var e in Library().clips)
            {
                Assert.AreEqual(44100, e.clip.frequency, e.id);
                int expected = e.id.StartsWith("sfx_") ? 1 : 2;
                Assert.AreEqual(expected, e.clip.channels, e.id + " channels");
            }
        }
    }
}

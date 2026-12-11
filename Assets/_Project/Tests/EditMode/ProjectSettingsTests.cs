using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FourShadows.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FourShadows.Tests
{
    // Project configuration from brief 7.1, B1 and B7, as ProjectSetup.Apply leaves it.
    public class ProjectSettingsTests
    {
        [Test]
        public void Player_MatchesBrief()
        {
            Assert.AreEqual("Four Shadows", PlayerSettings.productName);
            Assert.AreEqual(1920, PlayerSettings.defaultScreenWidth);
            Assert.AreEqual(1080, PlayerSettings.defaultScreenHeight);
            Assert.AreEqual(FullScreenMode.FullScreenWindow, PlayerSettings.fullScreenMode);
            Assert.AreEqual(ColorSpace.Linear, PlayerSettings.colorSpace);
        }

        [Test]
        public void InputHandling_IsInputSystemOnly()
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            Assert.AreEqual(1, so.FindProperty("activeInputHandler").intValue, "1 = Input System package only");
        }

        [Test]
        public void Physics_RunsAt60Hz()
        {
            Assert.AreEqual(1f / 60f, Time.fixedDeltaTime, 1e-6f);
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset")[0]);
            Assert.AreEqual(ProjectSetup.FixedTimestepCount, so.FindProperty("Fixed Timestep.m_Count").longValue);
            Assert.AreEqual(ProjectSetup.FixedTimestepRate, so.FindProperty("Fixed Timestep.m_Rate.m_Numerator").longValue);
        }

        [Test]
        public void EveryQualityLevel_HasVSyncAndUrp2D()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(ProjectSetup.PipelineAssetPath);
            Assert.IsNotNull(pipeline);
            Assert.AreSame(pipeline, GraphicsSettings.defaultRenderPipeline);
            Assert.IsInstanceOf<Renderer2DData>(new SerializedObject(pipeline).FindProperty("m_RendererDataList")
                .GetArrayElementAtIndex(0).objectReferenceValue);

            var levels = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0])
                .FindProperty("m_QualitySettings");
            Assert.Greater(levels.arraySize, 0);
            for (int i = 0; i < levels.arraySize; i++)
            {
                var level = levels.GetArrayElementAtIndex(i);
                string name = level.FindPropertyRelative("name").stringValue;
                Assert.AreEqual(1, level.FindPropertyRelative("vSyncCount").intValue, name + ": VSync");
                Assert.AreSame(pipeline, level.FindPropertyRelative("customRenderPipeline").objectReferenceValue, name + ": pipeline");
            }
        }

        [Test]
        public void SortingLayers_FollowB1_BackToFront()
        {
            var expected = new List<string> { "Default" };
            expected.AddRange(new[]
            {
                "Sky", "ParallaxFar", "ParallaxMid", "ParallaxNear", "LevelBack", "Level", "Props", "Pickups",
                "Enemies", "Player", "Projectiles", "VFX", "Foreground", "UI",
            });
            CollectionAssert.AreEqual(expected, SortingLayer.layers.Select(l => l.name));
        }

        [Test]
        public void Packages_AreOnlyTheApprovedOnes()
        {
            string manifest = File.ReadAllText(Path.Combine(BalanceImporter.ProjectRoot(), "Packages/manifest.json"));
            var packages = Regex.Matches(manifest, "\"(com\\.unity\\.[a-z0-9.\\-]+)\"\\s*:")
                .Cast<Match>().Select(m => m.Groups[1].Value)
                .Where(p => !p.StartsWith("com.unity.modules.")) // built-in engine modules, not downloads
                .ToArray();
            CollectionAssert.AreEquivalent(new[]
            {
                "com.unity.render-pipelines.universal", "com.unity.inputsystem", "com.unity.2d.tilemap",
                "com.unity.2d.tilemap.extras", "com.unity.2d.sprite", "com.unity.ugui", "com.unity.test-framework",
            }, packages, "brief 7.1 lists the approved packages");
        }

        [Test]
        public void Fonts_AreOpenFontLicence_AndNoEmojiSpritesShip()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ProjectSetup.TmpFontAssetPath));
            Assert.IsTrue(File.Exists(Path.Combine(BalanceImporter.ProjectRoot(), "Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt")),
                "the OFL licence must stay next to the font");
            Assert.IsFalse(AssetDatabase.IsValidFolder("Assets/TextMesh Pro/Resources/Sprite Assets"), "unused emoji sprites would ship from Resources");
        }
    }
}

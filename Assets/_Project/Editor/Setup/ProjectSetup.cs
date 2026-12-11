using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FourShadows.EditorTools
{
    // Idempotent project configuration (brief 7.1): URP 2D, player settings, quality, timing, sorting layers
    // (B1), TextMeshPro essentials (B7) and the input actions (D16). Called by FSMenu.BuildEverything.
    // Running it a second time changes nothing.
    public static class ProjectSetup
    {
        const string RenderingFolder = "Assets/_Project/Settings/Rendering";
        // In a Resources folder so the game can load the actions by name (InputHub).
        const string InputFolder = "Assets/_Project/Settings/Resources";
        const string OldInputAssetPath = "Assets/_Project/Settings/Input/FourShadowsControls.inputactions";
        const string RendererAssetPath = RenderingFolder + "/Renderer2D.asset";
        public const string PipelineAssetPath = RenderingFolder + "/UniversalRP_2D.asset";
        public const string InputAssetPath = InputFolder + "/FourShadowsControls.inputactions";

        // TextMeshPro essentials ship inside the com.unity.ugui package; importing them downloads nothing.
        public const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        public const string TmpFontAssetPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        const string TmpEssentialsPackage = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

        // Physics at 60 Hz. Unity 6 stores the fixed timestep as a count of ticks at a fixed rate.
        public const int FixedTimestepRate = 141120000;
        public const int FixedTimestepCount = FixedTimestepRate / 60; // 2352000 ticks = 1/60 s exactly

        // Brief B1, back to front. "Default" stays first because Unity requires it; nothing in the game uses it.
        public static readonly string[] SortingLayers =
        {
            "Sky", "ParallaxFar", "ParallaxMid", "ParallaxNear", "LevelBack", "Level", "Props", "Pickups",
            "Enemies", "Player", "Projectiles", "VFX", "Foreground", "UI",
        };

        public static void Apply()
        {
            EnsureFolders();
            var pipeline = ConfigureRenderPipeline();
            TidyUrpAssets();
            ConfigurePlayer();
            ConfigureQuality(pipeline);
            ConfigureTiming();
            ConfigureSortingLayers();
            ConfigurePhysicsLayers();
            ImportTextMeshProEssentials();
            ConfigureInput();
            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectSetup] Applied.");
        }

        // The folder layout from brief section 7.1. Unity needs every folder to exist as an asset folder.
        static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/_Project/Scripts/Core", "Assets/_Project/Scripts/Player", "Assets/_Project/Scripts/Ninja",
                "Assets/_Project/Scripts/Combat", "Assets/_Project/Scripts/Enemies", "Assets/_Project/Scripts/Bosses",
                "Assets/_Project/Scripts/Level", "Assets/_Project/Scripts/Pickups", "Assets/_Project/Scripts/Camera",
                "Assets/_Project/Scripts/UI", "Assets/_Project/Scripts/Audio", "Assets/_Project/Scripts/VFX",
                "Assets/_Project/Scripts/Cutscene", "Assets/_Project/Scripts/Data", "Assets/_Project/Scripts/QA",
                "Assets/_Project/Editor/Builders", "Assets/_Project/Editor/Importers", "Assets/_Project/Editor/Validation",
                "Assets/_Project/Editor/Evidence", "Assets/_Project/Editor/Setup",
                "Assets/_Project/Data",
                "Assets/_Project/Art/Characters", "Assets/_Project/Art/Enemies", "Assets/_Project/Art/Bosses",
                "Assets/_Project/Art/Tiles", "Assets/_Project/Art/Backgrounds", "Assets/_Project/Art/Props",
                "Assets/_Project/Art/UI", "Assets/_Project/Art/VFX", "Assets/_Project/Art/Story",
                "Assets/_Project/Audio/Music", "Assets/_Project/Audio/Ambience", "Assets/_Project/Audio/SFX",
                "Assets/_Project/Prefabs", "Assets/_Project/Scenes", "Assets/_Project/Fonts",
                "Assets/_Project/Settings/Resources", "Assets/_Project/Settings/Rendering",
                "Assets/_Project/Data/Resources", "Assets/_Project/Art/Resources",
                "Assets/_Project/Tests/EditMode", "Assets/_Project/Tests/PlayMode",
            };
            foreach (var f in folders) EnsureFolder(f);
        }

        // Creates the folder and any missing parents.
        public static void EnsureFolder(string assetFolder)
        {
            string[] parts = assetFolder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        // URP with the 2D Renderer, set up by script because the template cannot be chosen from the command line.
        static UniversalRenderPipelineAsset ConfigureRenderPipeline()
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<Renderer2DData>(RendererAssetPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<Renderer2DData>();
                AssetDatabase.CreateAsset(rendererData, RendererAssetPath);
            }

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            if (pipeline == null)
            {
                pipeline = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
                AssetDatabase.CreateAsset(pipeline, PipelineAssetPath);
            }

            var so = new SerializedObject(pipeline);
            var list = so.FindProperty("m_RendererDataList");
            if (list == null) throw new System.InvalidOperationException("URP asset has no m_RendererDataList; check the URP version");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = rendererData;
            so.FindProperty("m_DefaultRendererIndex").intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();

            GraphicsSettings.defaultRenderPipeline = pipeline;
            EditorUtility.SetDirty(rendererData);
            EditorUtility.SetDirty(pipeline);
            return pipeline;
        }

        // URP creates its global settings and default volume profile in the Assets root on first use.
        // Move them into the project's settings folder; GUIDs stay the same, so references keep working.
        static void TidyUrpAssets()
        {
            MoveIfPresent("Assets/UniversalRenderPipelineGlobalSettings.asset", RenderingFolder + "/UniversalRP_GlobalSettings.asset");
            MoveIfPresent("Assets/DefaultVolumeProfile.asset", RenderingFolder + "/DefaultVolumeProfile.asset");
        }

        static void MoveIfPresent(string from, string to)
        {
            if (AssetDatabase.LoadMainAssetAtPath(from) == null) return;
            string error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error)) Debug.LogWarning("[ProjectSetup] Could not move " + from + ": " + error);
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.productName = "Four Shadows";
            PlayerSettings.companyName = "Mohammed Ziyad";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = false;
            // Linear colour space, as in Unity's URP 2D template: 2D lights and particles blend correctly.
            if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
            // Active input handling: 0 = Input Manager (old), 1 = Input System package (new), 2 = both.
            SetProjectSettingInt("ProjectSettings/ProjectSettings.asset", "activeInputHandler", 1);
        }

        // Every quality level gets VSync on (brief 7.1) and the URP 2D asset, so no level falls back to other settings.
        static void ConfigureQuality(RenderPipelineAsset pipeline)
        {
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.vSyncCount = 1;
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        // Physics at 60 Hz (brief 7.1). Written as the exact tick count; a float write would not reach this field.
        static void ConfigureTiming()
        {
            var so = new SerializedObject(LoadSettings("ProjectSettings/TimeManager.asset"));
            var count = so.FindProperty("Fixed Timestep.m_Count");
            var rate = so.FindProperty("Fixed Timestep.m_Rate.m_Numerator");
            var denominator = so.FindProperty("Fixed Timestep.m_Rate.m_Denominator");
            if (count == null || rate == null || denominator == null)
            {
                throw new System.MissingFieldException("TimeManager.asset has no rational Fixed Timestep; check the Unity version");
            }

            rate.longValue = FixedTimestepRate;
            denominator.longValue = 1;
            count.longValue = FixedTimestepCount;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Sorting layers from brief B1. Existing layers keep their ids, so renderers that use them stay on them.
        static void ConfigureSortingLayers()
        {
            var so = new SerializedObject(LoadSettings("ProjectSettings/TagManager.asset"));
            var layers = so.FindProperty("m_SortingLayers");
            var ids = new Dictionary<string, long>();
            for (int i = 0; i < layers.arraySize; i++)
            {
                var e = layers.GetArrayElementAtIndex(i);
                ids[e.FindPropertyRelative("name").stringValue] = e.FindPropertyRelative("uniqueID").longValue;
            }

            var wanted = new List<string> { "Default" };
            wanted.AddRange(SortingLayers);
            layers.arraySize = wanted.Count;
            for (int i = 0; i < wanted.Count; i++)
            {
                var e = layers.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("name").stringValue = wanted[i];
                e.FindPropertyRelative("uniqueID").longValue =
                    wanted[i] == "Default" ? 0 : ids.TryGetValue(wanted[i], out long id) ? id : StableId(wanted[i]);
                var locked = e.FindPropertyRelative("locked");
                if (locked.propertyType == SerializedPropertyType.Boolean) locked.boolValue = false;
                else locked.intValue = 0;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Physics layer names for the Editor. The game uses the numbers in Layers, never the names.
        static void ConfigurePhysicsLayers()
        {
            var so = new SerializedObject(LoadSettings("ProjectSettings/TagManager.asset"));
            var layers = so.FindProperty("layers");
            foreach (var (layer, name) in FourShadows.Core.Layers.Named)
                layers.GetArrayElementAtIndex(layer).stringValue = name;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // FNV-1a hash of the name: the same layer always gets the same id, so a rebuild gives the same file.
        static long StableId(string name)
        {
            uint hash = 2166136261;
            foreach (char c in name) { hash ^= c; hash *= 16777619; }
            return hash == 0 ? 1 : hash;
        }

        // TextMeshPro essentials (brief 7.3: uGUI with TextMeshPro). Liberation Sans (SIL OFL 1.1) is the
        // stand-in font until the design's OFL fonts arrive (B7), so no Windows system font ships.
        // Not unpacked: the EmojiOne sprites (unused, and they would ship from Resources) and the HDRP
        // shader graphs (this project uses URP).
        static void ImportTextMeshProEssentials()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath) == null)
            {
                string package = Path.GetFullPath(TmpEssentialsPackage);
                if (!File.Exists(package)) throw new FileNotFoundException("TMP Essential Resources not found", package);
                var written = UnityPackageExtractor.Extract(package, BalanceImporter.ProjectRoot(), path =>
                    !path.StartsWith("Assets/TextMesh Pro/Sprites") &&
                    !path.StartsWith("Assets/TextMesh Pro/Resources/Sprite Assets") &&
                    !path.Contains("HDRP"));
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("[ProjectSetup] Unpacked " + written.Count + " TextMeshPro essential files.");
            }

            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            if (settings == null) throw new FileNotFoundException("TMP Settings missing after import", TmpSettingsPath);

            // The default sprite asset pointed at the EmojiOne sprites that were left out; clear the reference.
            var so = new SerializedObject(settings);
            var sprite = so.FindProperty("m_defaultSpriteAsset");
            if (sprite != null)
            {
                sprite.objectReferenceValue = null;
                if (so.ApplyModifiedPropertiesWithoutUndo()) EditorUtility.SetDirty(settings);
            }

            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontAssetPath) == null)
            {
                throw new FileNotFoundException("TMP font asset missing", TmpFontAssetPath);
            }
        }

        // Actions from D16 (keyboard, mouse and gamepad). Gameplay code reads these actions by name.
        // Created once: the action ids inside the file must stay stable for references to them.
        // InputActionsTests checks that every D16 binding is present.
        static void ConfigureInput()
        {
            // M0 kept the asset in Settings/Input; MoveAsset keeps its GUID.
            if (AssetDatabase.LoadMainAssetAtPath(OldInputAssetPath) != null && AssetDatabase.LoadMainAssetAtPath(InputAssetPath) == null)
            {
                string error = AssetDatabase.MoveAsset(OldInputAssetPath, InputAssetPath);
                if (!string.IsNullOrEmpty(error)) throw new IOException("Could not move the input asset: " + error);
            }
            if (AssetDatabase.IsValidFolder("Assets/_Project/Settings/Input") &&
                AssetDatabase.FindAssets("", new[] { "Assets/_Project/Settings/Input" }).Length == 0)
                AssetDatabase.DeleteAsset("Assets/_Project/Settings/Input");

            string fullPath = Path.Combine(BalanceImporter.ProjectRoot(), InputAssetPath);
            if (File.Exists(fullPath) && AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath) != null) return;

            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "FourShadowsControls";
            var gameplay = new InputActionMap("Gameplay");

            var move = gameplay.AddAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Left", "<Keyboard>/a")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Left", "<Gamepad>/dpad/left")
                .With("Right", "<Keyboard>/d")
                .With("Right", "<Keyboard>/rightArrow")
                .With("Right", "<Gamepad>/dpad/right")
                .With("Down", "<Keyboard>/s")
                .With("Down", "<Keyboard>/downArrow")
                .With("Down", "<Gamepad>/dpad/down");
            move.AddBinding("<Gamepad>/leftStick");

            var jump = gameplay.AddAction("Jump", InputActionType.Button);
            jump.AddBinding("<Keyboard>/space");
            jump.AddBinding("<Gamepad>/buttonSouth");

            var attack = gameplay.AddAction("Attack", InputActionType.Button);
            attack.AddBinding("<Keyboard>/j");
            attack.AddBinding("<Mouse>/leftButton");
            attack.AddBinding("<Gamepad>/buttonWest");

            var special = gameplay.AddAction("Special", InputActionType.Button);
            special.AddBinding("<Keyboard>/k");
            special.AddBinding("<Mouse>/rightButton");
            special.AddBinding("<Gamepad>/buttonNorth");
            special.AddBinding("<Gamepad>/rightShoulder");

            var reload = gameplay.AddAction("Reload", InputActionType.Button);
            reload.AddBinding("<Keyboard>/r");
            reload.AddBinding("<Gamepad>/buttonEast");

            var pause = gameplay.AddAction("Pause", InputActionType.Button);
            pause.AddBinding("<Keyboard>/escape");
            pause.AddBinding("<Gamepad>/start");

            asset.AddActionMap(gameplay);
            File.WriteAllText(fullPath, asset.ToJson());
            AssetDatabase.ImportAsset(InputAssetPath);
        }

        static Object LoadSettings(string path)
        {
            var objects = AssetDatabase.LoadAllAssetsAtPath(path);
            if (objects == null || objects.Length == 0) throw new FileNotFoundException("Project settings asset not found: " + path);
            return objects[0];
        }

        // Writes one serialized field of a ProjectSettings asset that has no public API in Unity 6.
        static void SetProjectSettingInt(string path, string property, int value)
        {
            var so = new SerializedObject(LoadSettings(path));
            var prop = so.FindProperty(property);
            if (prop == null) throw new System.MissingFieldException(path + " has no field " + property);
            prop.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

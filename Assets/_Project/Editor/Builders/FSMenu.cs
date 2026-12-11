using FourShadows.Core;
using FourShadows.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FourShadows.EditorTools
{
    // Rebuilds the project's generated parts in one batch command, so the result is reproducible (brief 7.2):
    //   Unity.exe -batchmode -nographics -projectPath <project> -executeMethod FourShadows.EditorTools.FSMenu.BuildEverything
    // Steps: project setup, balance and spec import, audio library, VFX prefabs, missing scenes, build settings.
    // Running it twice changes nothing.
    // Scenes are only created when missing, so work done on them in the Editor is never overwritten.
    // RebuildScenes regenerates them from code on purpose (it discards Editor changes to those scenes).
    public static class FSMenu
    {
        public const string ScenesFolder = "Assets/_Project/Scenes";

        // Colours from brief B2.
        static readonly Color Ink = new Color32(0x0B, 0x0D, 0x13, 0xFF);
        static readonly Color InkBack = new Color32(0x1C, 0x22, 0x30, 0xFF);
        static readonly Color Paper = new Color32(0xEF, 0xE6, 0xD2, 0xFF);
        static readonly Color Gold = new Color32(0xE6, 0xC1, 0x5A, 0xFF);

        public static string ScenePath(string sceneName) => ScenesFolder + "/" + sceneName + ".unity";

        [MenuItem("Four Shadows/Build Everything")]
        public static void BuildEverything()
        {
            Batch.Run("FSMenu.BuildEverything", () =>
            {
                ProjectSetup.Apply();
                FontImporter.Import();
                DesignArtImporter.Import();
                BalanceImporter.ImportToAsset();
                SpecImporter.ImportToAsset();
                AudioImport.ImportToLibrary();
                VfxBuilder.Build();
                BuildScenes(overwrite: false);
                AssetDatabase.SaveAssets();
            });
        }

        // Fonts and art from the design packages only (Tools/art/copy_fonts.py and build_design_art.py first).
        public static void ImportDesign()
        {
            Batch.Run("FSMenu.ImportDesign", () =>
            {
                FontImporter.Import();
                DesignArtImporter.Import();
                AssetDatabase.SaveAssets();
            });
        }

        [MenuItem("Four Shadows/Rebuild Scenes From Code")]
        public static void RebuildScenes()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Rebuild scenes",
                    "Regenerate Boot, Title and MainMenu from code? Changes made to them in the Editor will be lost.",
                    "Rebuild", "Cancel"))
                return;
            Batch.Run("FSMenu.RebuildScenes", () =>
            {
                BuildScenes(overwrite: true);
                AssetDatabase.SaveAssets();
            });
        }

        public static void BuildScenes(bool overwrite)
        {
            ProjectSetup.EnsureFolder(ScenesFolder);
            BuildScene(GameFlow.Boot, BuildBootScene, overwrite);
            BuildScene(GameFlow.Title, BuildTitleScene, overwrite);
            BuildScene(GameFlow.MainMenu, BuildMainMenuScene, overwrite);
            ImportStory("cutscene_opening");
            BuildScene(GameFlow.CutsceneOpening, BuildCutsceneScene, overwrite);
            BuildScene(GameFlow.EndOfDemo, p => BuildShellScene(p, ShellScreen.Kind.EndOfDemo), overwrite);
            BuildScene(GameFlow.Credits, p => BuildShellScene(p, ShellScreen.Kind.Credits), overwrite);
            BuildLevelScene("L0_gym", GameFlow.Gym, fullRules: false, overwrite);
            BuildLevelScene("L1_forest", GameFlow.Forest, fullRules: true, overwrite);

            // Brief 7.2 order; the Gym stays last (QA and tests load it by name).
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath(GameFlow.Boot), true),
                new EditorBuildSettingsScene(ScenePath(GameFlow.Title), true),
                new EditorBuildSettingsScene(ScenePath(GameFlow.MainMenu), true),
                new EditorBuildSettingsScene(ScenePath(GameFlow.CutsceneOpening), true),
                new EditorBuildSettingsScene(ScenePath(GameFlow.Forest), true),
                new EditorBuildSettingsScene(ScenePath(GameFlow.EndOfDemo), true),
                new EditorBuildSettingsScene(ScenePath(GameFlow.Credits), true),
                new EditorBuildSettingsScene(ScenePath(GameFlow.Gym), true),
            };
        }

        // Story files (B10) are copied from the handoff into Resources/Story as TextAssets.
        public static void ImportStory(string id)
        {
            string src = Handoff.Resolve("story/" + id + ".json");
            if (src == null) throw new System.IO.FileNotFoundException("story/" + id + ".json is in neither the handoff nor the placeholders");
            string folder = "Assets/_Project/Data/Resources/Story";
            ProjectSetup.EnsureFolder(folder);
            string dst = System.IO.Path.Combine(BalanceImporter.ProjectRoot(), folder, id + ".json");
            string text = System.IO.File.ReadAllText(src);
            if (!System.IO.File.Exists(dst) || System.IO.File.ReadAllText(dst) != text)
            {
                System.IO.File.WriteAllText(dst, text);
                AssetDatabase.ImportAsset(folder + "/" + id + ".json");
            }
            Debug.Log("[FSMenu] Story " + id + " from " + Handoff.Describe(src));
        }

        static void BuildCutsceneScene(string path)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            new GameObject("Cutscene", typeof(FourShadows.Cutscene.CutscenePlayer));
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            EditorSceneManager.SaveScene(scene, path);
        }

        static void BuildShellScene(string path, ShellScreen.Kind kind)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            var go = new GameObject(kind.ToString(), typeof(ShellScreen));
            go.GetComponent<ShellScreen>().kind = kind;
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            EditorSceneManager.SaveScene(scene, path);
        }

        // Level scenes are generated from their map files. They are rebuilt when the map, its meta file or the
        // builder changes (a hash of the three is kept next to the scene), so an unchanged level is not rewritten.
        public static void BuildLevelScene(string levelId, string sceneName, bool fullRules, bool overwrite)
        {
            string path = ScenePath(sceneName);
            string stampPath = System.IO.Path.Combine(BalanceImporter.ProjectRoot(), ScenesFolder, sceneName + ".build.txt");
            var (_, _, mapPath, metaPath) = LevelBuilder.Load(levelId);
            string stamp = LevelBuilder.Version + "|" + Hash(System.IO.File.ReadAllText(mapPath) + "|" + System.IO.File.ReadAllText(metaPath));
            bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;
            if (!overwrite && exists && System.IO.File.Exists(stampPath) && System.IO.File.ReadAllText(stampPath).Trim() == stamp)
            {
                Debug.Log("[FSMenu] Level scene up to date: " + path);
                return;
            }
            LevelBuilder.Build(levelId, path, fullRules);
            System.IO.File.WriteAllText(stampPath, stamp + "\n");
            Debug.Log("[FSMenu] Generated level scene " + path);
        }

        static string Hash(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text.Replace("\r", "")));
                return System.BitConverter.ToString(bytes, 0, 12).Replace("-", "").ToLowerInvariant();
            }
        }

        static void BuildScene(string sceneName, System.Action<string> build, bool overwrite)
        {
            string path = ScenePath(sceneName);
            if (!overwrite && AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
            {
                Debug.Log("[FSMenu] Kept existing scene " + path);
                return;
            }
            build(path);
            Debug.Log("[FSMenu] Generated scene " + path);
        }

        static void BuildBootScene(string path)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            new GameObject("BootLoader", typeof(BootLoader));
            EditorSceneManager.SaveScene(scene, path);
        }

        static void BuildTitleScene(string path)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            var canvas = CreateCanvas();
            CreateBackdrop(canvas.transform, 0.35f);
            CreateLogo(canvas.transform, "FOUR SHADOWS", 120, new Vector2(0, 120), new Vector2(1600, 200), 1100f);
            CreateText(canvas.transform, "PressAnyKey", "Press any key", 48, new Vector2(0, -440), new Vector2(1000, 90), Gold);
            new GameObject("TitleScreen", typeof(TitleScreen));
            EditorSceneManager.SaveScene(scene, path);
        }

        static void BuildMainMenuScene(string path)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            var canvas = CreateCanvas();
            CreateBackdrop(canvas.transform, 0.62f);
            CreateLogo(canvas.transform, "FOUR SHADOWS", 96, new Vector2(0, 360), new Vector2(1600, 160), 620f);
            var play = CreateButton(canvas.transform, "PlayButton", "Play", new Vector2(0, 170));
            var settings = CreateButton(canvas.transform, "SettingsButton", "Settings", new Vector2(0, 80));
            var credits = CreateButton(canvas.transform, "CreditsButton", "Credits", new Vector2(0, -10));
            var quit = CreateButton(canvas.transform, "QuitButton", "Quit", new Vector2(0, -100));
            var banner = CreateText(canvas.transform, "Banner", "", 32, new Vector2(0, -330), new Vector2(1400, 80), Gold);
            LinkVertically(play, settings, credits, quit);

            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.GetComponent<EventSystem>().firstSelectedGameObject = play.gameObject;

            var root = new GameObject("MainMenu", typeof(MainMenuStub));
            var so = new SerializedObject(root.GetComponent<MainMenuStub>());
            so.FindProperty("playButton").objectReferenceValue = play;
            so.FindProperty("settingsButton").objectReferenceValue = settings;
            so.FindProperty("creditsButton").objectReferenceValue = credits;
            so.FindProperty("quitButton").objectReferenceValue = quit;
            so.FindProperty("banner").objectReferenceValue = banner;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, path);
        }

        static void CreateCamera()
        {
            var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            go.tag = "MainCamera";
            go.transform.position = new Vector3(0, 0, -10);
            var cam = go.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6f; // brief B1: orthographic size 6 = 12 units tall
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Ink;
        }

        // Screen-space overlay canvas, scaled to the 1920x1080 reference resolution (brief B1).
        static Canvas CreateCanvas()
        {
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        // The key art behind the menu, under a dark veil so the menu stays readable (design P7a key art).
        static void CreateBackdrop(Transform parent, float veil)
        {
            if (!VFX.Art.Has("keyart_main_1920x1080")) return;
            var art = new GameObject("KeyArt", typeof(RectTransform), typeof(Image));
            art.transform.SetParent(parent, false);
            var rt = (RectTransform)art.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = art.GetComponent<Image>();
            img.sprite = VFX.Art.Sprite("keyart_main_1920x1080");
            img.raycastTarget = false;
            var dim = new GameObject("Veil", typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(parent, false);
            var drt = (RectTransform)dim.transform;
            drt.anchorMin = Vector2.zero;
            drt.anchorMax = Vector2.one;
            drt.offsetMin = drt.offsetMax = Vector2.zero;
            var d = dim.GetComponent<Image>();
            d.color = new Color(Ink.r, Ink.g, Ink.b, veil);
            d.raycastTarget = false;
        }

        // The design logo (light ink, for dark backgrounds), Arabic or English with the language; the title text
        // when the art is missing.
        static void CreateLogo(Transform parent, string fallbackText, int size, Vector2 position, Vector2 extent, float logoWidth)
        {
            if (!VFX.Art.Has("logo_light"))
            {
                CreateText(parent, "Logo", fallbackText, size, position, extent, Paper);
                return;
            }
            var go = new GameObject("Logo", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = new Vector2(logoWidth, logoWidth * 420f / 1200f);
            var img = go.GetComponent<Image>();
            img.sprite = VFX.Art.Sprite("logo_light");
            img.preserveAspect = true;
            img.raycastTarget = false;
            go.AddComponent<LocLogo>().Init("logo_light", "logo_ar_light");   // the Arabic logo in Arabic
        }

        static TextMeshProUGUI CreateText(Transform parent, string name, string value, int size, Vector2 position, Vector2 extent, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = extent;

            var text = go.GetComponent<TextMeshProUGUI>();
            // The design fonts (B7): Bebas Neue for display sizes and buttons, Inter for the rest.
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontImporter.AssetPath(size >= 36 ? "BebasNeue SDF" : "Inter SDF"))
                ?? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ProjectSetup.TmpFontAssetPath);
            text.text = value;
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            go.AddComponent<LocText>();   // follows the game language (starts from the text above)
            return text;
        }

        static Button CreateButton(Transform parent, string name, string label, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(420, 72);
            go.GetComponent<Image>().color = Color.white;

            // Selected and hover states use the gold highlight from B2, so keyboard and gamepad focus is visible.
            var button = go.GetComponent<Button>();
            var colours = button.colors;
            colours.normalColor = InkBack;
            colours.highlightedColor = Color.Lerp(InkBack, Gold, 0.35f);
            colours.selectedColor = Color.Lerp(InkBack, Gold, 0.35f);
            colours.pressedColor = Color.Lerp(InkBack, Gold, 0.6f);
            colours.disabledColor = new Color(InkBack.r, InkBack.g, InkBack.b, 0.5f);
            colours.colorMultiplier = 1f;
            button.colors = colours;
            if (VFX.Art.Has("ui_button_normal"))
            {
                var img = go.GetComponent<Image>();
                img.sprite = VFX.Art.Sprite("ui_button_normal");
                img.type = Image.Type.Sliced;
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState
                {
                    highlightedSprite = VFX.Art.Sprite("ui_button_selected"),
                    selectedSprite = VFX.Art.Sprite("ui_button_selected"),
                    pressedSprite = VFX.Art.Sprite("ui_button_pressed"),
                    disabledSprite = VFX.Art.Sprite("ui_button_disabled"),
                };
            }

            CreateText(go.transform, name + "Label", label, 36, Vector2.zero, new Vector2(420, 72), Paper);
            return button;
        }

        // Explicit up/down navigation between the menu buttons, wrapping at both ends.
        static void LinkVertically(params Button[] buttons)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                var nav = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = buttons[(i - 1 + buttons.Length) % buttons.Length],
                    selectOnDown = buttons[(i + 1) % buttons.Length],
                };
                buttons[i].navigation = nav;
            }
        }
    }
}

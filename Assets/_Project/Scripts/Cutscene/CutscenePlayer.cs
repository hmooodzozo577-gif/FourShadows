using System.Collections;
using System.Collections.Generic;
using FourShadows.Audio;
using FourShadows.Core;
using FourShadows.Data;
using FourShadows.UI;
using FourShadows.VFX;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FourShadows.Cutscene
{
    // Plays story/<id>.json (B10): one panel after another with a camera move from "from" to "to"
    // ([x offset as a fraction of the width, y offset, zoom]), layers moving at their own parallax factor,
    // the panel's line of text typed out, timed sound effects and an ink-wipe transition.
    // Until the panel SVGs exist, each panel is composed from programmer-art shapes in the same three
    // groups (bg, chars, fg). Esc or Start skips the whole cutscene; any other key ends the current panel.
    public class CutscenePlayer : MonoBehaviour
    {
        public string storyId = "cutscene_opening";
        public string nextScene = GameFlow.Forest;

        class Panel
        {
            public string id, text, transitionOut;
            public float duration;
            public Vector3 from, to;
            public string ease;
            public Dictionary<string, float> parallax = new Dictionary<string, float>();
            public List<(float t, string id)> sfx = new List<(float, string)>();
        }

        public static bool Skipped { get; private set; }
        public int PanelIndex { get; private set; } = -1;

        Camera cam;
        Transform stage;
        TextMeshProUGUI caption;
        Image wipe;
        bool skip, next;
        const float CamSize = 6f;

        void Start()
        {
            TimeController.ResetAll();
            Skipped = false;
            cam = Camera.main;
            cam.orthographic = true;
            cam.orthographicSize = CamSize;
            cam.backgroundColor = Color.black;
            var canvas = UiKit.Canvas("CutsceneCanvas", 10, transform);
            var band = UiKit.Image("TextBand", canvas.transform, UiKit.Sprite1, new Color(0f, 0f, 0f, 0.55f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1920f, 190f));
            caption = UiKit.Text("Caption", band.transform, "", 40f, Palette.Paper, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 150f));
            caption.textWrappingMode = TextWrappingModes.Normal;
            UiKit.Text("Hint", canvas.transform, "Esc / Start: skip     any key: next", 24f, new Color(1f, 1f, 1f, 0.55f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(700f, 40f), TextAlignmentOptions.Right);
            wipe = UiKit.Stretch("Wipe", canvas.transform).gameObject.AddComponent<Image>();
            wipe.sprite = UiKit.Sprite1;
            wipe.color = Color.black;
            StartCoroutine(Play());
        }

        List<Panel> Load(out string music)
        {
            music = null;
            var list = new List<Panel>();
            var asset = Resources.Load<TextAsset>("Story/" + storyId);
            if (asset == null) { Debug.LogWarning("[Cutscene] Story/" + storyId + " is missing"); return list; }
            var root = Json.ParseObject(asset.text);
            music = root.S("music");
            foreach (var o in root.A("panels"))
            {
                var d = (Dictionary<string, object>)o;
                var cam = d.O("camera");
                var p = new Panel
                {
                    id = d.S("id"), text = d.S("text", ""), duration = d.F("duration", 4f), transitionOut = d.S("transitionOut"),
                    from = V3(cam?.Floats("from"), new Vector3(0, 0, 1)), to = V3(cam?.Floats("to"), new Vector3(0, 0, 1)),
                    ease = cam != null ? cam.S("ease", "inOut") : "inOut",
                };
                foreach (var l in d.A("layers") ?? new List<object>())
                {
                    var ld = (Dictionary<string, object>)l;
                    p.parallax[ld.S("group")] = ld.F("parallax", 1f);
                }
                foreach (var s in d.A("sfx") ?? new List<object>())
                {
                    var sd = (Dictionary<string, object>)s;
                    p.sfx.Add((sd.F("t"), sd.S("id")));
                }
                list.Add(p);
            }
            return list;
        }

        static Vector3 V3(float[] f, Vector3 fallback) => f != null && f.Length >= 3 ? new Vector3(f[0], f[1], f[2]) : fallback;

        IEnumerator Play()
        {
            var panels = Load(out string music);
            Debug.Log($"[Cutscene] {storyId}: {panels.Count} panels");
            if (!string.IsNullOrEmpty(music)) AudioManager.PlayMusic(music);
            for (int i = 0; i < panels.Count && !skip; i++)
            {
                PanelIndex = i;
                var p = panels[i];
                if (stage != null) Destroy(stage.gameObject);
                stage = new GameObject("Panel_" + p.id).transform;
                var groups = CutsceneArt.Build(p.id, stage);
                Loc.ApplyRaw(caption, "");
                string line = Loc.T(p.text);
                next = false;
                float t = 0f;
                int sfxNext = 0;
                Debug.Log($"[Cutscene] panel {p.id}: {p.text}");
                while (t < p.duration && !skip && !next)
                {
                    float k = Ease(Mathf.Clamp01(t / p.duration), p.ease);
                    var c = Vector3.Lerp(p.from, p.to, k);
                    float width = CamSize * 2f * cam.aspect;
                    var offset = new Vector2(c.x * width, c.y * CamSize * 2f);
                    cam.orthographicSize = CamSize / Mathf.Max(0.1f, c.z);
                    foreach (var g in groups)
                    {
                        float f = p.parallax.TryGetValue(g.Key, out var pf) ? pf : g.Key == "fg" ? 1.3f : g.Key == "bg" ? 0.3f : 1f;
                        g.Value.localPosition = -(Vector3)(offset * f);
                    }
                    wipe.color = new Color(0f, 0f, 0f, Mathf.Clamp01(1f - t / 0.35f));
                    int chars = Mathf.Min(line.Length, Mathf.FloorToInt(t * 45f));
                    Loc.ApplyRaw(caption, line.Substring(0, chars));
                    while (sfxNext < p.sfx.Count && p.sfx[sfxNext].t <= t) Sfx.PlayUi(p.sfx[sfxNext++].id);
                    t += Time.unscaledDeltaTime;
                    yield return null;
                    ReadKeys(t);
                }
                Loc.ApplyRaw(caption, line);
                if (skip) break;
                yield return Wipe(p.transitionOut == "ink_wipe" ? 0.35f : 0.2f);
            }
            Skipped = skip;
            Debug.Log(skip ? "[Cutscene] skipped" : "[Cutscene] finished");
            if (skip) yield return Wipe(0.25f);
            SceneManager.LoadScene(nextScene);
        }

        void ReadKeys(float t)
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            if ((k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.startButton.wasPressedThisFrame)) { skip = true; return; }
            if (t < 0.4f) return;
            bool any = (k != null && k.anyKey.wasPressedThisFrame) || (g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame))
                       || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
            if (any) next = true;
        }

        // Tests and the QA run can skip it.
        public void Skip() => skip = true;

        IEnumerator Wipe(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                wipe.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t / seconds));
                yield return null;
            }
        }

        static float Ease(float x, string ease) => ease switch
        {
            "linear" => x,
            "in" => x * x,
            "out" => 1f - (1f - x) * (1f - x),
            _ => x * x * (3f - 2f * x),
        };
    }
}

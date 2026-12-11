using System.Collections;
using System.Collections.Generic;
using FourShadows.Audio;
using FourShadows.Core;
using FourShadows.Data;
using FourShadows.Level;
using FourShadows.Ninja;
using FourShadows.VFX;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FourShadows.UI
{
    // The HUD (B7), built from code at 1920x1080: top left the active ninja's portrait, HP bar and special
    // indicator (Sword dash ring, Smoke 3 charge pips, Guns 6 ammo pips and a grenade ring, Giant guard
    // meter); top right the squad in the fixed order Sword, Smoke, Guns, Giant, the active one lit and the
    // fallen crossed out (the queue order is never shown, D1); top centre, between the two, the boss bar with
    // four phase segments; centre the banners. Each ninja also has its own icon shape, so colour is never the only signal.
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }

        Canvas canvas;
        RectTransform root;
        Image portraitRim, portraitIcon, hpFill, hpLag;
        TextMeshProUGUI nameText, hpText, specialLabel;
        RectTransform specialRoot;
        readonly List<Image> pips = new List<Image>();
        Image ring, guardFill;
        readonly Dictionary<string, (Image bg, Image icon, Image crossA, Image crossB)> squadIcons = new Dictionary<string, (Image, Image, Image, Image)>();
        RectTransform bossRoot;
        Image bossFill;
        TextMeshProUGUI bossName;
        Banner banner;
        string shownNinja;
        float lagHp = 1f;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            Build();
            var squad = SquadManager.Instance;
            if (squad != null)
            {
                squad.ActiveChanged += _ => RefreshSquad();
                squad.NinjaFell += OnFell;
                squad.MissionFailedStarted += () => banner.Show("MISSION FAILED", "The squad has fallen", Palette.Vermilion, Balance.Values.lifeSwap.missionFailedRealSeconds);
            }
            var level = LevelDirector.Instance;
            if (level != null)
            {
                level.CheckpointLit += c => banner.Show("CHECKPOINT", Loc.F("Lantern {0} of 3 lit", c.index), Palette.Gold, 1.6f);
                if (!string.IsNullOrEmpty(level.levelName)) banner.Show(Loc.T(level.levelName).ToUpperInvariant(), null, Palette.Paper, 2.4f);
            }
            HideBoss();
        }

        void Build()
        {
            canvas = UiKit.Canvas("HUD", 10, transform);
            root = UiKit.Stretch("Root", canvas.transform);
            var tl = new Vector2(0f, 1f);

            // Portrait and name.
            UiKit.Image("PortraitBack", root, ShapeArt.Circle(1f), new Color(0f, 0f, 0f, 0.55f), tl, tl, new Vector2(36f, -30f), new Vector2(136f, 136f));
            portraitRim = UiKit.Image("PortraitRim", root, ShapeArt.Ring(1f, 0.06f), Color.white, tl, tl, new Vector2(36f, -30f), new Vector2(136f, 136f));
            portraitIcon = UiKit.Image("PortraitIcon", root, null, Color.white, tl, new Vector2(0.5f, 0.5f), new Vector2(104f, -98f), new Vector2(84f, 84f));
            nameText = UiKit.Text("Name", root, "", 30f, Palette.Paper, tl, tl, new Vector2(190f, -28f), new Vector2(420f, 40f), TextAlignmentOptions.Left);

            // HP bar.
            var hpBack = UiKit.Image("HpBack", root, UiKit.Sprite1, new Color(0f, 0f, 0f, 0.6f), tl, tl, new Vector2(190f, -74f), new Vector2(420f, 30f));
            hpLag = UiKit.Image("HpLag", hpBack.transform, UiKit.Sprite1, Palette.Vermilion, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(414f, 24f));
            hpLag.type = Image.Type.Filled; hpLag.fillMethod = Image.FillMethod.Horizontal;
            hpFill = UiKit.Image("HpFill", hpBack.transform, UiKit.Sprite1, Color.white, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(414f, 24f));
            hpFill.type = Image.Type.Filled; hpFill.fillMethod = Image.FillMethod.Horizontal;
            if (Art.Has("ui_hud_bar_frame"))
            {
                var frame = UiKit.Image("HpFrame", hpBack.transform, Art.Sprite("ui_hud_bar_frame"), Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 40f));
                frame.type = Image.Type.Sliced;
            }
            hpText = UiKit.Text("HpText", hpBack.transform, "", 24f, Palette.Paper, new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(160f, 30f), TextAlignmentOptions.Left);

            // Special indicator area.
            specialRoot = UiKit.Rect("Special", root, tl, tl, new Vector2(190f, -116f), new Vector2(420f, 48f));
            specialLabel = UiKit.Text("SpecialLabel", root, "", 24f, new Color(1f, 1f, 1f, 0.75f), tl, tl, new Vector2(190f, -168f), new Vector2(420f, 30f), TextAlignmentOptions.Left);

            // Squad (fixed order, top right).
            var tr = new Vector2(1f, 1f);
            for (int i = 0; i < SquadOrder.Ninjas.Length; i++)
            {
                string id = SquadOrder.Ninjas[i];
                Vector2 pos = new Vector2(-36f - (SquadOrder.Ninjas.Length - 1 - i) * 104f, -34f);
                var bg = UiKit.Image("Squad_" + id, root, ShapeArt.Circle(1f), new Color(0f, 0f, 0f, 0.55f), tr, tr, pos, new Vector2(92f, 92f));
                bool squadArt = Art.Has("icon_squad_" + id);
                var icon = UiKit.Image("Icon", bg.transform, squadArt ? Art.Sprite("icon_squad_" + id) : IconFor(id), squadArt ? Color.white : Palette.ForNinja(id),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, squadArt ? new Vector2(84f, 84f) : new Vector2(56f, 56f));
                icon.preserveAspect = true;
                var ca = UiKit.Image("CrossA", bg.transform, UiKit.Sprite1, Palette.Vermilion, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 14f));
                var cb = UiKit.Image("CrossB", bg.transform, UiKit.Sprite1, Palette.Vermilion, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 14f));
                ca.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
                cb.rectTransform.localRotation = Quaternion.Euler(0, 0, -45f);
                squadIcons[id] = (bg, icon, ca, cb);
            }

            // Boss bar: top centre, in the gap between the active ninja's HP text (ends near x 710) and the squad
            // icons (from x 1470), so it never covers the fight at the bottom of the screen.
            const float bossW = 480f;
            var tc = new Vector2(0.5f, 1f);
            bossRoot = UiKit.Rect("BossBar", root, tc, tc, new Vector2(0f, -26f), new Vector2(bossW, 80f));
            bossName = UiKit.Text("BossName", bossRoot, "", 30f, Palette.Paper, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(bossW + 200f, 40f));
            var back = UiKit.Image("Back", bossRoot, UiKit.Sprite1, new Color(0f, 0f, 0f, 0.65f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(bossW, 30f));
            bossFill = UiKit.Image("Fill", back.transform, UiKit.Sprite1, Palette.EnemyEye, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(bossW - 6f, 24f));
            bossFill.type = Image.Type.Filled; bossFill.fillMethod = Image.FillMethod.Horizontal;
            for (int i = 1; i < 4; i++)
                UiKit.Image("Segment" + i, back.transform, UiKit.Sprite1, Palette.Ink, new Vector2(i / 4f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5f, 30f));

            banner = Banner.Create(root);
        }

        public static Sprite IconFor(string id) => id switch
        {
            "sword" => ShapeArt.Box(0.12f, 0.9f, 0.04f),     // blade (rotated by the image)
            "smoke" => ShapeArt.Ring(0.9f, 0.16f),           // swirl
            "guns" => ShapeArt.Ring(0.8f, 0.1f),             // crosshair ring
            _ => ShapeArt.Box(0.7f, 0.85f, 0.2f),            // shield
        };

        void OnFell(string fallen, string next)
        {
            RefreshSquad();
            if (next != null)
                banner.Show(Loc.F("FALLEN: {0}", Loc.T(SquadManager.DisplayName(fallen))), Loc.F("NEXT: {0}", Loc.T(SquadManager.DisplayName(next))), Palette.Vermilion,
                    Balance.Values.lifeSwap.slowMotionRealSeconds + 0.9f);
        }

        void RefreshSquad()
        {
            var squad = SquadManager.Instance;
            if (squad == null) return;
            foreach (var pair in squadIcons)
            {
                bool isFallen = false;
                foreach (var f in squad.Fallen) if (f == pair.Key) isFallen = true;
                bool isActive = SquadManager.Active != null && SquadManager.Active.Id == pair.Key && !isFallen;
                var c = Palette.ForNinja(pair.Key);
                pair.Value.icon.color = isFallen ? new Color(c.r, c.g, c.b, 0.25f) : isActive ? c : new Color(c.r, c.g, c.b, 0.5f);
                pair.Value.bg.rectTransform.localScale = Vector3.one * (isActive ? 1.12f : 0.92f);
                pair.Value.bg.color = isActive ? new Color(0.1f, 0.1f, 0.12f, 0.9f) : new Color(0f, 0f, 0f, 0.45f);
                pair.Value.crossA.enabled = pair.Value.crossB.enabled = isFallen;
                if (pair.Key == "sword") pair.Value.icon.rectTransform.localRotation = Quaternion.Euler(0, 0, -40f);
            }
        }

        void Update()
        {
            var a = SquadManager.Active;
            if (a == null || root == null) return;
            if (shownNinja != a.Id) ShowNinja(a);
            var h = a.Health;
            float frac = h.max > 0 ? h.current / h.max : 0f;
            hpFill.fillAmount = frac;
            lagHp = Mathf.MoveTowards(lagHp, frac, Time.unscaledDeltaTime * 0.6f);
            if (lagHp < frac) lagHp = frac;
            hpLag.fillAmount = lagHp;
            Loc.ApplyRaw(hpText, Mathf.CeilToInt(h.current) + " / " + Mathf.RoundToInt(h.max));
            UpdateSpecial(a);
        }

        void ShowNinja(NinjaActor a)
        {
            shownNinja = a.Id;
            lagHp = 1f;
            var c = Palette.ForNinja(a.Id);
            portraitRim.color = c;
            if (Art.Has("portrait_ninja_" + a.Id))
            {
                // design portrait (P3), drawn inside the ring
                portraitIcon.sprite = Art.Sprite("portrait_ninja_" + a.Id);
                portraitIcon.color = Color.white;
                portraitIcon.preserveAspect = true;
                portraitIcon.rectTransform.sizeDelta = new Vector2(124f, 124f);
                portraitIcon.rectTransform.localRotation = Quaternion.identity;
            }
            else
            {
                portraitIcon.sprite = IconFor(a.Id);
                portraitIcon.color = c;
                portraitIcon.rectTransform.localRotation = Quaternion.Euler(0, 0, a.Id == "sword" ? -40f : 0f);
            }
            hpFill.color = c;
            LocText.For(nameText).keepAlignment = true;
            LocText.For(specialLabel).keepAlignment = true;
            Loc.Apply(nameText, a.Stats.displayName, true);
            Loc.Apply(specialLabel, a.Stats.specialName);
            foreach (Transform t in specialRoot) Destroy(t.gameObject);
            pips.Clear();
            ring = null;
            guardFill = null;
            switch (a.Id)
            {
                case "sword":
                    ring = MakeRing(new Vector2(24f, -24f), c);
                    break;
                case "smoke":
                    for (int i = 0; i < 3; i++) pips.Add(UiKit.Image("Pip" + i, specialRoot, ShapeArt.Circle(1f), c, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(i * 46f, 0f), new Vector2(38f, 38f)));
                    break;
                case "guns":
                    for (int i = 0; i < 6; i++) pips.Add(UiKit.Image("Ammo" + i, specialRoot, ShapeArt.Box(0.2f, 0.5f, 0.06f), c, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(i * 26f, 0f), new Vector2(18f, 44f)));
                    ring = MakeRing(new Vector2(190f, -24f), c);
                    break;
                case "giant":
                    guardFill = UiKit.Image("GuardBack", specialRoot, UiKit.Sprite1, new Color(0f, 0f, 0f, 0.6f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(300f, 22f));
                    guardFill = UiKit.Image("GuardFill", guardFill.transform, UiKit.Sprite1, Palette.GiantArmor, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(294f, 16f));
                    guardFill.type = Image.Type.Filled; guardFill.fillMethod = Image.FillMethod.Horizontal;
                    break;
            }
            RefreshSquad();
        }

        Image MakeRing(Vector2 pos, Color c)
        {
            UiKit.Image("RingBack", specialRoot, ShapeArt.Ring(1f, 0.16f), new Color(1f, 1f, 1f, 0.18f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), pos, new Vector2(48f, 48f));
            var r = UiKit.Image("Ring", specialRoot, ShapeArt.Ring(1f, 0.16f), c, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), pos, new Vector2(48f, 48f));
            r.type = Image.Type.Filled;
            r.fillMethod = Image.FillMethod.Radial360;
            r.fillOrigin = (int)Image.Origin360.Top;
            r.fillClockwise = false;
            return r;
        }

        void UpdateSpecial(NinjaActor a)
        {
            var c = Palette.ForNinja(a.Id);
            switch (a.Kit)
            {
                case SwordKit s:
                    ring.fillAmount = s.DashReady;
                    ring.color = s.DashReady >= 1f ? c : new Color(c.r, c.g, c.b, 0.6f);
                    break;
                case SmokeKit k:
                    for (int i = 0; i < pips.Count; i++)
                    {
                        bool full = i < k.Charges.Current;
                        bool filling = i == k.Charges.Current;
                        pips[i].color = full ? c : new Color(c.r, c.g, c.b, filling ? 0.15f + 0.4f * k.Charges.RegenProgress : 0.15f);
                        pips[i].rectTransform.localScale = Vector3.one * (full ? 1f : 0.8f);
                    }
                    break;
                case GunsKit g:
                    for (int i = 0; i < pips.Count; i++)
                    {
                        bool loaded = !g.Mag.Reloading && i < g.Mag.Rounds;
                        float reload = g.Mag.Reloading ? 1f - g.Mag.ReloadRemaining / g.Mag.ReloadSeconds : 0f;
                        bool refilling = g.Mag.Reloading && i < Mathf.FloorToInt(reload * pips.Count);
                        pips[i].color = loaded ? c : refilling ? new Color(c.r, c.g, c.b, 0.45f) : new Color(1f, 1f, 1f, 0.15f);
                    }
                    ring.fillAmount = g.GrenadeReady;
                    break;
                case GiantKit k:
                    guardFill.fillAmount = k.Guard.Fraction;
                    guardFill.color = k.Broken ? Palette.Vermilion : k.Blocking ? Palette.Giant : Palette.GiantArmor;
                    break;
            }
        }

        // Boss Arena mode (D12).
        public void ShowBoss(string displayName)
        {
            bossRoot.gameObject.SetActive(true);
            Loc.Apply(bossName, displayName, true);
            bossFill.fillAmount = 1f;
        }

        public void SetBossHealth(float fraction) => bossFill.fillAmount = fraction;
        public void HideBoss() => bossRoot.gameObject.SetActive(false);
        public bool BossBarVisible => bossRoot != null && bossRoot.gameObject.activeSelf;
        public float BossBarFill => bossFill != null ? bossFill.fillAmount : 0f;

        public void ShowBanner(string title, string subtitle, Color color, float seconds) => banner.Show(title, subtitle, color, seconds);
        public Banner Banner => banner;
    }

    // Centre banners (B7): level title, checkpoint, FALLEN / NEXT, boss intro, MISSION FAILED, level clear.
    // A brush ribbon with a title and a subtitle; timed in real time so slow motion does not stretch it.
    public class Banner : MonoBehaviour
    {
        Image ribbon;
        TextMeshProUGUI title, subtitle;
        CanvasGroup group;
        Coroutine running;
        public string Current { get; private set; }
        public event System.Action<string> Shown;

        public static Banner Create(Transform parent)
        {
            var rt = UiKit.Rect("Banner", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(1920f, 220f));
            var b = rt.gameObject.AddComponent<Banner>();
            b.group = rt.gameObject.AddComponent<CanvasGroup>();
            b.group.alpha = 0f;
            b.ribbon = UiKit.Image("Ribbon", rt, ShapeArt.Box(4f, 0.6f, 0.3f), new Color(0.04f, 0.05f, 0.07f, 0.82f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 190f));
            if (Art.Has("ui_frame_banner"))
            {
                b.ribbon.sprite = Art.Sprite("ui_frame_banner");
                b.ribbon.type = Image.Type.Sliced;
                b.ribbon.color = Color.white;
            }
            b.title = UiKit.Text("Title", rt, "", 72f, Palette.Paper, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1600f, 96f));
            b.title.fontStyle = FontStyles.Bold;
            b.subtitle = UiKit.Text("Subtitle", rt, "", 36f, Palette.Paper, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -92f), new Vector2(1600f, 50f));   // under the ribbon art
            b.subtitle.outlineWidth = 0.22f;
            b.subtitle.outlineColor = new Color32(0x0B, 0x0D, 0x13, 0xFF);
            return b;
        }

        public void Show(string titleText, string sub, Color accent, float seconds)
        {
            if (running != null) StopCoroutine(running);
            Current = titleText;
            Loc.Apply(title, titleText);
            title.color = accent;
            Loc.Apply(subtitle, sub ?? "");
            subtitle.gameObject.SetActive(!string.IsNullOrEmpty(sub));
            Sfx.PlayUi("sfx_ui_banner_stamp");
            Debug.Log("[Banner] " + titleText + (string.IsNullOrEmpty(sub) ? "" : " / " + sub));
            Shown?.Invoke(titleText);
            running = StartCoroutine(Run(seconds));
        }

        IEnumerator Run(float seconds)
        {
            float t = 0f;
            while (t < 0.15f)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = t / 0.15f;
                transform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, t / 0.15f);
                yield return null;
            }
            group.alpha = 1f;
            transform.localScale = Vector3.one;
            yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, seconds - 0.4f));
            t = 0f;
            while (t < 0.25f)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = 1f - t / 0.25f;
                yield return null;
            }
            group.alpha = 0f;
            Current = null;
            running = null;
        }
    }
}

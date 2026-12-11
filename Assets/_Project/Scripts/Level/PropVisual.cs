using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Level
{
    // The look of a level prop, built in the Editor and in play and never saved into the scene. It uses the
    // design package's prop art (P3, through the ArtLibrary) when it has been imported, and programmer art
    // from runtime shapes (brief 7.4) otherwise. It reads its prop's state (lit, open, collapsed) every frame.
    [ExecuteAlways]
    public class PropVisual : MonoBehaviour
    {
        public enum Kind { Lantern, Gate, Raft, Plank, Spikes, Log, Switch, Torii, Finish }

        public Kind kind;
        public float width = 1f, height = 1f;

        Transform root, moving;
        SpriteRenderer flame, flameGlow, litArt, unlitArt, gateOpenArt, gateClosedArt;
        Checkpoint checkpoint;
        Gate gate;
        BreakableBridge bridge;

        static readonly Color Wood = Palette.Hex("#3A2A1E");
        static readonly Color WoodLight = Palette.Hex("#7A5A3A");
        static readonly Color Stone = Palette.Hex("#4A5058");
        static readonly Color StoneLight = Palette.Hex("#8A9298");
        static readonly Color Bamboo = Palette.Hex("#C8B98A");
        static readonly Color Flame = Palette.Hex("#FFC27A");

        void OnEnable() => Build();
        void OnDisable() => Clear();

        void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.name != "Visual") continue;
                if (Application.isPlaying) Destroy(c.gameObject);
                else DestroyImmediate(c.gameObject);
            }
            root = null;
        }

        void Build()
        {
            Clear();
            checkpoint = GetComponent<Checkpoint>();
            gate = GetComponent<Gate>();
            bridge = GetComponent<BreakableBridge>();
            var go = new GameObject("Visual");
            root = go.transform;
            root.SetParent(transform, false);
            if (BuildDesign())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    t.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
                Update();
                return;
            }
            switch (kind)
            {
                case Kind.Lantern: BuildLantern(); break;
                case Kind.Gate: BuildGate(); break;
                case Kind.Raft:
                    Add("Raft", ShapeArt.Box(width, 0.4f, 0.06f), Wood, new Vector2(0f, -0.2f), "Level", 0);
                    Add("RaftTop", ShapeArt.Box(width, 0.08f, 0.03f), WoodLight, new Vector2(0f, -0.04f), "Level", 1);
                    for (int i = 0; i < Mathf.RoundToInt(width); i++)
                        Add("Rope" + i, ShapeArt.Box(0.06f, 0.42f), Bamboo, new Vector2(-width * 0.5f + 0.5f + i, -0.2f), "Level", 2);
                    break;
                case Kind.Plank:
                    moving = new GameObject("Plank").transform;
                    moving.SetParent(root, false);
                    Add("Board", ShapeArt.Box(0.96f, 0.26f, 0.05f), Wood, new Vector2(0f, -0.15f), "Level", 0, moving);
                    Add("BoardTop", ShapeArt.Box(0.96f, 0.06f, 0.02f), WoodLight, new Vector2(0f, -0.04f), "Level", 1, moving);
                    break;
                case Kind.Spikes:
                    Add("Spikes", ShapeArt.Spikes(0.96f, 0.55f, 3), Bamboo, Vector2.zero, "Props", 0);
                    break;
                case Kind.Log:
                    Add("Beam", ShapeArt.Box(0.9f, 0.25f, 0.05f), Wood, new Vector2(0f, 0.1f), "Props", 0);
                    Add("Rope", ShapeArt.Box(0.07f, height, 0f, ShapeArt.Pivot.Center), Bamboo, new Vector2(0f, -height * 0.5f), "Props", 0);
                    Add("Log", ShapeArt.Box(1.7f, 0.55f, 0.26f), Wood, new Vector2(0f, -height), "Props", 1);
                    Add("LogRim", ShapeArt.Box(1.7f, 0.1f, 0.05f), WoodLight, new Vector2(0f, -height + 0.22f), "Props", 2);
                    break;
                case Kind.Switch:
                    Add("Post", ShapeArt.Box(0.18f, 0.7f, 0.04f, ShapeArt.Pivot.Bottom), Stone, Vector2.zero, "Props", 0);
                    Add("Gem", ShapeArt.Circle(0.3f), Palette.EnemyEye, new Vector2(0f, 0.8f), "Props", 1);
                    break;
                case Kind.Torii:
                    Add("PostL", ShapeArt.Box(0.22f, 3.4f, 0.04f, ShapeArt.Pivot.Bottom), Palette.Vermilion, new Vector2(-1.3f, 0f), "LevelBack", 0);
                    Add("PostR", ShapeArt.Box(0.22f, 3.4f, 0.04f, ShapeArt.Pivot.Bottom), Palette.Vermilion, new Vector2(1.3f, 0f), "LevelBack", 0);
                    Add("Kasagi", ShapeArt.Box(3.6f, 0.26f, 0.08f), Palette.Ink, new Vector2(0f, 3.5f), "LevelBack", 1);
                    Add("Nuki", ShapeArt.Box(3.0f, 0.16f, 0.04f), Palette.Vermilion, new Vector2(0f, 2.9f), "LevelBack", 1);
                    break;
                case Kind.Finish:
                    Add("Pole", ShapeArt.Box(0.1f, 3f, 0.03f, ShapeArt.Pivot.Bottom), Palette.Ink, Vector2.zero, "Props", 0);
                    Add("Flag", ShapeArt.Box(1.1f, 0.7f, 0.05f), Palette.Gold, new Vector2(0.6f, 2.55f), "Props", 1);
                    break;
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                t.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
            Update();
        }

        // Design sprites (P3 props, origins as the prop descriptions give them). False when the art is missing.
        bool BuildDesign()
        {
            SpriteRenderer Art(string id, Vector2 pos, string layer, int order, Transform parent = null)
            {
                if (!VFX.Art.Has(id)) return null;
                var go = new GameObject(id);
                go.transform.SetParent(parent != null ? parent : root, false);
                go.transform.localPosition = pos;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = VFX.Art.Sprite(id);
                sr.sortingLayerName = layer;
                sr.sortingOrder = order;
                return sr;
            }
            switch (kind)
            {
                case Kind.Lantern:
                    if (!VFX.Art.Has("L1_checkpoint_lantern_unlit")) return false;
                    unlitArt = Art("L1_checkpoint_lantern_unlit", Vector2.zero, "Props", 0);
                    litArt = Art("L1_checkpoint_lantern_lit", Vector2.zero, "Props", 1);
                    return true;
                case Kind.Gate:
                    if (!VFX.Art.Has("L1_arena_gate_closed")) return false;
                    gateClosedArt = Art("L1_arena_gate_closed", Vector2.zero, "Props", 1);
                    gateOpenArt = Art("L1_arena_gate_open", Vector2.zero, "Props", 0);
                    return true;
                case Kind.Raft:
                    return Art("L1_raft_platform", Vector2.zero, "Level", 0) != null;
                case Kind.Plank:
                    if (!VFX.Art.Has("L1_bridge_plank")) return false;
                    moving = new GameObject("Plank").transform;
                    moving.SetParent(root, false);
                    Art("L1_bridge_plank", new Vector2(0f, -1f), "Level", 0, moving);   // the prop sits at the tile top
                    return true;
                case Kind.Spikes:
                    return Art("L1_tileset_tile_19", new Vector2(0f, 0.5f), "Props", 0) != null;
                case Kind.Log:
                    return Art("L1_swinging_log", Vector2.zero, "Props", 0) != null;
                case Kind.Torii:
                    return Art("L1_torii_gate", Vector2.zero, "LevelBack", 0) != null;
                default:
                    return false;   // the switch and the finish flag have no design art: programmer art
            }
        }

        void BuildLantern()
        {
            Add("Base", ShapeArt.Box(0.6f, 0.22f, 0.04f, ShapeArt.Pivot.Bottom), Stone, Vector2.zero, "Props", 0);
            Add("Pillar", ShapeArt.Box(0.24f, 0.75f, 0.03f, ShapeArt.Pivot.Bottom), Stone, new Vector2(0f, 0.2f), "Props", 0);
            Add("Housing", ShapeArt.Box(0.56f, 0.46f, 0.05f), Stone, new Vector2(0f, 1.2f), "Props", 1);
            Add("Window", ShapeArt.Box(0.3f, 0.26f, 0.03f), Palette.Ink, new Vector2(0f, 1.2f), "Props", 2);
            Add("Roof", ShapeArt.Box(0.86f, 0.16f, 0.06f), StoneLight, new Vector2(0f, 1.5f), "Props", 2);
            Add("Cap", ShapeArt.Circle(0.16f), StoneLight, new Vector2(0f, 1.64f), "Props", 2);
            var glowColor = Flame;
            glowColor.a = 0.55f;
            flameGlow = Add("FlameGlow", ShapeArt.Glow(1.6f), glowColor, new Vector2(0f, 1.2f), "Props", 3);
            flame = Add("Flame", ShapeArt.Capsule(0.14f, 0.24f, ShapeArt.Pivot.Center), Flame, new Vector2(0f, 1.2f), "Props", 4);
        }

        void BuildGate()
        {
            Add("PostL", ShapeArt.Box(0.22f, height + 0.4f, 0.04f, ShapeArt.Pivot.Bottom), Wood, new Vector2(-0.55f, 0f), "Props", 2);
            Add("PostR", ShapeArt.Box(0.22f, height + 0.4f, 0.04f, ShapeArt.Pivot.Bottom), Wood, new Vector2(0.55f, 0f), "Props", 2);
            Add("Lintel", ShapeArt.Box(1.5f, 0.24f, 0.05f), Palette.Ink, new Vector2(0f, height + 0.35f), "Props", 3);
            moving = new GameObject("Bars").transform;
            moving.SetParent(root, false);
            for (int i = 0; i < 3; i++)
                Add("Bar" + i, ShapeArt.Box(0.14f, height - 0.1f, 0.03f, ShapeArt.Pivot.Bottom), Wood, new Vector2(-0.3f + i * 0.3f, 0f), "Props", 1, moving);
            Add("Brace", ShapeArt.Box(0.95f, 0.14f, 0.03f), Palette.Gold, new Vector2(0f, height * 0.5f), "Props", 1, moving);
        }

        SpriteRenderer Add(string name, Sprite sprite, Color color, Vector2 pos, string layer, int order, Transform parent = null) =>
            ShapeArt.Add(parent != null ? parent : root, name, sprite, color, pos, layer, order);

        void Update()
        {
            if (root == null) return;
            if (checkpoint != null && litArt != null)
            {
                bool lit = Application.isPlaying && checkpoint.Lit;
                litArt.enabled = lit;
                unlitArt.enabled = !lit;
            }
            if (gateOpenArt != null && gate != null)
            {
                float open = Application.isPlaying ? gate.OpenAmount : (gate.startsOpen ? 1f : 0f);
                gateOpenArt.color = new Color(1f, 1f, 1f, open);
                gateClosedArt.color = new Color(1f, 1f, 1f, 1f - open);
            }
            if (checkpoint != null && flame != null)
            {
                bool lit = Application.isPlaying && checkpoint.Lit;
                flame.enabled = lit;
                flameGlow.enabled = lit;
                if (lit)
                {
                    float f = 1f + Mathf.Sin(Time.time * 17f) * 0.08f + Mathf.Sin(Time.time * 7.3f) * 0.06f;
                    flame.transform.localScale = new Vector3(1f, f, 1f);
                }
            }
            if (gate != null && moving != null)
                moving.localPosition = new Vector3(0f, (Application.isPlaying ? gate.OpenAmount : (gate.startsOpen ? 1f : 0f)) * (height - 0.2f), 0f);
            if (bridge != null && moving != null)
            {
                moving.gameObject.SetActive(!bridge.Collapsed);
                moving.localPosition = bridge.Shaking ? new Vector3(Mathf.Sin(Time.time * 60f) * 0.035f, 0f, 0f) : Vector3.zero;
            }
        }
    }
}

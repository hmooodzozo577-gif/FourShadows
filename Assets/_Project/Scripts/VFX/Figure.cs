using System.Collections.Generic;
using UnityEngine;

namespace FourShadows.VFX
{
    public enum WeaponShape { None, Katana, SmokeOrb, Pistols, Kanabo, EnemyBlade, Bow, BossBlade }

    public struct FigureStyle
    {
        public float width, height;
        public Color rim, eye, armor;
        public WeaponShape weapon;
        public bool shield, armorPlates;
        public string sortingLayer;
        public string rig;           // design rig id (B3); when the rig has been imported it replaces the placeholder
    }

    // A character's look. With an imported design rig (B3) it is a cutout figure, one sprite per part on a
    // bone hierarchy, posed every frame from the rig's animation clips (B4) through Play(clip). Without one it
    // is the placeholder (brief 7.4): an ink capsule with a rim in the character's colour, an eye slit, a
    // weapon on a rotating arm and, for the Giant, a shield and armour plates. Both face right; the root's
    // scale.x mirrors them (B1). Also handles the hit flash, blinking and the fade-out used for defeats.
    public class Figure : MonoBehaviour
    {
        public Transform Pivot { get; private set; }   // mirrored, squashed and leaned
        public Transform Arm { get; private set; }     // weapon arm, rotates for attacks
        public Transform Shield { get; private set; }
        public float Height { get; private set; }
        public RigData Rig { get; private set; }
        public string ClipName { get; private set; }
        public float ClipTime { get; private set; }
        public bool ClipDone => clip != null && !clip.loop && ClipTime >= clip.length;

        readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
        readonly List<Color> baseColors = new List<Color>();
        float flashUntil, squashUntil, squashStart;
        Vector2 squash = Vector2.one;
        float alpha = 1f;
        bool blink;
        int facing = 1;
        float lean;

        // rig state
        Transform[] bones;
        Vector2[] bindLocal;
        float[] rot, posX, posY, scX, scY, fromRot, fromPosX, fromPosY, fromScX, fromScY;
        RigData.Clip clip;
        float clipSpeed = 1f, blendStart = -1f;
        const float BlendTime = 0.08f;

        public static Figure Build(Transform parent, FigureStyle s)
        {
            var go = new GameObject("Figure");
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<Figure>();
            f.Height = s.height;
            f.Pivot = new GameObject("Pivot").transform;
            f.Pivot.SetParent(go.transform, false);
            string layer = string.IsNullOrEmpty(s.sortingLayer) ? "Player" : s.sortingLayer;
            var rig = RigLibrary.Get(s.rig);
            if (rig != null && rig.parts != null && rig.parts.Length > 0)
            {
                f.BuildRig(rig, layer);
                return f;
            }
            var ink = Palette.Ink;
            var inkBack = Palette.InkBack;

            // Back arm, body with rim, head band, eye.
            f.Track(ShapeArt.Add(f.Pivot, "ArmBack", ShapeArt.Capsule(s.width * 0.3f, s.height * 0.42f, ShapeArt.Pivot.Center), inkBack,
                new Vector2(-s.width * 0.18f, s.height * 0.5f), layer, 0));
            f.Track(ShapeArt.Add(f.Pivot, "Rim", ShapeArt.Capsule(s.width, s.height), s.rim, new Vector2(s.width * 0.06f, s.height * 0.025f), layer, 1));
            f.Track(ShapeArt.Add(f.Pivot, "Body", ShapeArt.Capsule(s.width, s.height), ink, Vector2.zero, layer, 2));
            if (s.armorPlates)
            {
                f.Track(ShapeArt.Add(f.Pivot, "Plate", ShapeArt.Box(s.width * 0.8f, s.height * 0.32f, 0.08f), s.armor,
                    new Vector2(0f, s.height * 0.55f), layer, 3));
                f.Track(ShapeArt.Add(f.Pivot, "Helmet", ShapeArt.Box(s.width * 0.75f, s.height * 0.1f, 0.04f), s.armor,
                    new Vector2(0f, s.height * 0.86f), layer, 3));
            }
            f.Track(ShapeArt.Add(f.Pivot, "Eye", ShapeArt.Box(s.width * 0.36f, 0.06f, 0.03f), s.eye,
                new Vector2(s.width * 0.22f, s.height * 0.8f), layer, 4));

            // Front arm with the weapon.
            f.Arm = new GameObject("Arm").transform;
            f.Arm.SetParent(f.Pivot, false);
            f.Arm.localPosition = new Vector2(s.width * 0.1f, s.height * 0.58f);
            f.Track(ShapeArt.Add(f.Arm, "ArmFront", ShapeArt.Capsule(s.width * 0.28f, s.height * 0.38f, ShapeArt.Pivot.Center), ink,
                new Vector2(0.02f, -s.height * 0.12f), layer, 6));
            switch (s.weapon)
            {
                case WeaponShape.Katana:
                case WeaponShape.EnemyBlade:
                case WeaponShape.BossBlade:
                    var blade = ShapeArt.Add(f.Arm, "Weapon", ShapeArt.Box(0.07f, s.weapon == WeaponShape.BossBlade ? 1.15f : 0.95f, 0.03f, ShapeArt.Pivot.Bottom),
                        s.rim, new Vector2(0.06f, -s.height * 0.27f), layer, 5);
                    blade.transform.localRotation = Quaternion.Euler(0, 0, -70f);
                    f.Track(blade);
                    break;
                case WeaponShape.SmokeOrb:
                    f.Track(ShapeArt.Add(f.Arm, "Weapon", ShapeArt.Circle(0.22f), s.rim, new Vector2(0.12f, -s.height * 0.28f), layer, 7));
                    break;
                case WeaponShape.Pistols:
                    f.Track(ShapeArt.Add(f.Arm, "Weapon", ShapeArt.Box(0.42f, 0.12f, 0.03f, ShapeArt.Pivot.Left), s.rim,
                        new Vector2(0.05f, -s.height * 0.27f), layer, 7));
                    break;
                case WeaponShape.Kanabo:
                    var club = ShapeArt.Add(f.Arm, "Weapon", ShapeArt.Box(0.26f, 1.5f, 0.1f, ShapeArt.Pivot.Bottom), s.armor,
                        new Vector2(0.1f, -s.height * 0.25f), layer, 5);
                    club.transform.localRotation = Quaternion.Euler(0, 0, -60f);
                    f.Track(club);
                    break;
                case WeaponShape.Bow:
                    var bow = ShapeArt.Add(f.Arm, "Weapon", ShapeArt.Ring(0.9f, 0.06f), s.rim, new Vector2(0.18f, -s.height * 0.24f), layer, 7);
                    bow.transform.localScale = new Vector3(0.45f, 1f, 1f);
                    f.Track(bow);
                    break;
            }
            if (s.shield)
            {
                f.Shield = new GameObject("Shield").transform;
                f.Shield.SetParent(f.Pivot, false);
                f.Shield.localPosition = new Vector2(s.width * 0.42f, s.height * 0.42f);
                f.Track(ShapeArt.Add(f.Shield, "ShieldRim", ShapeArt.Box(0.3f, s.height * 0.46f, 0.08f), s.rim, new Vector2(0.03f, 0.02f), layer, 8));
                f.Track(ShapeArt.Add(f.Shield, "ShieldFace", ShapeArt.Box(0.28f, s.height * 0.44f, 0.08f), s.armor, Vector2.zero, layer, 9));
            }
            return f;
        }

        void BuildRig(RigData rig, string layer)
        {
            Rig = rig;
            if (rig.height > 0f) Height = rig.height;
            int n = rig.parts.Length;
            bones = new Transform[n];
            bindLocal = new Vector2[n];
            rot = new float[n]; posX = new float[n]; posY = new float[n]; scX = new float[n]; scY = new float[n];
            fromRot = new float[n]; fromPosX = new float[n]; fromPosY = new float[n]; fromScX = new float[n]; fromScY = new float[n];
            // parents first: build in index order, creating a parent before its child when needed
            for (int i = 0; i < n; i++) MakeBone(i, layer);
            for (int i = 0; i < n; i++) { scX[i] = scY[i] = fromScX[i] = fromScY[i] = 1f; }
            for (int i = 0; i < n; i++) if (rig.parts[i].name == "hand_f") Arm = bones[i];
            Play(rig.Has("idle") ? "idle" : rig.clips != null && rig.clips.Length > 0 ? rig.clips[0].name : null);
        }

        Transform MakeBone(int i, string layer)
        {
            if (bones[i] != null) return bones[i];
            var p = Rig.parts[i];
            Transform parent = p.parent >= 0 ? MakeBone(p.parent, layer) : Pivot;
            var go = new GameObject(p.name);
            go.transform.SetParent(parent, false);
            Vector2 parentPivot = p.parent >= 0 ? Rig.parts[p.parent].pivot : Vector2.zero;
            bindLocal[i] = p.pivot - parentPivot;
            go.transform.localPosition = bindLocal[i];
            if (p.sprite != null)
            {
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = p.sprite;
                sr.sortingLayerName = layer;
                sr.sortingOrder = p.z;
                Track(sr);
            }
            bones[i] = go.transform;
            return go.transform;
        }

        // Plays a clip of the rig (B4 names: idle, run, combo_1, attack_windup...). Calling it again with the
        // clip that is playing changes nothing unless restart is set. Unknown clips are ignored. speed scales
        // the clip's time, so a clip can be fitted to a gameplay duration.
        public bool Play(string name, float speed = 1f, bool restart = false)
        {
            if (Rig == null || string.IsNullOrEmpty(name)) return false;
            clipSpeed = speed;
            if (!restart && name == ClipName) return true;
            var c = Rig.Find(name);
            if (c == null) return false;
            if (clip != null)
            {
                System.Array.Copy(rot, fromRot, rot.Length); System.Array.Copy(posX, fromPosX, posX.Length);
                System.Array.Copy(posY, fromPosY, posY.Length); System.Array.Copy(scX, fromScX, scX.Length);
                System.Array.Copy(scY, fromScY, scY.Length);
                blendStart = Time.time;
            }
            clip = c;
            ClipName = name;
            ClipTime = 0f;
            return true;
        }

        public bool HasClip(string name) => Rig != null && Rig.Has(name);

        // A locator (B3) in world space, e.g. "blade_tip"; the transform's position when the rig has none.
        public Vector2 Locator(string name)
        {
            if (Rig != null && Rig.locators != null)
                foreach (var l in Rig.locators)
                    if (l.name == name && l.part >= 0 && l.part < bones.Length)
                        return bones[l.part].TransformPoint(l.position - Rig.parts[l.part].pivot);
            return transform.position;
        }

        void PoseRig()
        {
            int n = bones.Length;
            for (int i = 0; i < n; i++) { rot[i] = 0f; posX[i] = posY[i] = 0f; scX[i] = scY[i] = 1f; }
            if (clip != null)
            {
                ClipTime += Time.deltaTime * clipSpeed;
                float t = clip.loop ? Mathf.Repeat(ClipTime, Mathf.Max(0.0001f, clip.length)) : Mathf.Min(ClipTime, clip.length);
                foreach (var tr in clip.tracks)
                {
                    if (tr.part < 0 || tr.part >= n) continue;
                    float v = RigData.Sample(clip, tr, t);
                    switch (tr.field)
                    {
                        case RigData.Field.Rot: rot[tr.part] = v; break;
                        case RigData.Field.PosX: posX[tr.part] = v; break;
                        case RigData.Field.PosY: posY[tr.part] = v; break;
                        case RigData.Field.ScaleX: scX[tr.part] = v; break;
                        case RigData.Field.ScaleY: scY[tr.part] = v; break;
                    }
                }
            }
            float k = blendStart >= 0f ? Mathf.Clamp01((Time.time - blendStart) / BlendTime) : 1f;
            for (int i = 0; i < n; i++)
            {
                float r = rot[i], px = posX[i], py = posY[i], sx = scX[i], sy = scY[i];
                if (k < 1f)
                {
                    r = Mathf.LerpAngle(fromRot[i], r, k); px = Mathf.Lerp(fromPosX[i], px, k); py = Mathf.Lerp(fromPosY[i], py, k);
                    sx = Mathf.Lerp(fromScX[i], sx, k); sy = Mathf.Lerp(fromScY[i], sy, k);
                }
                rot[i] = r; posX[i] = px; posY[i] = py; scX[i] = sx; scY[i] = sy;
                var b = bones[i];
                b.localPosition = bindLocal[i] + new Vector2(px, py);
                b.localRotation = Quaternion.Euler(0f, 0f, r);
                b.localScale = new Vector3(sx, sy, 1f);
            }
        }

        void Track(SpriteRenderer sr)
        {
            renderers.Add(sr);
            baseColors.Add(sr.color);
        }

        public void SetFacing(int dir) => facing = dir >= 0 ? 1 : -1;
        public void SetLean(float degrees) => lean = degrees;
        public void SetArm(float degrees) { if (Rig == null && Arm != null) Arm.localRotation = Quaternion.Euler(0, 0, degrees); }
        public void Flash(float seconds) => flashUntil = Time.time + seconds;
        public void SetBlink(bool on) => blink = on;
        public void SetAlpha(float a) => alpha = a;

        public void Squash(float sx, float sy, float seconds)
        {
            squash = new Vector2(sx, sy);
            squashStart = Time.time;
            squashUntil = Time.time + seconds;
        }

        void LateUpdate()
        {
            Vector2 sq = Vector2.one;
            if (Time.time < squashUntil)
            {
                float t = Mathf.InverseLerp(squashStart, squashUntil, Time.time);
                sq = Vector2.Lerp(squash, Vector2.one, t);
            }
            Pivot.localScale = new Vector3(facing * sq.x, sq.y, 1f);
            // A rig's clips carry their own lean; only large leans (the fall of a defeat) still apply.
            float l = Rig != null && Mathf.Abs(lean) < 20f ? 0f : lean;
            Pivot.localRotation = Quaternion.Euler(0, 0, -l * facing);
            if (Rig != null) PoseRig();

            bool flashing = Time.time < flashUntil;
            float a = alpha;
            if (blink && Mathf.Repeat(Time.unscaledTime, 0.12f) < 0.06f) a *= 0.35f;
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] == null) continue;
                var c = flashing ? Color.Lerp(baseColors[i], Color.white, 0.85f) : baseColors[i];
                c.a = baseColors[i].a * a;
                renderers[i].color = c;
            }
        }
    }
}

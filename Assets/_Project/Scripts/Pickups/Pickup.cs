using FourShadows.Audio;
using FourShadows.Core;
using FourShadows.Data;
using FourShadows.Level;
using FourShadows.Ninja;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Pickups
{
    // D6: the two physical pickups. A Health Scroll gives the active ninja +30 HP, never above max (it stays
    // where it is while that ninja's HP is full). A Spirit Orb refills the active ninja's special.
    public class Pickup : MonoBehaviour
    {
        public Drop kind;
        public bool fromEnemy;
        Transform art;
        float baseY, seed;
        bool taken;

        public event System.Action<Pickup, NinjaActor> Collected;

        public static Pickup Create(Drop kind, Vector2 at, Transform parent = null, bool fromEnemy = false)
        {
            var go = new GameObject(kind == Drop.HealthScroll ? "HealthScroll" : "SpiritOrb") { layer = Layers.Pickup };
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = at;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.4f;
            col.offset = new Vector2(0f, 0.45f);
            var p = go.AddComponent<Pickup>();
            p.kind = kind;
            p.fromEnemy = fromEnemy;
            p.BuildArt();
            return p;
        }

        void BuildArt()
        {
            art = new GameObject("Art").transform;
            art.SetParent(transform, false);
            art.localPosition = new Vector3(0f, 0.45f, 0f);
            string itemId = kind == Drop.HealthScroll ? "L1_pickup_scroll" : "L1_pickup_orb";
            string glowId = kind == Drop.HealthScroll ? "L1_pickup_glow_scroll" : "L1_pickup_glow_orb";
            if (Art.Has(itemId))
            {
                // design pickups (P3): the glow behind, the item in front
                if (Art.Has(glowId)) AddSprite(glowId, 0);
                AddSprite(itemId, 1);
                baseY = 0.45f;
                seed = Random.value * 10f;
                return;
            }
            var glowColor = kind == Drop.HealthScroll ? Palette.Vermilion : Palette.Gold;
            glowColor.a = 0.45f;
            ShapeArt.Add(art, "Glow", ShapeArt.Glow(1.1f), glowColor, Vector2.zero, "Pickups", 0);
            if (kind == Drop.HealthScroll)
            {
                ShapeArt.Add(art, "Scroll", ShapeArt.Box(0.5f, 0.3f, 0.06f), Palette.Paper, Vector2.zero, "Pickups", 1);
                ShapeArt.Add(art, "RollL", ShapeArt.Box(0.08f, 0.38f, 0.04f), Palette.Ink, new Vector2(-0.27f, 0f), "Pickups", 2);
                ShapeArt.Add(art, "RollR", ShapeArt.Box(0.08f, 0.38f, 0.04f), Palette.Ink, new Vector2(0.27f, 0f), "Pickups", 2);
                ShapeArt.Add(art, "Seal", ShapeArt.Circle(0.14f), Palette.Vermilion, Vector2.zero, "Pickups", 3);
            }
            else
            {
                ShapeArt.Add(art, "Orb", ShapeArt.Circle(0.42f), Color.white, Vector2.zero, "Pickups", 1);
                ShapeArt.Add(art, "Core", ShapeArt.Circle(0.24f), Palette.Gold, Vector2.zero, "Pickups", 2);
                ShapeArt.Add(art, "Sparkle", ShapeArt.Star(0.6f), new Color(1f, 1f, 1f, 0.8f), Vector2.zero, "Pickups", 3);
            }
            baseY = 0.45f;
            seed = Random.value * 10f;
        }

        void AddSprite(string id, int order)
        {
            var go = new GameObject(id);
            go.transform.SetParent(art, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.Sprite(id);
            sr.sortingLayerName = "Pickups";
            sr.sortingOrder = order;
        }

        void Update()
        {
            if (art == null) return;
            art.localPosition = new Vector3(0f, baseY + Mathf.Sin((Time.time + seed) * 2.6f) * 0.08f, 0f);
        }

        void OnTriggerStay2D(Collider2D other)
        {
            if (taken) return;
            var actor = PlayerBody.From(other);
            if (actor == null) return;
            if (kind == Drop.HealthScroll)
            {
                if (actor.Health.current >= actor.Health.max) return;
                actor.Health.Heal(Balance.Values.pickups.healthScrollHeal);
                Vfx.Play("vfx_pickup_scroll", (Vector2)transform.position + Vector2.up * 0.45f);
                Sfx.Play("sfx_world_scroll_pickup", transform.position);
            }
            else
            {
                actor.Kit.RefillSpecial();
                Vfx.Play("vfx_pickup_orb", (Vector2)transform.position + Vector2.up * 0.45f);
                Sfx.Play("sfx_world_orb_pickup", transform.position);
            }
            taken = true;
            Collected?.Invoke(this, actor);
            Destroy(gameObject);
        }

        // Applies the scroll's heal to a health component; used by tests and the pickup itself.
        public static float ApplyScroll(Combat.Health health) => health.Heal(Balance.Values.pickups.healthScrollHeal);
    }
}

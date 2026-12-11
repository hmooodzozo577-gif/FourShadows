using System;
using System.Collections.Generic;
using UnityEngine;

namespace FourShadows.Data
{
    // Enemy and boss specs in the B10 format, parsed from specs/enemies/*.json and specs/bosses/*.json
    // by the editor's SpecImporter and stored in Resources/Specs for the game.

    [Serializable] public class EnemyAttackSpec
    {
        public string id, telegraph, sfx, sfxWindup;
        public float damage, reach, windup, active, recover, knockback, cooldown, speed, range;
    }

    [Serializable] public class EnemySpec
    {
        public string id, rig, behaviour, death;
        public float hp, speed, sight, loseSight;
        public float keepDistanceMin, keepDistanceMax; // archers
        public float alertSeconds, backOffSeconds, patrolRange;
        public EnemyAttackSpec[] attacks;
        public float dropScroll, dropOrb;

        public EnemyAttackSpec Attack(string attackId) => Array.Find(attacks, a => a.id == attackId);
    }

    [Serializable] public class BossAttackSpec
    {
        public string id, telegraph, counterplay, telegraphTint;
        public float damage, windup, active, recover, range, speed, knockback;
        public int count;
        public bool parryable = true;
        public float[] angles;               // fan throws: degrees from the aim line (P1 kunai_fan)
        public float waveHalfWidth, waveHeight;  // ground_slam shock wave
    }

    [Serializable] public class BossPhaseSpec
    {
        public int phase;
        public float hpFrom, hpTo;
        public string favours;
        public string[] attacks;
        public float[] weights;
        public float idleMin, idleMax;
    }

    [Serializable] public class BossSpec
    {
        public string id, rig, displayName;
        public float hp;
        public int arenaWidth, arenaHeight;
        public Vector3[] ledges; // x, y, width in arena tiles
        public float transitionInvulnerable;
        public string transitionClip, transitionVfx;
        public BossPhaseSpec[] phases;
        public BossAttackSpec[] attacks;

        public BossAttackSpec Attack(string attackId) => Array.Find(attacks, a => a.id == attackId);

        public int PhaseForHp(float currentHp)
        {
            for (int i = 0; i < phases.Length; i++)
                if (currentHp > phases[i].hpTo) return i;
            return phases.Length - 1;
        }
    }

    // Runtime access to the imported specs (Resources/Specs). Tests may assign Override.
    public static class Specs
    {
        public static SpecDatabase Override;
        static SpecDatabase loaded;

        public static SpecDatabase Db
        {
            get
            {
                if (Override != null) return Override;
                if (loaded == null)
                {
                    loaded = Resources.Load<SpecDatabase>("Specs");
                    if (loaded == null) throw new InvalidOperationException("Resources/Specs is missing; run FSMenu.BuildEverything");
                }
                return loaded;
            }
        }

        // B10 enemy spec from parsed JSON.
        public static EnemySpec ParseEnemy(Dictionary<string, object> o)
        {
            var spec = new EnemySpec
            {
                id = o.S("id"), rig = o.S("rig"), behaviour = o.S("behaviour"), death = o.S("death", "smoke"),
                hp = o.F("hp"), speed = o.F("speed"), sight = o.F("sight"), loseSight = o.F("loseSight"),
                alertSeconds = o.F("alertSeconds", 0.3f),
            };
            // The design package's specs (P1 v2) name some fields differently from the project's first
            // placeholders; both spellings are read. A ranged enemy (keepAway) holds its post and does not back off.
            var keep = o.Floats("keepDistance") ?? o.Floats("keepAway");
            bool ranged = keep != null && keep.Length == 2;
            spec.backOffSeconds = o.F("backOffSeconds", ranged ? 0f : 1f);
            spec.patrolRange = o.F("patrolRange", ranged ? 0f : 3f);
            if (keep != null && keep.Length == 2) { spec.keepDistanceMin = keep[0]; spec.keepDistanceMax = keep[1]; }
            var drops = o.O("drops");
            spec.dropScroll = drops.F("scroll");
            spec.dropOrb = drops.F("orb");
            var attacks = new List<EnemyAttackSpec>();
            foreach (var item in o.A("attacks") ?? new List<object>())
            {
                var a = (Dictionary<string, object>)item;
                var proj = a.O("projectile");
                var sfxList = a.A("sfx");
                attacks.Add(new EnemyAttackSpec
                {
                    id = a.S("id"), telegraph = a.S("telegraph"),
                    sfx = a.S("sfx") ?? (sfxList != null && sfxList.Count > 0 ? sfxList[sfxList.Count - 1] as string : null),
                    sfxWindup = sfxList != null && sfxList.Count > 1 ? sfxList[0] as string : null,
                    damage = a.F("damage"), reach = a.F("reach"), windup = a.F("windup"), active = a.F("active"),
                    recover = a.F("recover"), knockback = a.F("knockback"), cooldown = a.F("cooldown", a.F("interval")),
                    speed = a.F("speed", proj.F("speed")), range = a.F("range", proj.F("maxRange")),
                });
            }
            spec.attacks = attacks.ToArray();
            return spec;
        }

        // B10 boss spec from parsed JSON.
        public static BossSpec ParseBoss(Dictionary<string, object> o)
        {
            var arena = o.O("arena");
            var transition = o.O("transition");
            var spec = new BossSpec
            {
                id = o.S("id"), rig = o.S("rig"), displayName = o.S("displayName", o.S("name", o.S("title", o.S("id")))), hp = o.F("hp"),
                arenaWidth = arena.I("width"), arenaHeight = arena.I("height"),
                transitionInvulnerable = transition.F("invulnerable"),
                transitionClip = transition.S("clip"), transitionVfx = transition.S("vfx"),
            };
            var ledges = new List<Vector3>();
            foreach (var l in arena.A("ledges") ?? new List<object>())
            {
                var v = (List<object>)l;
                ledges.Add(new Vector3((float)(double)v[0], (float)(double)v[1], (float)(double)v[2]));
            }
            spec.ledges = ledges.ToArray();

            var phases = new List<BossPhaseSpec>();
            foreach (var item in o.A("phases") ?? new List<object>())
            {
                var p = (Dictionary<string, object>)item;
                var hpRange = p.Floats("hp");
                var idle = p.Floats("idle");
                var names = new List<string>();
                foreach (var n in p.A("attacks") ?? new List<object>()) names.Add((string)n);
                phases.Add(new BossPhaseSpec
                {
                    phase = p.I("phase"), favours = p.S("favours"),
                    hpFrom = hpRange[0], hpTo = hpRange[1],
                    attacks = names.ToArray(), weights = p.Floats("weights"),
                    idleMin = idle != null ? idle[0] : 0.6f, idleMax = idle != null ? idle[1] : 1f,
                });
            }
            spec.phases = phases.ToArray();

            var attacks = new List<BossAttackSpec>();
            var table = o.O("attacks");
            if (table != null)
            {
                foreach (var pair in table)
                {
                    var a = (Dictionary<string, object>)pair.Value;
                    var proj = a.O("projectile");
                    var move = a.O("movement");
                    var wave = a.O("shockwave");
                    float moveSpeed = move != null && move.F("time") > 0f ? move.F("distance") / move.F("time") : 0f;
                    attacks.Add(new BossAttackSpec
                    {
                        id = pair.Key, telegraph = a.S("telegraph"), counterplay = a.S("counterplay"), telegraphTint = a.S("telegraphTint"),
                        damage = a.F("damage"), windup = a.F("windup"), active = a.F("active"), recover = a.F("recover"),
                        range = a.F("range"), speed = a.F("speed", proj.F("speed", moveSpeed)), knockback = a.F("knockback", 5f),
                        count = a.I("count", proj.I("count", a.I("hits", 1))),
                        parryable = a.B("parryable", true), angles = proj.Floats("angles"),
                        waveHalfWidth = wave.F("halfWidth"), waveHeight = wave.F("height"),
                    });
                }
            }
            spec.attacks = attacks.ToArray();
            return spec;
        }
    }
}

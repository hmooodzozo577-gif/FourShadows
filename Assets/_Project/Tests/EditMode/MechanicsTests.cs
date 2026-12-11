using System.Collections.Generic;
using System.IO;
using System.Linq;
using FourShadows.Combat;
using FourShadows.Data;
using FourShadows.EditorTools;
using FourShadows.Level;
using FourShadows.Ninja;
using FourShadows.Pickups;
using NUnit.Framework;
using UnityEngine;

namespace FourShadows.Tests
{
    // Brief section 9, EditMode: the squad shuffle, damage, block, guard meter and parry window, Smoke charges,
    // the Guns magazine, pickups, drop rates, the maps and the enemy and boss specs.
    public class MechanicsTests
    {
        static BalanceFile B => Balance.Values;

        // ---- Squad (D1) ----

        [Test]
        public void Shuffle_UsesEachNinjaOnce_ForManySeeds()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var order = SquadOrder.Shuffle(seed);
                Assert.AreEqual(4, order.Count);
                CollectionAssert.AreEquivalent(SquadOrder.Ninjas, order, "seed " + seed);
            }
        }

        [Test]
        public void Shuffle_SameSeed_SameOrder()
        {
            foreach (int seed in new[] { 1, 42, 12345, int.MaxValue })
                CollectionAssert.AreEqual(SquadOrder.Shuffle(seed), SquadOrder.Shuffle(seed));
        }

        [Test]
        public void Shuffle_DifferentSeeds_GiveDifferentOrders()
        {
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 200; seed++) seen.Add(string.Join(",", SquadOrder.Shuffle(seed)));
            Assert.Greater(seen.Count, 20, "the shuffle should reach many of the 24 orders");
        }

        [Test]
        public void ForcedOrder_PutsNamedNinjaFirst_AndKeepsAllFour()
        {
            var order = SquadOrder.FromForced(new[] { "giant", "smoke" });
            CollectionAssert.AreEqual(new[] { "giant", "smoke", "sword", "guns" }, order);
            CollectionAssert.AreEqual(SquadOrder.Ninjas, SquadOrder.FromForced(new[] { "nobody" }));
        }

        // ---- Damage and Health ----

        [Test]
        public void Damage_ReducesHp_ThenGrantsInvulnerability()
        {
            var go = new GameObject("H");
            try
            {
                var h = go.AddComponent<Health>();
                h.hitInvulnerableSeconds = B.feel.hitInvulnerableSeconds;
                h.ResetFull(100);
                Assert.AreEqual(12f, h.TakeDamage(DamageInfo.Simple(12, null, DamageTags.Melee)));
                Assert.AreEqual(88f, h.current);
                Assert.IsTrue(h.IsInvulnerable);
                Assert.AreEqual(0f, h.TakeDamage(DamageInfo.Simple(12, null, DamageTags.Melee)), "0.6 s of invulnerability after a hit");
                Assert.AreEqual(0.6f, B.feel.hitInvulnerableSeconds, 1e-4);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Pit_IgnoresInvulnerability_AndCanKill()
        {
            var go = new GameObject("H");
            try
            {
                var h = go.AddComponent<Health>();
                h.ResetFull(80);
                h.SetInvulnerable(5f);
                var pit = new DamageInfo { amount = 80 * B.pits.damagePercentOfMaxHp, tags = DamageTags.Pit, ignoreInvulnerability = true };
                Assert.AreEqual(12f, h.TakeDamage(pit), 1e-4, "D8: 15 % of max HP");
                h.current = 5f;
                h.TakeDamage(pit);
                Assert.IsTrue(h.IsDead, "reaching 0 HP in a pit counts as a death");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ---- Armored Giant (D4) ----

        [Test]
        public void Block_TakesEightyPercentLessDamage()
        {
            Assert.AreEqual(0.8f, B.giant.blockDamageReduction, 1e-5);
            Assert.AreEqual(6f, BlockMath.Reduce(30f, B.giant.blockDamageReduction), 1e-4);
            Assert.AreEqual(2.4f, BlockMath.Reduce(12f, B.giant.blockDamageReduction), 1e-4);
        }

        [Test]
        public void GuardMeter_DrainsBreaksAndRefills()
        {
            var g = new GuardMeter(B.giant.guardMax, B.giant.guardRefillPerSecond);
            Assert.AreEqual(100f, g.Current);
            Assert.IsFalse(g.Drain(60f));
            Assert.AreEqual(40f, g.Current);
            g.Tick(1f, blocking: true);
            Assert.AreEqual(40f, g.Current, "no refill while blocking");
            g.Tick(1f, blocking: false);
            Assert.AreEqual(60f, g.Current, 1e-4, "refills 20 per second while not blocking");
            Assert.IsTrue(g.Drain(60f), "Guard Break at 0");
            Assert.AreEqual(0f, g.Current);
            g.Tick(10f, blocking: false);
            Assert.AreEqual(100f, g.Current, "never above max");
            Assert.AreEqual(1.5f, B.giant.guardBreakStunSeconds, 1e-5);
        }

        [Test]
        public void ParryWindow_IsFifteenHundredths()
        {
            float w = B.giant.parryWindowSeconds;
            Assert.AreEqual(0.15f, w, 1e-5);
            Assert.IsTrue(BlockMath.IsParry(10f, 10f, w));
            Assert.IsTrue(BlockMath.IsParry(10f, 10.149f, w));
            Assert.IsFalse(BlockMath.IsParry(10f, 10.16f, w), "too late");
            Assert.IsFalse(BlockMath.IsParry(10f, 9.9f, w), "block pressed after the hit");
            Assert.IsFalse(BlockMath.IsParry(-10f, 0.05f, w), "never pressed");
            Assert.AreEqual(2f, B.giant.parryEnemyStunSeconds, 1e-5);
            Assert.AreEqual(0.6f, B.giant.parryBossStaggerSeconds, 1e-5);
        }

        // ---- Smoke (D3) ----

        [Test]
        public void SmokeCharges_RegenerateOneEveryFiveSeconds_UpToThree()
        {
            var c = new SmokeCharges(B.smoke.maxCharges, B.smoke.chargeRegenSeconds);
            Assert.AreEqual(3, c.Current, "full on spawn");
            Assert.IsTrue(c.TrySpend(1));
            Assert.IsTrue(c.TrySpend(1));
            Assert.IsTrue(c.TrySpend(1));
            Assert.IsFalse(c.TrySpend(1), "no charges left");
            c.Tick(4.9f);
            Assert.AreEqual(0, c.Current);
            c.Tick(0.1f);
            Assert.AreEqual(1, c.Current, "+1 after 5 s");
            for (int i = 0; i < 60; i++) c.Tick(0.5f);
            Assert.AreEqual(3, c.Current, "max 3");
            c.TrySpend(2);
            c.Refill();
            Assert.AreEqual(3, c.Current);
        }

        // ---- Guns ----

        [Test]
        public void Magazine_SixRounds_AutoReloadsWhenEmpty()
        {
            var m = new Magazine(B.guns.magazine, B.guns.reloadSeconds);
            for (int i = 0; i < 6; i++) Assert.IsTrue(m.TryFire(), "round " + (i + 1));
            Assert.IsTrue(m.Reloading, "automatic reload when empty");
            Assert.IsFalse(m.TryFire(), "cannot fire while reloading");
            m.Tick(1.19f);
            Assert.IsTrue(m.Reloading);
            m.Tick(0.02f);
            Assert.IsFalse(m.Reloading);
            Assert.AreEqual(6, m.Rounds, "reload takes 1.2 s");
        }

        [Test]
        public void Magazine_ManualReload_OnlyWhenNotFull()
        {
            var m = new Magazine(6, 1.2f);
            Assert.IsFalse(m.StartReload(), "a full magazine does not reload");
            m.TryFire();
            m.TryFire();
            Assert.IsTrue(m.StartReload());
            m.Tick(1.2f);
            Assert.AreEqual(6, m.Rounds);
        }

        // ---- Pickups (D6) ----

        [Test]
        public void HealthScroll_NeverRaisesHpAboveMax()
        {
            var go = new GameObject("H");
            try
            {
                var h = go.AddComponent<Health>();
                h.ResetFull(80);
                h.current = 70f;
                Assert.AreEqual(10f, Pickup.ApplyScroll(h), 1e-4);
                Assert.AreEqual(80f, h.current);
                h.current = 20f;
                Assert.AreEqual(30f, Pickup.ApplyScroll(h), 1e-4, "+30 HP");
                Assert.AreEqual(50f, h.current);
                h.current = 80f;
                Assert.AreEqual(0f, Pickup.ApplyScroll(h));
                Assert.AreEqual(80f, h.current);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void DropRates_MatchTwelveAndEightPercent_WithFixedSeed()
        {
            var rng = new System.Random(20261207);
            int n = 200000, scroll = 0, orb = 0;
            for (int i = 0; i < n; i++)
            {
                var d = DropTable.Roll(rng, 0.12f, 0.08f);
                if (d == Drop.HealthScroll) scroll++;
                else if (d == Drop.SpiritOrb) orb++;
            }
            // Standard error at n = 200000 is about 0.0007; allow 0.005.
            Assert.AreEqual(0.12, scroll / (double)n, 0.005, "scroll 12 %");
            Assert.AreEqual(0.08, orb / (double)n, 0.005, "orb 8 %");
            foreach (var e in Specs.Db.enemies)
            {
                Assert.AreEqual(0.12f, e.dropScroll, 1e-5, e.id);
                Assert.AreEqual(0.08f, e.dropOrb, 1e-5, e.id);
            }
        }

        // ---- Maps (B5) ----

        [Test]
        public void GymMap_PassesRules2And3()
        {
            var (map, meta, _, _) = LevelBuilder.Load("L0_gym");
            var r = LevelValidator.Validate(map, meta, fullRules: false);
            Assert.IsTrue(r.Ok, r.ToString());
            CollectionAssert.IsNotEmpty(r.PitColumns, "the Gym has pits to test D8");
        }

        [Test]
        public void EveryLevelMap_PassesTheB5Rules()
        {
            var maps = Handoff.List("levels", "*.txt");
            Assert.IsNotEmpty(maps);
            foreach (var path in maps)
            {
                string id = Path.GetFileNameWithoutExtension(path);
                var (map, meta, _, _) = LevelBuilder.Load(id);
                var r = LevelValidator.Validate(map, meta, fullRules: !id.StartsWith("L0_"));
                Assert.IsTrue(r.Ok, id + ":\n" + r);
            }
        }

        [Test]
        public void Validator_RejectsAGapTheGiantCannotCross()
        {
            string row(string mid) => "#" + mid + "#";
            var lines = new List<string>();
            for (int i = 0; i < 6; i++) lines.Add(row(new string('.', 18)));
            lines.Add(row("P............C...."));   // C stands on solid ground past the gap
            lines.Add(row("#####....#########"));      // a four-tile gap
            lines.Add(row("#####....#########"));
            var map = LevelMap.Parse(string.Join("\n", lines));
            var r = LevelValidator.Validate(map, null, fullRules: false);
            Assert.IsFalse(r.Ok, "a 4-tile gap breaks D7");

            lines[lines.Count - 1] = lines[lines.Count - 2] = row("#####...##########"); // three tiles
            var ok = LevelValidator.Validate(LevelMap.Parse(string.Join("\n", lines)), null, fullRules: false);
            Assert.IsTrue(ok.Ok, "a 3-tile gap is allowed:\n" + ok);
        }

        // ---- Specs (B10, Feel) ----

        [Test]
        public void Specs_ImportWithoutProblems_AndMeetTheMinimums()
        {
            var db = SpecImporter.Load(out var problems);
            Assert.IsEmpty(problems, string.Join("\n", problems));
            var sword = db.Enemy("enemy_swordsman");
            var archer = db.Enemy("enemy_archer");
            Assert.AreEqual(40f, sword.hp);
            Assert.AreEqual(4.5f, sword.speed, 1e-5);
            Assert.AreEqual(7f, sword.sight, 1e-5);
            Assert.AreEqual(12f, sword.attacks[0].damage);
            Assert.AreEqual(1.4f, sword.attacks[0].reach, 1e-5);
            Assert.AreEqual(0.4f, sword.attacks[0].windup, 1e-5);
            Assert.AreEqual(30f, archer.hp);
            Assert.AreEqual(6f, archer.keepDistanceMin, 1e-5);
            Assert.AreEqual(9f, archer.keepDistanceMax, 1e-5);
            Assert.AreEqual(10f, archer.attacks[0].damage);
            Assert.AreEqual(11f, archer.attacks[0].speed, 1e-5);
            Assert.AreEqual(0.6f, archer.attacks[0].windup, 1e-5);
            Assert.AreEqual(2f, archer.attacks[0].cooldown, 1e-5);
            var boss = db.Boss("boss_finest_ninja");
            Assert.AreEqual(600f, boss.hp);
            Assert.AreEqual(4, boss.phases.Length);
            CollectionAssert.AreEqual(new[] { "sword", "smoke", "guns", "giant" }, boss.phases.Select(p => p.favours));
            Assert.AreEqual(0, boss.PhaseForHp(600));
            Assert.AreEqual(1, boss.PhaseForHp(450));
            Assert.AreEqual(2, boss.PhaseForHp(300));
            Assert.AreEqual(3, boss.PhaseForHp(150));
            Assert.AreEqual(3, boss.PhaseForHp(1));
        }

        // ---- Controller maths (brief 7.3: gravity and jump speed from the jump heights) ----

        [Test]
        public void LaunchSpeed_ReachesTheJumpHeight_WithTheFixedStep()
        {
            var m = B.movement;
            float g = 2f * m.referenceJumpHeight / (m.jumpApexSeconds * m.jumpApexSeconds);
            const float dt = 1f / 60f;
            foreach (var n in B.ninjas)
            {
                float v = Player.PlayerController.LaunchSpeed(n.jumpHeight, g, dt);
                float y = 0f, peak = 0f;
                for (int i = 0; i < 400 && (v > 0f || i == 0); i++)
                {
                    v -= g * dt;          // semi-implicit Euler, as Physics2D integrates
                    y += v * dt;
                    peak = Mathf.Max(peak, y);
                }
                Assert.AreEqual(n.jumpHeight, peak, 0.03f, n.id);
            }
        }
    }
}

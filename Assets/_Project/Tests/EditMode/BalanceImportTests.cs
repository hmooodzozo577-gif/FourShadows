using System.IO;
using System.Linq;
using FourShadows.Data;
using FourShadows.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FourShadows.Tests
{
    // The balance asset must match Tools/data/balance.json, and the JSON must hold the Balance v1 values
    // and the section A decisions of the brief. These tests only read: they never re-import.
    public class BalanceImportTests
    {
        BalanceFile json;
        BalanceFile asset;

        [OneTimeSetUp]
        public void Load()
        {
            json = BalanceImporter.Load();
            var db = AssetDatabase.LoadAssetAtPath<BalanceDatabase>(BalanceImporter.AssetPath);
            Assert.IsNotNull(db, "Balance asset missing; run FSMenu.BuildEverything");
            asset = db.Values;
        }

        [Test]
        public void ImportedAsset_MatchesBalanceJson()
        {
            Assert.AreEqual(JsonUtility.ToJson(json), JsonUtility.ToJson(asset),
                "Balance.asset is out of date; run FSMenu.BuildEverything after editing balance.json");
        }

        [Test]
        public void Validator_RejectsBossPhasesThatDoNotAddUp()
        {
            string text = File.ReadAllText(Path.Combine(BalanceImporter.ProjectRoot(), BalanceImporter.JsonRelativePath));
            string broken = text.Replace("\"phaseHp\": 150", "\"phaseHp\": 140");
            Assert.AreNotEqual(text, broken, "test setup: phaseHp text not found");
            Assert.Throws<InvalidDataException>(() => BalanceImporter.Parse(broken));
        }

        [Test]
        public void FourNinja_InFixedOrder()
        {
            CollectionAssert.AreEqual(new[] { "sword", "smoke", "guns", "giant" }, asset.ninjas.Select(n => n.id));
        }

        [Test]
        public void NinjaStats_MatchBalanceV1()
        {
            AssertNinja("sword", hp: 80, run: 9.0f, jump: 3.5f, doubleJump: 2.5f, hover: 0f, wallJump: true);
            AssertNinja("smoke", hp: 90, run: 7.5f, jump: 3.5f, doubleJump: 0f, hover: 1.5f, wallJump: true);
            AssertNinja("guns", hp: 100, run: 7.0f, jump: 3.5f, doubleJump: 0f, hover: 0f, wallJump: true);
            AssertNinja("giant", hp: 200, run: 5.0f, jump: 2.5f, doubleJump: 0f, hover: 0f, wallJump: false);
            Assert.IsTrue(asset.ninjas.All(n => n.wallSlide), "every ninja can wall-slide");
        }

        [Test]
        public void SwordKit_MatchesBalanceV1()
        {
            AssertAttack("sword.combo_1", damage: 12, reach: 1.6f);
            AssertAttack("sword.combo_2", damage: 12, reach: 1.6f);
            AssertAttack("sword.combo_3", damage: 20, reach: 1.6f);
            AssertAttack("sword.dash_slash", damage: 20);
            Assert.AreEqual(4.0f, asset.sword.dashDistance, 1e-4f);
            Assert.AreEqual(0.18f, asset.sword.dashSeconds, 1e-4f);
            Assert.AreEqual(0.8f, asset.sword.dashCooldown, 1e-4f);
        }

        [Test]
        public void SmokeKit_MatchesD3()
        {
            var bolt = AssertAttack("smoke.bolt", damage: 14);
            Assert.AreEqual(7.0f, bolt.range, 1e-4f);
            Assert.AreEqual(0.45f, bolt.interval, 1e-4f);
            Assert.AreEqual(3, asset.smoke.maxCharges);
            Assert.AreEqual(5f, asset.smoke.chargeRegenSeconds, 1e-4f);
            Assert.AreEqual(1f, asset.smoke.phaseInvulnerableSeconds, 1e-4f);
            Assert.AreEqual(4f, asset.smoke.phaseCooldown, 1e-4f);
            Assert.AreEqual(1, asset.smoke.phaseChargeCost);
            Assert.AreEqual(1.5f, asset.smoke.hoverMaxSeconds, 1e-4f);
        }

        [Test]
        public void GunsKit_MatchesBalanceV1()
        {
            Assert.AreEqual(0.2f, AssertAttack("guns.shot", damage: 14).interval, 1e-4f);
            Assert.AreEqual(2.5f, AssertAttack("guns.grenade", damage: 40).radius, 1e-4f);
            Assert.AreEqual(6, asset.guns.magazine);
            Assert.AreEqual(1.2f, asset.guns.reloadSeconds, 1e-4f);
            Assert.AreEqual(1.0f, asset.guns.grenadeFuseSeconds, 1e-4f);
            Assert.AreEqual(8.0f, asset.guns.grenadeCooldown, 1e-4f);
        }

        [Test]
        public void GiantKit_MatchesD4()
        {
            Assert.AreEqual(0.8f, AssertAttack("giant.smash", damage: 30).duration, 1e-4f);
            Assert.AreEqual(100f, asset.giant.guardMax);
            Assert.AreEqual(20f, asset.giant.guardRefillPerSecond);
            Assert.AreEqual(0.8f, asset.giant.blockDamageReduction, 1e-4f);
            Assert.AreEqual(0.5f, asset.giant.blockSpeedMultiplier, 1e-4f);
            Assert.AreEqual(1.5f, asset.giant.guardBreakStunSeconds, 1e-4f);
            Assert.AreEqual(0.15f, asset.giant.parryWindowSeconds, 1e-4f);
            Assert.AreEqual(2.0f, asset.giant.parryEnemyStunSeconds, 1e-4f);
            Assert.AreEqual(0.6f, asset.giant.parryBossStaggerSeconds, 1e-4f);
        }

        [Test]
        public void LifeSwap_MatchesD2()
        {
            Assert.AreEqual(0.25f, asset.lifeSwap.slowMotionTimeScale, 1e-4f);
            Assert.AreEqual(0.8f, asset.lifeSwap.slowMotionRealSeconds, 1e-4f);
            Assert.AreEqual(1.5f, asset.lifeSwap.nextNinjaInvulnerableSeconds, 1e-4f);
        }

        [Test]
        public void PickupsAndDrops_MatchD6()
        {
            Assert.AreEqual(30f, asset.pickups.healthScrollHeal);
            Assert.AreEqual(2, asset.pickups.scrollsPerLevelMin);
            Assert.AreEqual(4, asset.pickups.scrollsPerLevelMax);
            Assert.AreEqual(2, asset.pickups.orbsPerLevelMin);
            Assert.AreEqual(4, asset.pickups.orbsPerLevelMax);
            foreach (var e in asset.enemies)
            {
                Assert.AreEqual(0.12f, e.dropScrollChance, 1e-4f, e.id);
                Assert.AreEqual(0.08f, e.dropOrbChance, 1e-4f, e.id);
            }
        }

        [Test]
        public void PitsAndCheckpoints_MatchD8AndD9()
        {
            Assert.AreEqual(0.15f, asset.pits.damagePercentOfMaxHp, 1e-4f);
            Assert.AreEqual(0.5f, asset.pits.invulnerableSeconds, 1e-4f);
            Assert.AreEqual(3, asset.checkpointsPerLevel);
        }

        [Test]
        public void Level1Enemies_MatchBalanceV1()
        {
            var sword = Enemy("enemy_swordsman");
            Assert.AreEqual(40f, sword.hp);
            Assert.AreEqual(4.5f, sword.speed, 1e-4f);
            Assert.AreEqual(12f, sword.attackDamage);
            Assert.AreEqual(0.4f, sword.windupSeconds, 1e-4f);
            Assert.AreEqual(1.4f, sword.reach, 1e-4f);
            Assert.AreEqual(7f, sword.sight, 1e-4f);

            var archer = Enemy("enemy_archer");
            Assert.AreEqual(30f, archer.hp);
            Assert.AreEqual(6f, archer.keepDistanceMin, 1e-4f);
            Assert.AreEqual(9f, archer.keepDistanceMax, 1e-4f);
            Assert.AreEqual(10f, archer.arrowDamage);
            Assert.AreEqual(11f, archer.arrowSpeed, 1e-4f);
            Assert.AreEqual(0.6f, archer.drawTelegraphSeconds, 1e-4f);
            Assert.AreEqual(2f, archer.shotCooldown, 1e-4f);
        }

        [Test]
        public void EnemyWindups_MeetTheTelegraphMinimum()
        {
            Assert.GreaterOrEqual(Enemy("enemy_swordsman").windupSeconds, asset.feel.enemyTelegraphMinSeconds);
            Assert.GreaterOrEqual(Enemy("enemy_archer").drawTelegraphSeconds, asset.feel.enemyTelegraphMinSeconds);
        }

        [Test]
        public void Boss1_MatchesBalanceV1()
        {
            Assert.AreEqual("boss_finest_ninja", asset.boss.id);
            Assert.AreEqual(600f, asset.boss.hp);
            Assert.AreEqual(4, asset.boss.phaseCount);
            Assert.AreEqual(150f, asset.boss.phaseHp);
            Assert.AreEqual(1.0f, asset.boss.transitionInvulnerableSeconds, 1e-4f);
            Assert.AreEqual(0.5f, asset.boss.telegraphMinSeconds, 1e-4f);
            Assert.AreEqual(0.6f, asset.boss.attackRecoverMinSeconds, 1e-4f);
        }

        [Test]
        public void MovementAndHazards_MatchBrief()
        {
            Assert.AreEqual(0.1f, asset.movement.coyoteSeconds, 1e-4f);
            Assert.AreEqual(0.12f, asset.movement.jumpBufferSeconds, 1e-4f);
            Assert.AreEqual(20f, asset.hazards.spikeDamage);
            Assert.AreEqual(0.6f, asset.hazards.bridgeCollapseDelaySeconds, 1e-4f);
            Assert.AreEqual(4.0f, asset.hazards.bridgeReturnSeconds, 1e-4f);
        }

        [Test]
        public void Feel_MatchesBrief()
        {
            Assert.AreEqual(0.06f, asset.feel.hitstopLightSeconds, 1e-4f);
            Assert.AreEqual(0.10f, asset.feel.hitstopHeavySeconds, 1e-4f);
            Assert.AreEqual(0.6f, asset.feel.hitInvulnerableSeconds, 1e-4f);
            Assert.AreEqual(0.35f, asset.feel.enemyTelegraphMinSeconds, 1e-4f);
            Assert.AreEqual(0.5f, asset.feel.bossTelegraphMinSeconds, 1e-4f);
        }

        [Test]
        public void EveryAssumption_IsWrittenDown()
        {
            Assert.IsNotNull(asset.assumptions);
            Assert.IsTrue(asset.assumptions.Any(a => a.Contains("giant.smash")), "the smash knockback value is not from the brief");
        }

        void AssertNinja(string id, float hp, float run, float jump, float doubleJump, float hover, bool wallJump)
        {
            var n = asset.ninjas.Single(x => x.id == id);
            Assert.AreEqual(hp, n.hp, id);
            Assert.AreEqual(run, n.runSpeed, 1e-4f, id);
            Assert.AreEqual(jump, n.jumpHeight, 1e-4f, id);
            Assert.AreEqual(doubleJump, n.doubleJumpHeight, 1e-4f, id);
            Assert.AreEqual(hover, n.hoverSeconds, 1e-4f, id);
            Assert.AreEqual(wallJump, n.wallJump, id);
        }

        AttackBalance AssertAttack(string id, float damage, float reach = -1f)
        {
            var a = asset.attacks.SingleOrDefault(x => x.id == id);
            Assert.IsNotNull(a, "missing attack " + id);
            Assert.AreEqual(damage, a.damage, id);
            if (reach >= 0f) Assert.AreEqual(reach, a.reach, 1e-4f, id);
            return a;
        }

        EnemyBalance Enemy(string id)
        {
            var e = asset.enemies.SingleOrDefault(x => x.id == id);
            Assert.IsNotNull(e, "missing enemy " + id);
            return e;
        }
    }
}

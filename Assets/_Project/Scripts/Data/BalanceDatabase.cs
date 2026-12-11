using System;
using UnityEngine;

namespace FourShadows.Data
{
    // Shapes of Tools/data/balance.json. JsonUtility reads them by field name, so keep the names in step with the file.
    [Serializable] public class NinjaBalance
    {
        public string id, displayName, rig, specialName;
        public float hp, runSpeed, jumpHeight, doubleJumpHeight, hoverSeconds;
        public bool wallSlide, wallJump;
        public float bodyWidth, bodyHeight;   // collider size in world units (B1 heights)
    }

    // One attack. Times are seconds from the start of the attack: the hitbox is live from startup to
    // startup + active, and the next input may cancel it from cancelAt. box = [x, y, w, h] from the
    // origin, facing right (B4). Projectiles use speed and range; area attacks use radius.
    [Serializable] public class AttackBalance
    {
        public string id, owner;
        public float damage, reach, duration, knockback, range, interval, radius;
        public float startup, active, cancelAt, speed;
        public bool heavy;
        public float[] box;
    }

    [Serializable] public class SwordBalance
    {
        public float dashDistance, dashSeconds, dashCooldown, comboResetSeconds;
    }

    [Serializable] public class SmokeBalance
    {
        public int maxCharges, phaseChargeCost;
        public float chargeRegenSeconds, phaseInvulnerableSeconds, phaseCooldown, hoverMaxSeconds;
    }

    [Serializable] public class GunsBalance
    {
        public int magazine;
        public float reloadSeconds, grenadeFuseSeconds, grenadeCooldown;
        public float[] grenadeThrowVelocity;
    }

    [Serializable] public class GiantBalance
    {
        public float guardMax, guardRefillPerSecond, blockDamageReduction, blockSpeedMultiplier;
        public float guardBreakStunSeconds, parryWindowSeconds, parryEnemyStunSeconds, parryBossStaggerSeconds;
    }

    [Serializable] public class EnemyBalance
    {
        public string id, displayName, rig;
        public float hp, speed, sight, loseSight, attackDamage, reach, windupSeconds;
        public float keepDistanceMin, keepDistanceMax, arrowDamage, arrowSpeed, drawTelegraphSeconds, shotCooldown;
        public float dropScrollChance, dropOrbChance;
    }

    [Serializable] public class BossBalance
    {
        public string id, displayName, rig;
        public float hp;
        public int phaseCount;
        public float phaseHp, transitionInvulnerableSeconds, telegraphMinSeconds, attackRecoverMinSeconds;
    }

    // Player controller tuning (brief 7.3). Gravity comes from the reference jump: a jump of
    // referenceJumpHeight reaches its apex after jumpApexSeconds; every ninja's launch speed is then
    // computed from its own jump height, so the heights in the ninja table are exact.
    [Serializable] public class MovementBalance
    {
        public float coyoteSeconds, jumpBufferSeconds;
        public float referenceJumpHeight, jumpApexSeconds, fallGravityMultiplier, maxFallSpeed, jumpCutMultiplier;
        public float groundAcceleration, groundDeceleration, airAcceleration;
        public float wallSlideSpeed, wallJumpPushSpeed, wallJumpLockSeconds;
        public float hoverFallSpeed, dropThroughSeconds, knockbackLockSeconds;
    }

    // Level 1 hazards from brief B5.
    [Serializable] public class HazardBalance
    {
        public float spikeDamage, spikeKnockback, bridgeCollapseDelaySeconds, bridgeReturnSeconds;
        public float logDamage, logKnockback;
    }

    [Serializable] public class LifeSwapBalance
    {
        public float slowMotionTimeScale, slowMotionRealSeconds, nextNinjaInvulnerableSeconds;
        public float missionFailedRealSeconds;
    }

    [Serializable] public class PitBalance
    {
        public float damagePercentOfMaxHp, invulnerableSeconds;
    }

    [Serializable] public class PickupBalance
    {
        public float healthScrollHeal;
        public int scrollsPerLevelMin, scrollsPerLevelMax, orbsPerLevelMin, orbsPerLevelMax;
    }

    [Serializable] public class FeelBalance
    {
        public float hitstopLightSeconds, hitstopHeavySeconds, hitInvulnerableSeconds;
        public float enemyTelegraphMinSeconds, bossTelegraphMinSeconds;
        public float shakeHeavyAmplitude, shakeHeavySeconds;
    }

    // Side-scrolling camera (project facts: slight look-ahead).
    [Serializable] public class CameraBalance
    {
        public float orthographicSize, lookAhead, followSeconds, deadZoneY;
    }

    // Root of balance.json.
    [Serializable] public class BalanceFile
    {
        public int schema;
        public string source;
        public string[] assumptions; // values the brief does not fix; each line says which and why
        public NinjaBalance[] ninjas;
        public AttackBalance[] attacks;
        public SwordBalance sword;
        public SmokeBalance smoke;
        public GunsBalance guns;
        public GiantBalance giant;
        public EnemyBalance[] enemies;
        public BossBalance boss;
        public MovementBalance movement;
        public HazardBalance hazards;
        public LifeSwapBalance lifeSwap;
        public PitBalance pits;
        public PickupBalance pickups;
        public int checkpointsPerLevel;
        public FeelBalance feel;
        public CameraBalance camera;

        public NinjaBalance Ninja(string id) => Array.Find(ninjas, n => n.id == id);
        public AttackBalance Attack(string id) => Array.Find(attacks, a => a.id == id);
        public EnemyBalance Enemy(string id) => Array.Find(enemies, e => e.id == id);
    }

    // The imported balance asset, generated by the importer from Tools/data/balance.json.
    // Gameplay code reads numbers from here, never from literals.
    public class BalanceDatabase : ScriptableObject
    {
        public BalanceFile Values;
    }

    // Runtime access to the imported balance, loaded once from Resources/Balance.
    // Tests may assign Override with values parsed from the JSON.
    public static class Balance
    {
        public static BalanceFile Override;
        static BalanceFile loaded;

        public static BalanceFile Values
        {
            get
            {
                if (Override != null) return Override;
                if (loaded == null)
                {
                    var db = Resources.Load<BalanceDatabase>("Balance");
                    if (db == null) throw new InvalidOperationException("Resources/Balance is missing; run FSMenu.BuildEverything");
                    loaded = db.Values;
                }
                return loaded;
            }
        }
    }
}

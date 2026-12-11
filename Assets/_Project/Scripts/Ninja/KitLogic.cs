using System;
using System.Collections.Generic;

namespace FourShadows.Ninja
{
    // The ninja rules as plain classes with no Unity objects, so EditMode tests can check them directly.
    // The kit components own one of each and tick them with gameplay time.

    // A countdown that starts when used.
    public class Cooldown
    {
        public float Duration;
        public float Remaining { get; private set; }
        public bool Ready => Remaining <= 0f;
        public float Fraction => Duration > 0f ? Remaining / Duration : 0f;

        public Cooldown(float duration) { Duration = duration; }
        public void Start() => Remaining = Duration;
        public void Reset() => Remaining = 0f;
        public void Tick(float dt) => Remaining = Math.Max(0f, Remaining - dt);
    }

    // D3: smoke charges, max 3, +1 every 5 s, full on spawn.
    public class SmokeCharges
    {
        public readonly int Max;
        public readonly float RegenSeconds;
        public int Current { get; private set; }
        public float RegenProgress { get; private set; } // 0..1 towards the next charge

        public SmokeCharges(int max, float regenSeconds)
        {
            Max = max;
            RegenSeconds = regenSeconds;
            Refill();
        }

        public void Refill() { Current = Max; RegenProgress = 0f; }

        public bool TrySpend(int cost)
        {
            if (Current < cost) return false;
            Current -= cost;
            return true;
        }

        public void Tick(float dt)
        {
            if (Current >= Max) { RegenProgress = 0f; return; }
            RegenProgress += dt / RegenSeconds;
            while (RegenProgress >= 1f && Current < Max)
            {
                RegenProgress -= 1f;
                Current++;
            }
            if (Current >= Max) RegenProgress = 0f;
        }
    }

    // Guns: six-round magazine, 1.2 s reload, automatic reload when the last round is fired.
    public class Magazine
    {
        public readonly int Size;
        public readonly float ReloadSeconds;
        public int Rounds { get; private set; }
        public bool Reloading { get; private set; }
        public float ReloadRemaining { get; private set; }

        public Magazine(int size, float reloadSeconds)
        {
            Size = size;
            ReloadSeconds = reloadSeconds;
            Rounds = size;
        }

        // Fires one round if possible. An empty magazine starts reloading by itself.
        public bool TryFire()
        {
            if (Reloading || Rounds <= 0) { if (!Reloading) StartReload(); return false; }
            Rounds--;
            if (Rounds == 0) StartReload();
            return true;
        }

        public bool StartReload()
        {
            if (Reloading || Rounds >= Size) return false;
            Reloading = true;
            ReloadRemaining = ReloadSeconds;
            return true;
        }

        public void Tick(float dt)
        {
            if (!Reloading) return;
            ReloadRemaining -= dt;
            if (ReloadRemaining <= 0f)
            {
                Reloading = false;
                ReloadRemaining = 0f;
                Rounds = Size;
            }
        }

        public void Refill() { Reloading = false; ReloadRemaining = 0f; Rounds = Size; }
    }

    // D4: guard meter 100. Blocked damage drains it; it refills 20 per second while not blocking;
    // at 0 comes Guard Break.
    public class GuardMeter
    {
        public readonly float Max, RefillPerSecond;
        public float Current { get; private set; }
        public float Fraction => Max > 0f ? Current / Max : 0f;

        public GuardMeter(float max, float refillPerSecond)
        {
            Max = max;
            RefillPerSecond = refillPerSecond;
            Current = max;
        }

        // Returns true when this hit broke the guard.
        public bool Drain(float blockedDamage)
        {
            if (Current <= 0f) return false;
            Current = Math.Max(0f, Current - blockedDamage);
            return Current <= 0f;
        }

        public void Tick(float dt, bool blocking)
        {
            if (!blocking) Current = Math.Min(Max, Current + RefillPerSecond * dt);
        }

        public void Refill() => Current = Max;
    }

    public static class BlockMath
    {
        // D4: block takes 80 % less damage.
        public static float Reduce(float damage, float reduction) => damage * (1f - reduction);

        // D4: block pressed at most 0.15 s before a hit lands is a parry.
        public static bool IsParry(float blockPressedAt, float hitAt, float window) =>
            blockPressedAt >= 0f && hitAt >= blockPressedAt && hitAt - blockPressedAt <= window;
    }

    // The Sword's three-hit combo: each press within the cancel window continues the chain.
    public class ComboChain
    {
        public int Step { get; private set; } // 0 = idle, 1..3 = the hit playing
        float sinceLast;

        public void Tick(float dt) => sinceLast += dt;

        // Returns the next hit (1..3); resetSeconds after a hit ends, the chain starts over.
        public int Next(float resetSeconds, float lastHitLength)
        {
            if (Step == 0 || Step >= 3 || sinceLast > lastHitLength + resetSeconds) Step = 1;
            else Step++;
            sinceLast = 0f;
            return Step;
        }

        public void Reset() { Step = 0; sinceLast = 0f; }
    }

    // D1: the squad order is shuffled at the start of every level attempt with a seeded random order.
    public static class SquadOrder
    {
        public static readonly string[] Ninjas = { "sword", "smoke", "guns", "giant" };

        public static List<string> Shuffle(int seed)
        {
            var order = new List<string>(Ninjas);
            var rng = new Random(seed);
            for (int i = order.Count - 1; i > 0; i--) // Fisher-Yates
            {
                int j = rng.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order;
        }

        // A forced order from -qa-order: the named ninja first, then any missing ones in the fixed order.
        public static List<string> FromForced(IList<string> forced)
        {
            var order = new List<string>();
            foreach (var id in forced) if (Array.IndexOf(Ninjas, id) >= 0 && !order.Contains(id)) order.Add(id);
            foreach (var id in Ninjas) if (!order.Contains(id)) order.Add(id);
            return order;
        }
    }

    public enum Drop { None, HealthScroll, SpiritOrb }

    // D6: enemies drop a scroll 12 % and an orb 8 % of the time; one roll decides, so an enemy drops at
    // most one pickup.
    public static class DropTable
    {
        public static Drop Roll(Random rng, float scrollChance, float orbChance)
        {
            double r = rng.NextDouble();
            if (r < scrollChance) return Drop.HealthScroll;
            if (r < scrollChance + orbChance) return Drop.SpiritOrb;
            return Drop.None;
        }
    }
}

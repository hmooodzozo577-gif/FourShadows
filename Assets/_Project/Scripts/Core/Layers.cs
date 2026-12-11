using UnityEngine;

namespace FourShadows.Core
{
    // Physics layers. The numbers are fixed so code does not depend on layer names; ProjectSetup writes the
    // same names into the TagManager for readability in the Editor.
    public static class Layers
    {
        public const int Ground = 8;        // solid tiles, gates, planks, moving platforms
        public const int OneWay = 9;        // one-way platforms (PlatformEffector2D)
        public const int Player = 10;       // the active ninja's body
        public const int Enemy = 11;        // enemy and boss bodies
        public const int PlayerHurtbox = 12;
        public const int EnemyHurtbox = 13;
        public const int Pickup = 14;
        public const int Trigger = 15;      // checkpoints, arena trigger, level finish
        public const int Hazard = 16;       // spikes, swinging logs

        public static readonly (int layer, string name)[] Named =
        {
            (Ground, "Ground"), (OneWay, "OneWay"), (Player, "Player"), (Enemy, "Enemy"),
            (PlayerHurtbox, "PlayerHurtbox"), (EnemyHurtbox, "EnemyHurtbox"), (Pickup, "Pickup"),
            (Trigger, "Trigger"), (Hazard, "Hazard"),
        };

        public static int Mask(params int[] layers)
        {
            int mask = 0;
            foreach (int l in layers) mask |= 1 << l;
            return mask;
        }

        public static readonly int Solid = Mask(Ground);
        public static readonly int Walkable = Mask(Ground, OneWay);

        // Which layers touch. Bodies collide only with the world; triggers report to the player's body;
        // hurtboxes are found by explicit overlap queries, so they collide with nothing.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ConfigureCollisionMatrix()
        {
            for (int a = 0; a < 32; a++)
                for (int b = 0; b < 32; b++)
                    if (a >= Ground || b >= Ground) Physics2D.IgnoreLayerCollision(a, b, true);

            void Touch(int a, int b) => Physics2D.IgnoreLayerCollision(a, b, false);
            Touch(Player, Ground); Touch(Player, OneWay);
            Touch(Enemy, Ground); Touch(Enemy, OneWay);
            Touch(Player, Pickup); Touch(Player, Trigger); Touch(Player, Hazard);
            Touch(Ground, 0); Touch(OneWay, 0); // Default-layer debris and grenades bounce on the world
        }
    }
}

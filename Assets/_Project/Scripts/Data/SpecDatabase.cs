using System;
using System.Collections.Generic;
using UnityEngine;

namespace FourShadows.Data
{
    public class SpecDatabase : ScriptableObject
    {
        public EnemySpec[] enemies;
        public BossSpec[] bosses;

        public EnemySpec Enemy(string id) => Array.Find(enemies, e => e.id == id);
        public BossSpec Boss(string id) => Array.Find(bosses, b => b.id == id);
    }
}

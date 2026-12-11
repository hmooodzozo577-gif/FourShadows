using System;
using System.Collections.Generic;
using System.IO;
using FourShadows.Data;
using UnityEditor;
using UnityEngine;

namespace FourShadows.EditorTools
{
    // Imports the enemy and boss specs (B10) into Assets/_Project/Data/Resources/Specs.asset and checks
    // them against the Feel rules: enemy windups of at least 0.35 s, boss windups of at least 0.5 s and boss
    // recoveries of at least 0.6 s (B4), phases that cover the boss's HP from full to 0.
    public static class SpecImporter
    {
        public const string AssetPath = "Assets/_Project/Data/Resources/Specs.asset";

        public static SpecDatabase ImportToAsset()
        {
            var db = Load(out var problems);
            if (problems.Count > 0) throw new InvalidDataException("Spec problems:\n" + string.Join("\n", problems));
            ProjectSetup.EnsureFolder("Assets/_Project/Data/Resources");
            var asset = AssetDatabase.LoadAssetAtPath<SpecDatabase>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<SpecDatabase>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }
            asset.enemies = db.enemies;
            asset.bosses = db.bosses;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SpecImporter] {db.enemies.Length} enemies, {db.bosses.Length} bosses -> {AssetPath}");
            return asset;
        }

        public static SpecDatabase Load(out List<string> problems)
        {
            problems = new List<string>();
            var feel = BalanceImporter.Load().feel;
            var enemies = new List<EnemySpec>();
            foreach (var path in Handoff.List("specs/enemies", "enemy_*.json"))
            {
                var spec = Specs.ParseEnemy(Json.ParseObject(File.ReadAllText(path)));
                if (spec.attacks.Length == 0) problems.Add(spec.id + ": no attacks");
                foreach (var a in spec.attacks)
                    if (a.windup < feel.enemyTelegraphMinSeconds)
                        problems.Add($"{spec.id}.{a.id}: windup {a.windup} s is below the {feel.enemyTelegraphMinSeconds} s minimum");
                if (spec.hp <= 0) problems.Add(spec.id + ": hp must be positive");
                enemies.Add(spec);
                Debug.Log("[SpecImporter] " + Handoff.Describe(path));
            }
            var bosses = new List<BossSpec>();
            foreach (var path in Handoff.List("specs/bosses", "boss_*.json"))
            {
                var spec = Specs.ParseBoss(Json.ParseObject(File.ReadAllText(path)));
                foreach (var a in spec.attacks)
                {
                    if (a.windup < feel.bossTelegraphMinSeconds)
                        problems.Add($"{spec.id}.{a.id}: windup {a.windup} s is below the {feel.bossTelegraphMinSeconds} s minimum");
                    if (a.recover < 0.6f) problems.Add($"{spec.id}.{a.id}: recovery {a.recover} s is below 0.6 s");
                }
                float expect = spec.hp;
                foreach (var p in spec.phases)
                {
                    if (Math.Abs(p.hpFrom - expect) > 0.01f) problems.Add($"{spec.id} phase {p.phase}: starts at {p.hpFrom}, expected {expect}");
                    expect = p.hpTo;
                    if (p.weights == null || p.weights.Length != p.attacks.Length) problems.Add($"{spec.id} phase {p.phase}: weights do not match attacks");
                    foreach (var id in p.attacks) if (spec.Attack(id) == null) problems.Add($"{spec.id} phase {p.phase}: unknown attack {id}");
                }
                if (Math.Abs(expect) > 0.01f) problems.Add($"{spec.id}: phases end at {expect} HP, expected 0");
                bosses.Add(spec);
                Debug.Log("[SpecImporter] " + Handoff.Describe(path));
            }
            var db = ScriptableObject.CreateInstance<SpecDatabase>();
            db.enemies = enemies.ToArray();
            db.bosses = bosses.ToArray();
            return db;
        }
    }
}

using System;
using System.IO;
using System.Linq;
using FourShadows.Data;
using UnityEditor;
using UnityEngine;

namespace FourShadows.EditorTools
{
    // Turns Tools/data/balance.json into the Balance asset that the game reads at runtime (brief 7.3).
    // Run it from the menu "Four Shadows > Import Balance" or as part of FSMenu.BuildEverything.
    public static class BalanceImporter
    {
        public const string JsonRelativePath = "Tools/data/balance.json";
        // In a Resources folder so the game loads it by name (Data.Balance.Values).
        public const string AssetPath = "Assets/_Project/Data/Resources/Balance.asset";
        const string OldAssetPath = "Assets/_Project/Data/Balance.asset"; // M0 location
        static readonly string[] NinjaOrder = { "sword", "smoke", "guns", "giant" };

        [MenuItem("Four Shadows/Import Balance")]
        static void ImportFromMenu() => ImportToAsset();

        // Reads and validates the JSON, then writes the asset. Re-running with the same JSON changes nothing.
        public static BalanceDatabase ImportToAsset()
        {
            var values = Load();
            ProjectSetup.EnsureFolder("Assets/_Project/Data/Resources");
            if (AssetDatabase.LoadAssetAtPath<BalanceDatabase>(OldAssetPath) != null)
            {
                string error = AssetDatabase.MoveAsset(OldAssetPath, AssetPath); // keeps the GUID
                if (!string.IsNullOrEmpty(error)) throw new IOException("Could not move the balance asset: " + error);
            }
            var db = AssetDatabase.LoadAssetAtPath<BalanceDatabase>(AssetPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<BalanceDatabase>();
                AssetDatabase.CreateAsset(db, AssetPath);
            }

            db.Values = values;
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Debug.Log("[BalanceImporter] Imported " + JsonRelativePath + " into " + AssetPath);
            return db;
        }

        // Reads and validates the JSON without touching any asset. Tests use this to compare with the asset.
        public static BalanceFile Load()
        {
            string fullPath = Path.Combine(ProjectRoot(), JsonRelativePath);
            if (!File.Exists(fullPath)) throw new FileNotFoundException("Balance file is missing", fullPath);
            return Parse(File.ReadAllText(fullPath));
        }

        // Parses and validates balance JSON text. Throws InvalidDataException when the data breaks a rule.
        public static BalanceFile Parse(string json)
        {
            var values = JsonUtility.FromJson<BalanceFile>(json);
            if (values == null) throw new InvalidDataException("Balance JSON could not be parsed");
            Validate(values);
            return values;
        }

        public static string ProjectRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        // Structural checks. The values themselves are checked against the brief by BalanceImportTests.
        static void Validate(BalanceFile v)
        {
            Require(v.schema == 1, "Unsupported balance schema: " + v.schema);
            Require(v.ninjas != null && v.ninjas.Select(n => n.id).SequenceEqual(NinjaOrder),
                "balance.json must list the four ninja in the order sword, smoke, guns, giant");
            Require(v.attacks != null && v.attacks.Length > 0, "balance.json has no attacks");
            Require(v.attacks.Select(a => a.id).Distinct().Count() == v.attacks.Length, "balance.json has duplicate attack ids");
            Require(v.attacks.All(a => NinjaOrder.Contains(a.owner)), "every attack needs an owner from the four ninja");
            Require(v.enemies != null && v.enemies.Length > 0, "balance.json has no enemies");
            Require(v.boss != null, "balance.json has no boss");
            Require(v.sword != null && v.smoke != null && v.guns != null && v.giant != null, "a ninja section is missing");
            Require(v.movement != null && v.hazards != null && v.lifeSwap != null && v.pits != null &&
                    v.pickups != null && v.feel != null && v.camera != null, "a shared section is missing");
            foreach (var a in v.attacks)
            {
                Require(a.box == null || a.box.Length == 0 || a.box.Length == 4, a.id + ": box must be [x, y, w, h]");
                Require(a.duration <= 0 || a.startup + a.active <= a.duration + 0.0001f, a.id + ": the hitbox window must sit inside the attack's total time (B4)");
            }
            foreach (var n in v.ninjas)
                Require(n.bodyWidth > 0 && n.bodyHeight > 0, n.id + ": body size missing");

            float phaseTotal = v.boss.phaseCount * v.boss.phaseHp;
            Require(Math.Abs(phaseTotal - v.boss.hp) < 0.001f,
                $"Boss HP {v.boss.hp} does not equal {v.boss.phaseCount} phases of {v.boss.phaseHp}");

            foreach (var e in v.enemies)
            {
                Require(e.dropScrollChance >= 0 && e.dropScrollChance <= 1 && e.dropOrbChance >= 0 && e.dropOrbChance <= 1,
                    e.id + ": drop chances must be fractions between 0 and 1");
            }
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
        }
    }
}

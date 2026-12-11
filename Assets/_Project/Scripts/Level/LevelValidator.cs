using System;
using System.Collections.Generic;
using System.Linq;
using FourShadows.Data;
using UnityEngine;

namespace FourShadows.Level
{
    // Checks a map against the B5 rules. LevelBuilder runs it before building a level scene, and an
    // EditMode test runs it on every map. The test map L0_gym only has to pass rules 2 and 3.
    public static class LevelValidator
    {
        public const int GiantHeadroomTiles = 3;   // the Armored Giant is 2.7 u tall
        public const int MaxGap = 3;               // D7: gaps of at most 3 tiles at equal height
        public const int MaxStepUp = 2;            // D7: step-ups of at most 2 tiles
        public const int EnemySafeDistance = 8;    // rule 6
        public const int TeachDistance = 5;        // rule 4 proxy: a type's first appearance stands alone

        public class Result
        {
            public readonly List<string> Errors = new List<string>();
            public readonly List<int> PitColumns = new List<int>();
            public int ReachableCells;
            public bool Ok => Errors.Count == 0;
            public override string ToString() => Ok ? "OK" : string.Join("\n", Errors);
        }

        public static Result Validate(LevelMap map, LevelMeta meta, bool fullRules)
        {
            var r = new Result();
            var platform = PlatformCells(map, meta);
            var starts = map.FindAll('P');
            var checkpoints = map.FindAll('C');

            if (fullRules) CheckRule1(map, r, starts, checkpoints);
            for (int x = 0; x < map.Width; x++) if (map.IsPitColumn(x)) r.PitColumns.Add(x);
            if (r.PitColumns.Contains(0) || r.PitColumns.Contains(map.Width - 1))
                r.Errors.Add("Rule 3: the first and last columns must not be pits; the level is bounded by walls (project facts)");

            if (starts.Count >= 1) CheckRule2(map, meta, platform, starts[0], checkpoints, r);
            else if (!fullRules) r.Errors.Add("The map has no player start P");

            if (!fullRules) return r;
            CheckRule4(map, r);
            CheckRule5(map, r);
            CheckRule6(map, r, starts, checkpoints);
            if (map.Width < 260 || map.Width > 360) r.Errors.Add($"Rule 7: Level 1 must be 260-360 tiles wide, this map is {map.Width}");
            if (map.Height < 18 || map.Height > 30) r.Errors.Add($"Rule 7: Level 1 must be 18-30 tiles tall, this map is {map.Height}");
            return r;
        }

        static void CheckRule1(LevelMap map, Result r, List<Vector2Int> starts, List<Vector2Int> checkpoints)
        {
            if (starts.Count != 1) r.Errors.Add($"Rule 1: exactly one P is required, found {starts.Count}");
            if (checkpoints.Count != 3) r.Errors.Add($"Rule 1: exactly three C are required, found {checkpoints.Count}");
            var x = map.FindAll('X');
            var g = map.FindAll('G');
            var f = map.FindAll('F');
            if (x.Count == 0 || g.Count == 0 || f.Count == 0) { r.Errors.Add("Rule 1: the map needs X, G and F"); return; }
            if (x[0].x >= g[0].x) r.Errors.Add("Rule 1: X must come before G");
            if (f[0].x <= g[0].x) r.Errors.Add("Rule 1: F must come after the arena");
            if (checkpoints.Count == 3 && checkpoints[2].x >= x[0].x) r.Errors.Add("Rule 1: C3 must stand before the boss arena");
            if (checkpoints.Count == 3 && x[0].x - checkpoints[2].x > 30) r.Errors.Add("Rule 1: C3 must stand just before the boss arena (within 30 tiles of X)");
        }

        // Rule 2 (D7): the Giant, with no ability, reaches every checkpoint, the arena trigger and the finish.
        static void CheckRule2(LevelMap map, LevelMeta meta, bool[,] platform, Vector2Int start, List<Vector2Int> checkpoints, Result r)
        {
            var reach = GiantReachable(map, platform, start);
            r.ReachableCells = reach.Count;
            var targets = new List<(string name, Vector2Int at)>();
            for (int i = 0; i < checkpoints.Count; i++) targets.Add(("C" + (i + 1), checkpoints[i]));
            foreach (var c in new[] { 'X', 'G', 'F' })
                foreach (var at in map.FindAll(c)) targets.Add((c.ToString(), at));
            foreach (var t in targets)
            {
                var ground = GroundBelow(map, platform, t.at.x, t.at.y);
                if (ground == null || !reach.Contains(ground.Value))
                    r.Errors.Add($"Rule 2: the Armored Giant cannot reach {t.name} at ({t.at.x}, {t.at.y}) without abilities (gaps <= {MaxGap}, step-ups <= {MaxStepUp})");
            }
        }

        // Every standable cell the Giant can reach from the start: walking, step-ups of up to 2 tiles,
        // jumps over gaps of up to 3 tiles at equal height, drops of any height and dropping through
        // one-way platforms. Moving platforms count as ground along their whole path.
        public static HashSet<Vector2Int> GiantReachable(LevelMap map, bool[,] platform, Vector2Int start)
        {
            var seen = new HashSet<Vector2Int>();
            var first = GroundBelow(map, platform, start.x, start.y);
            if (first == null) return seen;
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(first.Value);
            seen.Add(first.Value);
            while (queue.Count > 0)
            {
                var a = queue.Dequeue();
                foreach (var b in Moves(map, platform, a))
                    if (seen.Add(b)) queue.Enqueue(b);
            }
            return seen;
        }

        static IEnumerable<Vector2Int> Moves(LevelMap map, bool[,] platform, Vector2Int a)
        {
            for (int dx = -(MaxGap + 1); dx <= MaxGap + 1; dx++)
            {
                if (dx == 0) continue;
                int x2 = a.x + dx;
                if (x2 < 0 || x2 >= map.Width) continue;
                int adx = Math.Abs(dx);
                // Step up (with at most one empty column in between) or land at equal height.
                for (int dy = MaxStepUp; dy >= 0; dy--)
                {
                    if (dy > 0 && adx > 2) continue;
                    var b = new Vector2Int(x2, a.y + dy);
                    if (Standable(map, platform, b.x, b.y) && ArcClear(map, a, b)) yield return b;
                }
                // Drop: walk or jump off and fall to the first ground below in column x2.
                if (ArcClear(map, a, new Vector2Int(x2, a.y)))
                {
                    var below = GroundBelow(map, platform, x2, a.y - 1);
                    if (below != null) yield return below.Value;
                }
            }
            // Down + Jump through a one-way platform.
            if (map.IsOneWay(a.x, a.y - 1))
            {
                var below = GroundBelow(map, platform, a.x, a.y - 2);
                if (below != null) yield return below.Value;
            }
        }

        // The body (3 tiles tall) fits along the straight line between the two cells at the higher level.
        static bool ArcClear(LevelMap map, Vector2Int a, Vector2Int b)
        {
            int top = Math.Max(a.y, b.y);
            int x0 = Math.Min(a.x, b.x), x1 = Math.Max(a.x, b.x);
            for (int x = x0; x <= x1; x++)
                for (int y = top; y < top + GiantHeadroomTiles; y++)
                    if (map.IsSolid(x, y)) return false;
            return true;
        }

        public static bool Standable(LevelMap map, bool[,] platform, int x, int y)
        {
            if (x < 0 || x >= map.Width || y < 1 || y >= map.Height) return false;
            char c = map[x, y];
            if (c == '#' || c == '^' || c == '=') return false;
            char below = map[x, y - 1];
            bool ground = below == '#' || below == '=' || below == 'B' || platform[x, y - 1];
            if (!ground) return false;
            for (int h = 0; h < GiantHeadroomTiles; h++) if (map.IsSolid(x, y + h)) return false;
            return true;
        }

        public static Vector2Int? GroundBelow(LevelMap map, bool[,] platform, int x, int y)
        {
            for (int yy = Math.Min(y, map.Height - 1); yy >= 1; yy--)
            {
                if (map.IsSolid(x, yy)) return null;
                if (Standable(map, platform, x, yy)) return new Vector2Int(x, yy);
            }
            return null;
        }

        // Tiles a moving platform passes over, from its start tile along its path (B5 meta "path").
        public static bool[,] PlatformCells(LevelMap map, LevelMeta meta)
        {
            var cells = new bool[map.Width, map.Height];
            if (meta == null) return cells;
            foreach (var o in meta.ObjectsOfType("M"))
            {
                var at = o.Floats("at");
                var pts = new List<Vector2> { Vector2.zero };
                foreach (var p in o.A("path") ?? new List<object>())
                {
                    var v = (List<object>)p;
                    pts.Add(new Vector2((float)(double)v[0], (float)(double)v[1]));
                }
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    int steps = Mathf.CeilToInt((pts[i + 1] - pts[i]).magnitude) + 1;
                    for (int s = 0; s <= steps; s++)
                    {
                        var p = Vector2.Lerp(pts[i], pts[i + 1], s / (float)steps);
                        int cx = (int)at[0] + Mathf.RoundToInt(p.x), cy = (int)at[1] + Mathf.RoundToInt(p.y);
                        for (int w = 0; w < 3; w++) // platforms are 3 tiles wide
                            if (cx + w >= 0 && cx + w < map.Width && cy >= 0 && cy < map.Height) cells[cx + w, cy] = true;
                    }
                }
            }
            return cells;
        }

        // Rule 4 (teach, then test, then twist), checked as: the first appearance of each enemy and
        // hazard type has no enemy within 5 tiles, so it can be read on its own.
        static void CheckRule4(LevelMap map, Result r)
        {
            var enemies = new List<Vector2Int>();
            foreach (char e in LevelMap.EnemyChars) enemies.AddRange(map.FindAll(e));
            foreach (char type in LevelMap.EnemyChars.Concat(LevelMap.HazardChars))
            {
                var all = map.FindAll(type);
                if (all.Count == 0) continue;
                var first = all[0];
                foreach (var e in enemies)
                {
                    if (e == first) continue;
                    if (Math.Abs(e.x - first.x) < TeachDistance && Math.Abs(e.y - first.y) < TeachDistance)
                    {
                        r.Errors.Add($"Rule 4: the first '{type}' at ({first.x}, {first.y}) is not alone: another enemy stands at ({e.x}, {e.y})");
                        break;
                    }
                }
            }
        }

        static void CheckRule5(LevelMap map, Result r)
        {
            int scrolls = map.FindAll('+').Count, orbs = map.FindAll('*').Count;
            if (scrolls < 2 || scrolls > 4) r.Errors.Add($"Rule 5: 2-4 Health Scrolls required, found {scrolls}");
            if (orbs < 2 || orbs > 4) r.Errors.Add($"Rule 5: 2-4 Spirit Orbs required, found {orbs}");
        }

        static void CheckRule6(LevelMap map, Result r, List<Vector2Int> starts, List<Vector2Int> checkpoints)
        {
            var safe = starts.Concat(checkpoints).ToList();
            foreach (char e in LevelMap.EnemyChars)
                foreach (var at in map.FindAll(e))
                    foreach (var s in safe)
                        if (Math.Max(Math.Abs(at.x - s.x), Math.Abs(at.y - s.y)) < EnemySafeDistance)
                            r.Errors.Add($"Rule 6: enemy '{e}' at ({at.x}, {at.y}) stands within {EnemySafeDistance} tiles of a checkpoint or the start at ({s.x}, {s.y})");
        }
    }
}

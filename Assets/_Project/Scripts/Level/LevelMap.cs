using System;
using System.Collections.Generic;
using FourShadows.Data;
using UnityEngine;

namespace FourShadows.Level
{
    // An ASCII level map in the B5 format: one character per tile, rows written top to bottom, so the
    // bottom row is y = 0 and tile (x, y) covers x..x+1, y..y+1 in world units.
    public class LevelMap
    {
        public readonly int Width, Height;
        readonly char[,] cells;

        public const string Solid = "#";
        public static readonly HashSet<char> EnemyChars = new HashSet<char> { 'E', 'A', 'T', 'S', 'K', 'R', 'U', 'O', 'H' };
        public static readonly HashSet<char> HazardChars = new HashSet<char> { '^', 'B', 'L', 'M', 'V', 'Y', 'Z', 'W', '<', '>', '!' };
        const string Known = ".#=^BLMVYZW<>!DkCP+*EATSKRUOHXGF";

        LevelMap(int w, int h, char[,] c) { Width = w; Height = h; cells = c; }

        public static LevelMap Parse(string text)
        {
            var lines = new List<string>(text.Replace("\r", "").Split('\n'));
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            if (lines.Count == 0) throw new FormatException("The map is empty");
            int width = lines[0].Length;
            var grid = new char[width, lines.Count];
            for (int row = 0; row < lines.Count; row++)
            {
                string line = lines[row];
                if (line.IndexOf('\t') >= 0) throw new FormatException($"Row {row + 1} contains a tab (B5 forbids tabs)");
                if (line.Length != width) throw new FormatException($"Row {row + 1} has {line.Length} characters, expected {width} (B5: every row has the same length)");
                for (int x = 0; x < width; x++)
                {
                    char c = line[x];
                    if (Known.IndexOf(c) < 0) throw new FormatException($"Unknown map character '{c}' at row {row + 1}, column {x + 1}");
                    grid[x, lines.Count - 1 - row] = c;
                }
            }
            return new LevelMap(width, lines.Count, grid);
        }

        public char this[int x, int y] => x < 0 || y < 0 || x >= Width || y >= Height ? '.' : cells[x, y];

        // A copy with some tiles replaced (project-side fixes to a design map, Tools/data/level_patches.json).
        public LevelMap WithTiles(IEnumerable<(Vector2Int at, char tile)> tiles)
        {
            var c = (char[,])cells.Clone();
            foreach (var (at, tile) in tiles)
                if (at.x >= 0 && at.y >= 0 && at.x < Width && at.y < Height) c[at.x, at.y] = tile;
            return new LevelMap(Width, Height, c);
        }

        public bool IsSolid(int x, int y) => this[x, y] == '#';
        public bool IsOneWay(int x, int y) => this[x, y] == '=';

        public List<Vector2Int> FindAll(char c)
        {
            var list = new List<Vector2Int>();
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    if (cells[x, y] == c) list.Add(new Vector2Int(x, y));
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }

        // Neighbour mask for autotiling (B6): N = 1, E = 2, S = 4, W = 8, set when that neighbour is solid.
        // Outside the map counts as solid, so the level border has no seams.
        public int SolidMask(int x, int y)
        {
            bool S(int px, int py) => px < 0 || px >= Width || py < 0 || py >= Height || cells[px, py] == '#';
            return (S(x, y + 1) ? 1 : 0) | (S(x + 1, y) ? 2 : 0) | (S(x, y - 1) ? 4 : 0) | (S(x - 1, y) ? 8 : 0);
        }

        // B5 rule 3: a pit is any column with no ground all the way down to the bottom row.
        public bool IsPitColumn(int x)
        {
            for (int y = 0; y < Height; y++)
            {
                char c = this[x, y];
                if (c == '#' || c == '=' || c == 'B') return false;
            }
            return true;
        }
    }

    // <level>.meta.json (B5).
    public class LevelMeta
    {
        public string id, name, music, bossMusic, ambience, tileset;
        public List<(string layer, float factor)> parallax = new List<(string, float)>();
        public List<Dictionary<string, object>> objects = new List<Dictionary<string, object>>();
        public List<Prompt> prompts = new List<Prompt>();

        // A tutorial prompt (B5). Prompts without a tile ("at": null) are shown by a game event instead of
        // standing in the level; showFor limits a prompt to one ninja; variants add a line per ninja.
        public class Prompt
        {
            public Vector2Int at;
            public bool placed;
            public string id, text, gamepadText, showFor, trigger;
            public Dictionary<string, string> variants = new Dictionary<string, string>();
        }
        public bool hasBossArena;
        public Vector2Int arenaX, arenaY;
        public string boss;
        public Vector2 cameraMin, cameraMax;
        public List<(string id, int from, int to, string beat)> sections = new List<(string, int, int, string)>();
        public List<(string prop, Vector2Int at, bool auto)> decor = new List<(string, Vector2Int, bool)>();
        public List<string> arenaGates = new List<string>();

        public static LevelMeta Parse(string json)
        {
            var o = Json.ParseObject(json);
            var meta = new LevelMeta
            {
                id = o.S("id"), name = o.S("name"), music = o.S("music"), bossMusic = o.S("bossMusic"),
                ambience = o.S("ambience"), tileset = o.S("tileset"),
            };
            foreach (var p in o.A("parallax") ?? new List<object>())
            {
                var d = (Dictionary<string, object>)p;
                meta.parallax.Add((d.S("layer"), d.F("factor")));
            }
            foreach (var p in o.A("objects") ?? new List<object>()) meta.objects.Add((Dictionary<string, object>)p);
            foreach (var p in o.A("prompts") ?? new List<object>())
            {
                var d = (Dictionary<string, object>)p;
                var at = d.Floats("at");
                var pr = new Prompt
                {
                    placed = at != null && at.Length >= 2,
                    at = at != null && at.Length >= 2 ? new Vector2Int((int)at[0], (int)at[1]) : Vector2Int.zero,
                    id = d.S("id"), text = d.S("text"), gamepadText = d.S("gamepadText", d.S("text")),
                    showFor = d.S("showFor"), trigger = d.S("trigger"),
                };
                var variants = d.O("variants");
                if (variants != null) foreach (var kv in variants) pr.variants[kv.Key] = kv.Value as string;
                meta.prompts.Add(pr);
            }
            foreach (var p in o.A("sections") ?? new List<object>())
            {
                var d = (Dictionary<string, object>)p;
                var x = d.Floats("x");
                meta.sections.Add((d.S("id"), (int)x[0], (int)x[1], d.S("beat")));
            }
            var arena = o.O("bossArena");
            if (arena != null)
            {
                meta.hasBossArena = true;
                var ax = arena.Floats("x");
                var ay = arena.Floats("y");
                meta.arenaX = new Vector2Int((int)ax[0], (int)ax[1]);
                meta.arenaY = new Vector2Int((int)ay[0], (int)ay[1]);
                meta.boss = arena.S("boss");
                foreach (var g in arena.A("gates") ?? new List<object>()) meta.arenaGates.Add(g as string);
            }
            foreach (var p in o.A("decor") ?? new List<object>())
            {
                var d = (Dictionary<string, object>)p;
                var at = d.Floats("at");
                if (at == null || at.Length < 2) continue;
                meta.decor.Add((d.S("prop"), new Vector2Int((int)at[0], (int)at[1]), d.B("auto")));
            }
            var cam = o.O("cameraBounds");
            if (cam != null)
            {
                var min = cam.Floats("min");
                var max = cam.Floats("max");
                meta.cameraMin = new Vector2(min[0], min[1]);
                meta.cameraMax = new Vector2(max[0], max[1]);
            }
            return meta;
        }

        public IEnumerable<Dictionary<string, object>> ObjectsOfType(string type)
        {
            foreach (var o in objects)
                if (o.S("type") == type) yield return o;
        }

        public Dictionary<string, object> ObjectAt(int x, int y, string type)
        {
            foreach (var o in objects)
            {
                var at = o.Floats("at");
                if (o.S("type") == type && at != null && (int)at[0] == x && (int)at[1] == y) return o;
            }
            return null;
        }
    }
}

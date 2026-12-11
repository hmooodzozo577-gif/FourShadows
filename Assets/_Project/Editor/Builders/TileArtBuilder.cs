using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace FourShadows.EditorTools
{
    // Level tiles in the B6 autotile layout: tile index = 4-bit neighbour mask (N 1, E 2, S 4, W 8), 200 px
    // per tile imported at 200 PPU (B1). The design tileset's cells are used when they have been imported;
    // otherwise placeholder tiles (brief 7.4: dark blocks with an edge line) drawn here.
    // Builds a RuleTile from the 16 masks and three one-way platform tiles. PNGs are only rewritten when
    // their pixels change, so running it twice changes nothing.
    public static class TileArtBuilder
    {
        public const string Folder = "Assets/_Project/Art/Tiles/Placeholder";
        public const string GroundRuleTilePath = Folder + "/L1_ground_rule.asset";
        public static string OneWayTilePath(string part) => Folder + "/L1_oneway_" + part + ".asset";
        const int Px = 200;

        static readonly Color32 Fill = new Color32(0x16, 0x20, 0x1C, 0xFF);
        static readonly Color32 FillDeep = new Color32(0x10, 0x18, 0x15, 0xFF);
        static readonly Color32 Moss = new Color32(0x2F, 0x5D, 0x46, 0xFF);
        static readonly Color32 MossLight = new Color32(0x7F, 0xA0, 0x8A, 0xFF);
        static readonly Color32 Edge = new Color32(0x3A, 0x4A, 0x44, 0xFF);
        static readonly Color32 Wood = new Color32(0x3A, 0x2A, 0x1E, 0xFF);
        static readonly Color32 WoodLight = new Color32(0x7A, 0x5A, 0x3A, 0xFF);

        public static void Build()
        {
            ProjectSetup.EnsureFolder(Folder);
            var sprites = new Sprite[16];
            bool changed = false;
            for (int mask = 0; mask < 16; mask++) changed |= WritePng($"tile_{mask:00}", DrawGround(mask));
            changed |= WritePng("oneway_l", DrawOneWay(0));
            changed |= WritePng("oneway_m", DrawOneWay(1));
            changed |= WritePng("oneway_r", DrawOneWay(2));
            if (changed) AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            for (int mask = 0; mask < 16; mask++) sprites[mask] = Design(mask) ?? ImportSprite($"tile_{mask:00}");
            BuildRuleTile(sprites);
            string[] parts = { "l", "m", "r" };
            for (int k = 0; k < 3; k++)
            {
                string part = parts[k];
                var sprite = Design(16 + k) ?? ImportSprite("oneway_" + part);
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(OneWayTilePath(part));
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    AssetDatabase.CreateAsset(tile, OneWayTilePath(part));
                }
                if (tile.sprite != sprite || tile.colliderType != Tile.ColliderType.Grid)
                {
                    tile.sprite = sprite;
                    tile.colliderType = Tile.ColliderType.Grid;
                    EditorUtility.SetDirty(tile);
                }
            }
            AssetDatabase.SaveAssets();
        }

        static void BuildRuleTile(Sprite[] sprites)
        {
            var rule = AssetDatabase.LoadAssetAtPath<RuleTile>(GroundRuleTilePath);
            if (rule == null)
            {
                rule = ScriptableObject.CreateInstance<RuleTile>();
                AssetDatabase.CreateAsset(rule, GroundRuleTilePath);
            }
            rule.m_DefaultSprite = sprites[15];
            rule.m_DefaultColliderType = Tile.ColliderType.Grid;
            rule.m_TilingRules = new List<RuleTile.TilingRule>();
            var positions = new List<Vector3Int> { Vector3Int.up, Vector3Int.right, Vector3Int.down, Vector3Int.left };
            for (int mask = 0; mask < 16; mask++)
            {
                var r = new RuleTile.TilingRule
                {
                    m_Sprites = new[] { sprites[mask] },
                    m_ColliderType = Tile.ColliderType.Grid,
                    m_NeighborPositions = new List<Vector3Int>(positions),
                    m_Neighbors = new List<int>(),
                };
                for (int bit = 0; bit < 4; bit++)
                    r.m_Neighbors.Add((mask & (1 << bit)) != 0 ? RuleTile.TilingRuleOutput.Neighbor.This : RuleTile.TilingRuleOutput.Neighbor.NotThis);
                rule.m_TilingRules.Add(r);
            }
            EditorUtility.SetDirty(rule);
        }

        // Ground: dark fill with soft noise; moss on open tops, an edge line on open sides and bottoms.
        static Color32[] DrawGround(int mask)
        {
            bool n = (mask & 1) != 0, e = (mask & 2) != 0, s = (mask & 4) != 0, w = (mask & 8) != 0;
            var px = new Color32[Px * Px];
            for (int y = 0; y < Px; y++)
                for (int x = 0; x < Px; x++)
                {
                    float noise = Hash(x / 10, y / 10) * 0.5f + Hash(x / 3, y / 3) * 0.2f;
                    Color32 c = Color32.Lerp(Fill, FillDeep, noise);
                    int fromTop = Px - 1 - y;
                    if (!n && fromTop < 30)
                    {
                        // Moss cap with a ragged lower edge.
                        int ragged = 22 + (int)(Hash(x / 6, 7) * 10f);
                        if (fromTop < 5) c = MossLight;
                        else if (fromTop < ragged) c = Moss;
                    }
                    if (!e && x >= Px - 6 && (n || fromTop >= 22)) c = Edge;
                    if (!w && x < 6 && (n || fromTop >= 22)) c = Edge;
                    if (!s && y < 6) c = Edge;
                    px[y * Px + x] = c;
                }
            return px;
        }

        // One-way plank: the top 30 % of the tile (y from 0.7 to 1), with posts at the ends.
        static Color32[] DrawOneWay(int part)
        {
            var px = new Color32[Px * Px];
            for (int y = 0; y < Px; y++)
                for (int x = 0; x < Px; x++)
                {
                    Color32 c = new Color32(0, 0, 0, 0);
                    int fromTop = Px - 1 - y;
                    if (fromTop < 50)
                    {
                        c = fromTop < 10 ? WoodLight : Wood;
                        if (fromTop > 44) c = Edge;
                    }
                    bool post = (part == 0 && x < 24) || (part == 2 && x >= Px - 24);
                    if (post && fromTop < 130) c = fromTop < 10 ? WoodLight : Wood;
                    px[y * Px + x] = c;
                }
            return px;
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        static string PngPath(string name) => Folder + "/" + name + ".png";

        // The design tileset (P3 L1_tileset, cut into cells by Tools/art/build_design_art.py and imported at
        // 200 PPU by DesignArtImporter): cells 0-15 are the autotile masks, 16-18 the one-way left, middle, right.
        public static Sprite Design(int cell) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{DesignArtImporter.Root}/Tiles/L1_tileset/tile_{cell:00}.png");

        static bool WritePng(string name, Color32[] pixels)
        {
            var tex = new Texture2D(Px, Px, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            string full = Path.Combine(BalanceImporter.ProjectRoot(), PngPath(name));
            if (File.Exists(full) && Same(File.ReadAllBytes(full), png)) return false;
            File.WriteAllBytes(full, png);
            return true;
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static Sprite ImportSprite(string name)
        {
            string path = PngPath(name);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            bool dirty = importer.textureType != TextureImporterType.Sprite || importer.spritePixelsPerUnit != Px ||
                         importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed ||
                         importer.wrapMode != TextureWrapMode.Clamp || importer.filterMode != FilterMode.Bilinear;
            if (dirty)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = Px;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.alphaIsTransparency = true;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}

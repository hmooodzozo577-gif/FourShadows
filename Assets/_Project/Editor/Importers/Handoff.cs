using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FourShadows.EditorTools
{
    // Finds a contract file (B11 layout, e.g. "specs/enemies/enemy_swordsman.json") among the design
    // deliveries in DesignHandoff/<package>/ first, then among the project's own placeholder files in
    // Tools/placeholder/handoff/, which follow the same formats until the design package arrives.
    public static class Handoff
    {
        public static string DesignRoot => Path.Combine(BalanceImporter.ProjectRoot(), "DesignHandoff");
        public static string PlaceholderRoot => Path.Combine(BalanceImporter.ProjectRoot(), "Tools", "placeholder", "handoff");

        // Package folders, last package first, so a later delivery of the same file wins.
        static IEnumerable<string> DesignFolders()
        {
            if (!Directory.Exists(DesignRoot)) yield break;
            foreach (var pkg in Directory.GetDirectories(DesignRoot).OrderByDescending(p => p))
            {
                string nested = Path.Combine(pkg, "handoff");
                if (Directory.Exists(nested)) yield return nested;
                yield return pkg;
            }
        }

        public static string Resolve(string relativePath)
        {
            string rel = relativePath.Replace('/', Path.DirectorySeparatorChar);
            foreach (var root in DesignFolders())
            {
                string p = Path.Combine(root, rel);
                if (File.Exists(p)) return p;
            }
            string ph = Path.Combine(PlaceholderRoot, rel);
            return File.Exists(ph) ? ph : null;
        }

        public static bool IsPlaceholder(string fullPath) =>
            fullPath != null && Path.GetFullPath(fullPath).StartsWith(Path.GetFullPath(PlaceholderRoot));

        // Every file in a contract folder, by file name; a design file replaces a placeholder of the same name.
        public static List<string> List(string relativeFolder, string pattern)
        {
            var byName = new SortedDictionary<string, string>();
            string rel = relativeFolder.Replace('/', Path.DirectorySeparatorChar);
            string ph = Path.Combine(PlaceholderRoot, rel);
            if (Directory.Exists(ph)) foreach (var f in Directory.GetFiles(ph, pattern)) byName[Path.GetFileName(f)] = f;
            foreach (var root in DesignFolders().Reverse())
            {
                string d = Path.Combine(root, rel);
                if (Directory.Exists(d)) foreach (var f in Directory.GetFiles(d, pattern)) byName[Path.GetFileName(f)] = f;
            }
            return byName.Values.ToList();
        }

        public static string Describe(string fullPath) =>
            fullPath == null ? "missing" : IsPlaceholder(fullPath) ? "placeholder " + Path.GetFileName(fullPath) : "design " + Path.GetFileName(fullPath);
    }
}

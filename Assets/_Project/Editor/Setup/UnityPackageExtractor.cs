using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace FourShadows.EditorTools
{
    // Unpacks a .unitypackage (a gzip-compressed tar) straight into the project folder, keeping every
    // asset's .meta file and so its GUID. AssetDatabase.ImportPackage only queues the import until the
    // current editor call returns, which is too late for a single batch-mode setup step; this runs at once.
    // Call AssetDatabase.Refresh afterwards.
    public static class UnityPackageExtractor
    {
        // Returns the project-relative paths written. include decides per asset path, e.g. "Assets/x/y.asset".
        public static List<string> Extract(string packagePath, string projectRoot, Func<string, bool> include)
        {
            var entries = new Dictionary<string, Dictionary<string, byte[]>>();
            using (var file = File.OpenRead(packagePath))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            {
                var header = new byte[512];
                while (ReadExactly(gzip, header, 512))
                {
                    if (header.All(b => b == 0)) break;
                    string name = Field(header, 0, 100);
                    string prefix = Field(header, 345, 155);
                    if (prefix.Length > 0) name = prefix + "/" + name;
                    long size = Convert.ToInt64(Field(header, 124, 12).Trim().Length == 0 ? "0" : Field(header, 124, 12).Trim(), 8);
                    char type = (char)header[156];

                    var data = new byte[size];
                    if (!ReadExactly(gzip, data, (int)size)) throw new EndOfStreamException("Truncated package: " + packagePath);
                    int padding = (int)((512 - size % 512) % 512);
                    if (padding > 0) ReadExactly(gzip, new byte[padding], padding);

                    if (type != '0' && type != '\0') continue; // directories and extended headers carry no asset data
                    string[] parts = name.TrimStart('.', '/').Split('/');
                    if (parts.Length != 2) continue;
                    if (!entries.TryGetValue(parts[0], out var files)) entries[parts[0]] = files = new Dictionary<string, byte[]>();
                    files[parts[1]] = data;
                }
            }

            var written = new List<string>();
            foreach (var files in entries.Values)
            {
                if (!files.TryGetValue("pathname", out var pathBytes)) continue;
                string assetPath = Encoding.UTF8.GetString(pathBytes).Split('\n')[0].Trim();
                if (!assetPath.StartsWith("Assets/") || assetPath.Contains("..") || !include(assetPath)) continue;

                string fullPath = Path.Combine(projectRoot, assetPath);
                if (files.TryGetValue("asset", out var asset))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
                    File.WriteAllBytes(fullPath, asset);
                }
                else
                {
                    Directory.CreateDirectory(fullPath); // folder entry
                }

                if (files.TryGetValue("asset.meta", out var meta)) File.WriteAllBytes(fullPath + ".meta", meta);
                written.Add(assetPath);
            }
            return written;
        }

        static string Field(byte[] header, int offset, int length) =>
            Encoding.ASCII.GetString(header, offset, length).Split('\0')[0];

        static bool ReadExactly(Stream stream, byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = stream.Read(buffer, read, count - read);
                if (n == 0) return false;
                read += n;
            }
            return true;
        }
    }
}

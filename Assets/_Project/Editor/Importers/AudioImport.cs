using System.IO;
using System.Linq;
using FourShadows.Audio;
using UnityEditor;
using UnityEngine;

namespace FourShadows.EditorTools
{
    // Lists every rendered WAV (Tools/audio/render_audio.py) in Resources/AudioLibrary, keyed by cue id (B9).
    // Import settings by folder: SFX decompress on load (short, played often), music and ambience stream as
    // Vorbis. Runs as a step of FSMenu.BuildEverything; running it again changes nothing.
    public static class AudioImport
    {
        public const string AudioFolder = "Assets/_Project/Audio";
        public const string LibraryPath = "Assets/_Project/Data/Resources/AudioLibrary.asset";

        [MenuItem("Four Shadows/Import Audio")]
        public static void ImportToLibrary()
        {
            AssetDatabase.Refresh();
            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
            if (lib == null)
            {
                ProjectSetup.EnsureFolder(Path.GetDirectoryName(LibraryPath).Replace('\\', '/'));
                lib = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            var guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder });
            var entries = guids.Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".wav"))
                .OrderBy(p => Path.GetFileNameWithoutExtension(p))
                .Select(p => new AudioLibrary.Entry { id = Path.GetFileNameWithoutExtension(p), clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p) })
                .ToList();
            lib.clips = entries;
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"[AudioImport] AudioLibrary lists {entries.Count} clips " +
                      $"({entries.Count(e => e.id.StartsWith("sfx_"))} sfx, {entries.Count(e => e.id.StartsWith("mus_"))} music, {entries.Count(e => e.id.StartsWith("amb_"))} ambience)");
        }
    }

    public class AudioImportSettings : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioImport.AudioFolder)) return;
            var importer = (AudioImporter)assetImporter;
            bool longForm = assetPath.Contains("/Music/") || assetPath.Contains("/Ambience/");
            var s = importer.defaultSampleSettings;
            s.loadType = longForm ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = longForm ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            s.quality = longForm ? 0.7f : 1f;
            s.preloadAudioData = !longForm;
            importer.defaultSampleSettings = s;
            importer.forceToMono = false;
            importer.loadInBackground = longForm;
        }
    }
}

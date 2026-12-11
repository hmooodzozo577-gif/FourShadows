using System;
using System.Collections.Generic;
using UnityEngine;

namespace FourShadows.Audio
{
    public static class Sfx
    {
        static Dictionary<string, List<AudioClip>> map;

        public static event Action<string> Played; // tests and QA logs

        public static List<AudioClip> Clips(string id)
        {
            if (map == null)
            {
                map = new Dictionary<string, List<AudioClip>>();
                var lib = Resources.Load<AudioLibrary>("AudioLibrary");
                if (lib != null)
                {
                    foreach (var e in lib.clips)
                    {
                        if (e.clip == null) continue;
                        string key = e.id;
                        int us = key.LastIndexOf('_');
                        if (us > 0 && int.TryParse(key.Substring(us + 1), out _)) key = key.Substring(0, us);
                        if (!map.TryGetValue(key, out var list)) map[key] = list = new List<AudioClip>();
                        list.Add(e.clip);
                        if (key != e.id) { if (!map.TryGetValue(e.id, out var exact)) map[e.id] = exact = new List<AudioClip>(); exact.Add(e.clip); }
                    }
                }
            }
            return id != null && map.TryGetValue(id, out var clips) ? clips : null;
        }

        public static AudioClip Pick(string id)
        {
            var clips = Clips(id);
            if (clips == null || clips.Count == 0) return null;
            return clips[UnityEngine.Random.Range(0, clips.Count)];
        }

        // Plays a one-shot sound effect. Position is used for a slight stereo pan by AudioManager.
        public static void Play(string id, Vector2? position = null, float volume = 1f)
        {
            Played?.Invoke(id);
            var clip = Pick(id);
            if (clip == null) return;
            AudioManager.PlayOneShot(clip, AudioManager.Bus.Sfx, volume, position);
        }

        public static void PlayUi(string id)
        {
            Played?.Invoke(id);
            var clip = Pick(id);
            if (clip != null) AudioManager.PlayOneShot(clip, AudioManager.Bus.Ui, 1f, null);
        }
    }
}

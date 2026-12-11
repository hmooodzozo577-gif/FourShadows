using System.Collections.Generic;
using FourShadows.Core;
using UnityEngine;

namespace FourShadows.Audio
{
    // Plays music, ambience, sound effects and UI sounds (brief 7.3 Audio). The four groups are kept in
    // code as buses with their own volume (Music, Ambience, SFX, UI) under the master volume from Settings.
    // Music: the exploration track plays as two synced stems, calm and combat, and crossfades between
    // them; boss music and stings replace it. Banners duck the music briefly.
    public class AudioManager : MonoBehaviour
    {
        public enum Bus { Music, Ambience, Sfx, Ui }

        static AudioManager instance;
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioSource calm, combat, single, ambience, sting;
        float combatWeight, combatTarget, duckUntil;
        string currentMusic, currentAmbience;
        int next;

        public static string CurrentMusic => instance != null ? instance.currentMusic : null;
        public static float CombatWeight => instance != null ? instance.combatWeight : 0f;

        static AudioManager Get()
        {
            if (instance != null) return instance;
            var go = new GameObject("AudioManager");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<AudioManager>();
            instance.Build();
            return instance;
        }

        void Build()
        {
            for (int i = 0; i < 20; i++) pool.Add(NewSource("Sfx" + i, false));
            calm = NewSource("MusicCalm", true);
            combat = NewSource("MusicCombat", true);
            single = NewSource("MusicSingle", true);
            ambience = NewSource("Ambience", true);
            sting = NewSource("Sting", false);
        }

        AudioSource NewSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.ignoreListenerPause = true;
            return s;
        }

        public static float BusVolume(Bus bus)
        {
            float master = Settings.MasterVolume;
            return bus switch
            {
                Bus.Music => master * Settings.MusicVolume,
                Bus.Ambience => master * Settings.MusicVolume * 0.5f,   // a bed under the music
                Bus.Ui => master * Settings.SfxVolume,
                _ => master * Settings.SfxVolume,
            };
        }

        public static void PlayOneShot(AudioClip clip, Bus bus, float volume, Vector2? position)
        {
            var m = Get();
            var s = m.pool[m.next];
            m.next = (m.next + 1) % m.pool.Count;
            s.clip = clip;
            s.volume = volume * BusVolume(bus);
            s.pitch = 1f;
            s.panStereo = 0f;
            if (position.HasValue && Camera.main != null)
            {
                float dx = position.Value.x - Camera.main.transform.position.x;
                s.panStereo = Mathf.Clamp(dx / 14f, -0.6f, 0.6f);
            }
            s.Play();
        }

        // Exploration music with calm and combat stems (<id>_calm, <id>_combat), or a single track <id>.
        // keepPosition: the new single track starts where the old one was (same tempo and length, e.g. the
        // boss music moving to its phase 3-4 intensity on a phase change).
        public static void PlayMusic(string id, bool keepPosition = false)
        {
            var m = Get();
            if (m.currentMusic == id) return;
            m.currentMusic = id;
            int from = keepPosition && m.single.isPlaying ? m.single.timeSamples : 0;
            m.single.Stop(); m.calm.Stop(); m.combat.Stop();
            var calmClip = Sfx.Pick(id + "_calm");
            var combatClip = Sfx.Pick(id + "_combat");
            if (calmClip != null && combatClip != null)
            {
                m.calm.clip = calmClip;
                m.combat.clip = combatClip;
                m.calm.Play();
                m.combat.Play();
                m.combat.timeSamples = m.calm.timeSamples;
                m.combatWeight = m.combatTarget = 0f;
            }
            else
            {
                var clip = Sfx.Pick(id);
                if (clip == null) return;
                m.single.clip = clip;
                m.single.Play();
                if (from > 0 && from < clip.samples) m.single.timeSamples = from;
            }
        }

        public static void StopMusic()
        {
            var m = Get();
            m.currentMusic = null;
            m.single.Stop(); m.calm.Stop(); m.combat.Stop();
        }

        // 1 while enemies are chasing the player, 0 otherwise; the stems crossfade over about a second.
        public static void SetCombat(bool inCombat)
        {
            if (instance != null) instance.combatTarget = inCombat ? 1f : 0f;
        }

        public static void PlayAmbience(string id)
        {
            var m = Get();
            if (m.currentAmbience == id) return;
            m.currentAmbience = id;
            m.ambience.Stop();
            var clip = Sfx.Pick(id);
            if (clip == null) return;
            m.ambience.clip = clip;
            m.ambience.Play();
        }

        public static void StopAmbience()
        {
            var m = Get();
            m.currentAmbience = null;
            m.ambience.Stop();
        }

        public static void PlaySting(string id)
        {
            var clip = Sfx.Pick(id);
            if (clip == null) return;
            var m = Get();
            m.sting.clip = clip;
            m.sting.volume = BusVolume(Bus.Music);
            m.sting.Play();
        }

        public static void Duck(float realSeconds)
        {
            var m = Get();
            m.duckUntil = Mathf.Max(m.duckUntil, Time.unscaledTime + realSeconds);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            combatWeight = Mathf.MoveTowards(combatWeight, combatTarget, dt);
            float duck = Time.unscaledTime < duckUntil ? 0.45f : 1f;
            float music = BusVolume(Bus.Music) * duck;
            // The stems are two full mixes of the same piece (B9 stems): an equal-power crossfade between them.
            calm.volume = music * Mathf.Cos(combatWeight * Mathf.PI * 0.5f);
            combat.volume = music * Mathf.Sin(combatWeight * Mathf.PI * 0.5f);
            single.volume = music;
            ambience.volume = BusVolume(Bus.Ambience);
            if (calm.isPlaying && combat.isPlaying && Mathf.Abs(combat.timeSamples - calm.timeSamples) > 2048)
                combat.timeSamples = calm.timeSamples;
        }
    }
}

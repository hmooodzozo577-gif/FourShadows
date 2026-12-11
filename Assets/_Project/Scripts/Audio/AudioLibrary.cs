using System;
using System.Collections.Generic;
using UnityEngine;

namespace FourShadows.Audio
{
    // Audio clips by cue id (B9). The audio importer lists every rendered WAV in Resources/AudioLibrary;
    // variants are stored as <id>_1, <id>_2, ... and Play picks one at random.
    public class AudioLibrary : ScriptableObject
    {
        [Serializable] public struct Entry { public string id; public AudioClip clip; }
        public List<Entry> clips = new List<Entry>();
    }
}

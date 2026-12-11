using System;
using System.Collections.Generic;
using UnityEngine;

namespace FourShadows.VFX
{
    // Sprites the game creates at runtime (projectiles, drops, effects), by id. The editor's art importer
    // fills Resources/ArtLibrary from the rasterised art. A missing id falls back to a plain white square,
    // so code and tests never fail on missing art; the importer reports missing ids instead.
    public class ArtLibrary : ScriptableObject
    {
        [Serializable] public struct Entry { public string id; public Sprite sprite; }
        public List<Entry> sprites = new List<Entry>();
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace FourShadows.VFX
{
    // Pooled particle effects by id (B8). The VFX builder turns each specs/vfx/<id>.json recipe into a
    // ParticleSystem prefab and lists it in Resources/VfxLibrary; Play takes a pooled instance, places it
    // and plays it. An unknown id does nothing (and is logged once), so gameplay never waits for art.
    // loop: the effect runs until it is destroyed, so it gets its own instance in the scene, never a pooled one.
    // tintable: the recipe's colours are neutral (white or grey), so a caller's tint gives the effect its colour;
    // effects with their own colours ignore the tint.
    public class VfxLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string id;
            public GameObject prefab;
            public bool loop;
            public bool tintable;
        }

        public List<Entry> effects = new List<Entry>();
    }
}

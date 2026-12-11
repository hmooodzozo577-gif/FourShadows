using System.Collections.Generic;
using UnityEngine;

namespace FourShadows.VFX
{
    // All rigs, loaded from Resources/RigLibrary.
    public class RigLibrary : ScriptableObject
    {
        public List<RigData> rigs = new List<RigData>();

        static Dictionary<string, RigData> map;

        public static RigData Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (map == null)
            {
                map = new Dictionary<string, RigData>();
                var lib = Resources.Load<RigLibrary>("RigLibrary");
                if (lib != null) foreach (var r in lib.rigs) if (r != null) map[r.rigId] = r;
            }
            return map.TryGetValue(id, out var rig) ? rig : null;
        }
    }
}

using FourShadows.Data;
using FourShadows.VFX;
using UnityEngine;

namespace FourShadows.Enemies
{
    // A map 'E' or 'A' (B5). In play it creates the enemy from its spec; in the Editor it shows a preview
    // figure so the level can be read in the scene view.
    [ExecuteAlways]
    public class EnemySpawn : MonoBehaviour
    {
        public string specId = "enemy_swordsman";
        public int facing = -1;
        public EnemyBrain Spawned { get; private set; }

        void Awake()
        {
            if (!Application.isPlaying) return;
            var spec = Specs.Db.Enemy(specId);
            if (spec == null)
            {
                Debug.LogError("[EnemySpawn] no spec " + specId);
                return;
            }
            Spawned = EnemyBrain.Create(spec, transform.position, facing, transform.parent);
            Spawned.name = specId + "_" + Mathf.RoundToInt(transform.position.x);
        }

        void OnEnable()
        {
            if (Application.isPlaying) return;
            ClearPreview();
            bool archer = specId.Contains("archer");
            var f = Figure.Build(transform, new FigureStyle
            {
                width = 0.62f, height = 1.6f, rim = Palette.EnemyRim, eye = Palette.EnemyEye,
                weapon = archer ? WeaponShape.Bow : WeaponShape.EnemyBlade, sortingLayer = "Enemies",
                rig = specId,
            });
            f.name = "Preview";
            f.SetFacing(facing);
            f.Pivot.localScale = new Vector3(facing, 1f, 1f);
            foreach (var t in f.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
        }

        void OnDisable()
        {
            if (!Application.isPlaying) ClearPreview();
        }

        void ClearPreview()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
                if (transform.GetChild(i).name == "Preview") DestroyImmediate(transform.GetChild(i).gameObject);
        }
    }
}

using FourShadows.Combat;
using FourShadows.Data;
using FourShadows.Level;
using FourShadows.Ninja;
using UnityEngine;

namespace FourShadows.Cameras
{
    // Side-scrolling camera (brief 7.3): follows the active ninja with damping and looks ahead in the facing
    // direction, keeps a vertical dead zone, stays inside the level's camera bounds, shakes on heavy hits
    // (if the setting is on) and locks to the boss arena in Boss Arena mode (D12).
    [RequireComponent(typeof(UnityEngine.Camera))]
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig Instance { get; private set; }

        public Transform overrideTarget;     // tests and cutscenes
        UnityEngine.Camera cam;
        CameraBalance cfg;
        Vector2 focus, velocity;
        float lookAhead, lookVelocity;
        float focusY;
        Rect? arena;
        float shakeUntil, shakeAmplitude, shakeSeconds;
        bool snapNext = true;

        public bool ArenaLocked => arena.HasValue;
        public Vector2 Focus => focus;

        void Awake()
        {
            Instance = this;
            cam = GetComponent<UnityEngine.Camera>();
            cfg = Balance.Values.camera;
            cam.orthographic = true;
            cam.orthographicSize = cfg.orthographicSize;
            CombatFeel.Shake += OnShake;
        }

        void OnDestroy()
        {
            CombatFeel.Shake -= OnShake;
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (SquadManager.Instance != null) SquadManager.Instance.ActiveChanged += _ => snapNext = SquadManager.Instance.SwapCount == 0;
        }

        public void LockToArena(Rect worldRect) => arena = worldRect;
        public void Unlock() => arena = null;
        public void Snap() => snapNext = true;

        void OnShake(float amplitude, float seconds)
        {
            shakeAmplitude = Mathf.Max(amplitude, Time.unscaledTime < shakeUntil ? shakeAmplitude : 0f);
            shakeSeconds = seconds;
            shakeUntil = Time.unscaledTime + seconds;
        }

        void LateUpdate()
        {
            Transform target = overrideTarget;
            int facing = 1;
            if (target == null)
            {
                var a = SquadManager.Active;
                if (a != null) { target = a.transform; facing = a.Controller.Facing; }
            }
            float dt = Time.unscaledDeltaTime;
            if (target != null)
            {
                Vector2 t = target.position;
                lookAhead = Mathf.SmoothDamp(lookAhead, facing * cfg.lookAhead, ref lookVelocity, 0.35f, Mathf.Infinity, dt);
                // Vertical dead zone: the focus height moves only when the target leaves the band.
                float wantY = t.y + 1.8f;
                if (snapNext) focusY = wantY;
                else if (wantY > focusY + cfg.deadZoneY) focusY = wantY - cfg.deadZoneY;
                else if (wantY < focusY - cfg.deadZoneY) focusY = wantY + cfg.deadZoneY;
                Vector2 goal = new Vector2(t.x + lookAhead, focusY);
                if (snapNext) { focus = goal; velocity = Vector2.zero; snapNext = false; }
                else focus = Vector2.SmoothDamp(focus, goal, ref velocity, cfg.followSeconds, Mathf.Infinity, dt);
            }

            Vector2 p = Clamp(focus);
            if (Time.unscaledTime < shakeUntil)
            {
                float k = (shakeUntil - Time.unscaledTime) / Mathf.Max(0.01f, shakeSeconds);
                p += Random.insideUnitCircle * shakeAmplitude * k;
            }
            transform.position = new Vector3(p.x, p.y, -10f);
        }

        Vector2 Clamp(Vector2 p)
        {
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            Vector2 min, max;
            if (arena.HasValue) { min = arena.Value.min; max = arena.Value.max; }
            else if (LevelBounds.HasCamera) { min = LevelBounds.CameraMin; max = LevelBounds.CameraMax; }
            else return p;
            p.x = max.x - min.x <= halfW * 2f ? (min.x + max.x) * 0.5f : Mathf.Clamp(p.x, min.x + halfW, max.x - halfW);
            p.y = max.y - min.y <= halfH * 2f ? (min.y + max.y) * 0.5f : Mathf.Clamp(p.y, min.y + halfH, max.y - halfH);
            return p;
        }
    }
}

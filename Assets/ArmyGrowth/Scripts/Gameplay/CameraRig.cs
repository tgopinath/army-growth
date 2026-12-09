using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Third-person chase camera. Keeps the whole road in view on any portrait aspect ratio,
    /// pulls back as the army grows, can bias toward a boss, and supports screen shake.
    /// </summary>
    public sealed class CameraRig
    {
        const float HorizontalFov = 44f;
        static readonly Vector3 Offset = new Vector3(0f, 10.5f, -9.5f);
        static readonly Vector3 LookAhead = new Vector3(0f, 0f, 7f);

        readonly Camera cam;
        Vector3 focus;
        float zoom = 1f;
        float shake;

        /// <summary>Optional extra point to keep in frame (boss). Null when unused.</summary>
        public Vector3? Interest;

        public CameraRig(Camera cam) { this.cam = cam; }

        public void Snap(Vector3 target, float armyRadius)
        {
            focus = FocusFor(target);
            zoom = ZoomFor(armyRadius);
            Apply(Vector3.zero);
        }

        public void Shake(float amount) => shake = Mathf.Max(shake, amount);

        public void Tick(float dt, Vector3 target, float armyRadius)
        {
            focus = Vector3.Lerp(focus, FocusFor(target), 1f - Mathf.Exp(-6f * dt));
            zoom = Mathf.Lerp(zoom, ZoomFor(armyRadius), 1f - Mathf.Exp(-2f * dt));

            Vector3 jitter = Vector3.zero;
            if (shake > 0.001f)
            {
                jitter = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * shake;
                shake *= Mathf.Exp(-9f * dt);
            }
            Apply(jitter);
        }

        Vector3 FocusFor(Vector3 target)
        {
            var f = new Vector3(target.x * 0.45f, 0f, target.z);
            if (Interest.HasValue) f.z = Mathf.Lerp(f.z, Interest.Value.z, 0.3f);
            return f;
        }

        static float ZoomFor(float armyRadius) => 1f + Mathf.Clamp01((armyRadius - 1.5f) / 8f) * 0.45f;

        void Apply(Vector3 jitter)
        {
            float aspect = Mathf.Max(0.3f, cam.aspect);
            float vfov = 2f * Mathf.Atan(Mathf.Tan(HorizontalFov * 0.5f * Mathf.Deg2Rad) / aspect) * Mathf.Rad2Deg;
            cam.fieldOfView = Mathf.Clamp(vfov, 50f, 78f);

            var pos = focus + Offset * zoom + jitter;
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(focus + LookAhead - pos);
        }
    }
}

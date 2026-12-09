using UnityEngine;
using UnityEngine.EventSystems;

namespace ArmyGrowth
{
    /// <summary>
    /// One-finger horizontal drag steering, plus tap detection. Mouse is used in the editor and on
    /// desktop. Touches that start on UI are ignored.
    /// </summary>
    public sealed class TouchInput
    {
        /// <summary>World metres of sideways movement for a drag across the full screen width.</summary>
        public float Sensitivity = 13f;

        public float SteerDelta { get; private set; }
        public bool Tapped { get; private set; }
        public bool Holding { get; private set; }

        float lastX;

        public void Tick()
        {
            SteerDelta = 0f;
            Tapped = false;

            if (Input.touchCount > 0)
            {
                var t = Input.GetTouch(0);
                switch (t.phase)
                {
                    case TouchPhase.Began:
                        if (OverUI(t.fingerId)) break;
                        Holding = true;
                        Tapped = true;
                        lastX = t.position.x;
                        break;
                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        if (!Holding) break;
                        SteerDelta = (t.position.x - lastX) / Mathf.Max(1, Screen.width) * Sensitivity;
                        lastX = t.position.x;
                        break;
                    default:
                        Holding = false;
                        break;
                }
                return;
            }

            if (Application.isMobilePlatform) { Holding = false; return; }

            if (Input.GetMouseButtonDown(0) && !OverUI(-1))
            {
                Holding = true;
                Tapped = true;
                lastX = Input.mousePosition.x;
            }
            else if (Holding && Input.GetMouseButton(0))
            {
                SteerDelta = (Input.mousePosition.x - lastX) / Mathf.Max(1, Screen.width) * Sensitivity;
                lastX = Input.mousePosition.x;
            }
            else if (!Input.GetMouseButton(0)) Holding = false;

            // Keyboard steering for editor testing.
            float k = Input.GetAxisRaw("Horizontal");
            if (Mathf.Abs(k) > 0.01f) SteerDelta += k * 9f * Time.unscaledDeltaTime;
        }

        static bool OverUI(int pointerId)
        {
            var es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject(pointerId);
        }
    }
}

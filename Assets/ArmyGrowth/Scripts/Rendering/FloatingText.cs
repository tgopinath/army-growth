using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>Pooled world-space pop-up numbers ("+10", "x2", "SHOTGUN") that rise, face the camera and fade.</summary>
    public sealed class FloatingText
    {
        const int PoolSize = 16;
        const float Lifetime = 1.1f;

        readonly TextMesh[] pool = new TextMesh[PoolSize];
        readonly TextMesh[] shadows = new TextMesh[PoolSize];
        readonly float[] life = new float[PoolSize];
        readonly Color[] colors = new Color[PoolSize];
        int next;

        public FloatingText(Transform parent)
        {
            for (int i = 0; i < PoolSize; i++)
            {
                pool[i] = Shapes.Text(parent, "", Vector3.zero, 1.1f, Color.white);
                shadows[i] = pool[i].transform.GetChild(0).GetComponent<TextMesh>();
                pool[i].gameObject.SetActive(false);
            }
        }

        public void Show(Vector3 worldPos, string text, Color color, float height = 1.1f)
        {
            int i = next;
            next = (next + 1) % PoolSize;
            var tm = pool[i];
            Shapes.SetText(tm, text);
            tm.characterSize = height / 9.6f;
            shadows[i].characterSize = tm.characterSize;
            tm.transform.position = worldPos;
            tm.gameObject.SetActive(true);
            life[i] = Lifetime;
            colors[i] = color;
            tm.color = color;
        }

        public void Tick(float dt, Camera cam)
        {
            var rot = cam != null ? cam.transform.rotation : Quaternion.identity;
            for (int i = 0; i < PoolSize; i++)
            {
                if (life[i] <= 0f) continue;
                life[i] -= dt;
                var tm = pool[i];
                if (life[i] <= 0f) { tm.gameObject.SetActive(false); continue; }
                float t = 1f - life[i] / Lifetime;
                tm.transform.position += Vector3.up * (2.2f * dt * (1f - t));
                tm.transform.rotation = rot;
                float pop = t < 0.15f ? Mathf.Lerp(0.6f, 1.15f, t / 0.15f) : Mathf.Lerp(1.15f, 1f, (t - 0.15f) * 4f);
                tm.transform.localScale = Vector3.one * pop;
                float a = t > 0.65f ? 1f - (t - 0.65f) / 0.35f : 1f;
                var c = colors[i];
                c.a = a;
                tm.color = c;
                shadows[i].color = new Color(0f, 0f, 0f, 0.45f * a);
            }
        }
    }
}

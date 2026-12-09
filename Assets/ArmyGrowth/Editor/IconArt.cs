using UnityEngine;

namespace ArmyGrowth.EditorTools
{
    /// <summary>
    /// Draws the app icon procedurally (original art, no assets): a blue gradient, a gold star in a
    /// white ring, and a front row of blue-helmeted soldiers. Produces the full icon plus Android
    /// adaptive-icon layers (background + transparent foreground kept inside the safe zone).
    /// Pure pixel maths, 4x supersampled, unit tested.
    /// </summary>
    public static class IconArt
    {
        public enum Layer { Full, Background, Foreground }

        static readonly Color Top = new Color(0.27f, 0.68f, 1f);
        static readonly Color Bottom = new Color(0.05f, 0.22f, 0.55f);
        static readonly Color Gold = new Color(1f, 0.8f, 0.2f);
        static readonly Color GoldEdge = new Color(0.95f, 0.58f, 0.08f);
        static readonly Color Helmet = new Color(0.13f, 0.55f, 0.95f);
        static readonly Color HelmetShade = new Color(0.08f, 0.38f, 0.75f);
        static readonly Color Skin = new Color(0.98f, 0.8f, 0.66f);
        static readonly Color Body = new Color(0.86f, 0.88f, 0.92f);
        static readonly Color EyeColor = new Color(0.12f, 0.14f, 0.2f);

        /// <summary>Five-pointed star around (0.5, 0.62), outer radius 0.235, inner 0.095 (in art space).</summary>
        static readonly Vector2[] StarPoints = MakeStar(new Vector2(0.5f, 0.62f), 0.235f, 0.095f);

        static Vector2[] MakeStar(Vector2 c, float outer, float inner)
        {
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float r = i % 2 == 0 ? outer : inner;
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            return pts;
        }

        static bool InPolygon(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        public static Color32[] Render(int size, Layer layer)
        {
            var px = new Color32[size * size];
            const int ss = 4;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color acc = Color.clear;
                for (int sy = 0; sy < ss; sy++)
                for (int sx = 0; sx < ss; sx++)
                {
                    float u = (x + (sx + 0.5f) / ss) / size, v = (y + (sy + 0.5f) / ss) / size;
                    acc += Sample(u, v, layer);
                }
                px[y * size + x] = acc / (ss * ss);
            }
            return px;
        }

        static Color Sample(float u, float v, Layer layer)
        {
            Color c = layer == Layer.Foreground ? Color.clear : Background(u, v);
            if (layer == Layer.Background) return c;

            // Adaptive foregrounds are cropped to the centre: draw the art smaller there.
            float k = layer == Layer.Foreground ? 0.62f : 0.9f;
            float fu = 0.5f + (u - 0.5f) / k, fv = 0.5f + (v - 0.5f) / k;

            var sc = new Vector2(0.5f, 0.62f);
            float d = Vector2.Distance(new Vector2(fu, fv), sc);
            if (Mathf.Abs(d - 0.27f) < 0.028f) c = Opaque(Color.white);
            if (InPolygon(new Vector2(fu, fv), StarPoints)) c = Opaque(fv > sc.y + 0.02f ? Gold : Color.Lerp(Gold, GoldEdge, 0.55f));

            for (int i = 0; i < 3; i++)
            {
                float cx = 0.24f + i * 0.26f, cy = 0.22f;
                float s = i == 1 ? 1.15f : 1f;
                var p = new Vector2((fu - cx) / s, (fv - cy) / s);
                if (p.y < -0.06f && p.y > -0.2f && Mathf.Abs(p.x) < 0.1f - (p.y + 0.06f) * 0.5f) c = Opaque(Body);            // shoulders
                if (p.sqrMagnitude < 0.078f * 0.078f) c = Opaque(Skin);                                                       // face
                if (p.y > 0.0f && p.sqrMagnitude < 0.095f * 0.095f) c = Opaque(p.x < -0.035f ? HelmetShade : Helmet);       // helmet dome
                if (Mathf.Abs(p.y - 0.0f) < 0.016f && Mathf.Abs(p.x) < 0.108f) c = Opaque(HelmetShade);                      // brim
                if (Mathf.Abs(p.y + 0.03f) < 0.013f && Mathf.Abs(Mathf.Abs(p.x) - 0.03f) < 0.011f) c = Opaque(EyeColor);     // eyes
            }
            return c;
        }

        static Color Background(float u, float v)
        {
            var c = Color.Lerp(Bottom, Top, Mathf.SmoothStep(0f, 1f, v));
            float glow = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.64f)) * 2.2f);
            c = Color.Lerp(c, Color.white, glow * glow * 0.25f);
            c.a = 1f;
            return c;
        }

        static Color Opaque(Color c)
        {
            c.a = 1f;
            return c;
        }

        public static Texture2D ToTexture(Color32[] px, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}

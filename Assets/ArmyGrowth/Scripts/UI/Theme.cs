using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// The single source of UI style: palette, type scale and procedurally drawn sprites
    /// (rounded panels, circles, rings, stars, gradients). Every screen uses these, so the look
    /// stays consistent and swapping the font or palette is a one-line change.
    /// Sizes are in reference pixels for a 1080 x 1920 portrait canvas.
    /// </summary>
    public static class Theme
    {
        // Palette
        public static readonly Color Primary = new Color(0.13f, 0.55f, 0.98f);
        public static readonly Color PrimaryDeep = new Color(0.07f, 0.27f, 0.62f);
        public static readonly Color Success = new Color(0.22f, 0.78f, 0.38f);
        public static readonly Color Warning = new Color(1f, 0.72f, 0.16f);
        public static readonly Color Danger = new Color(0.94f, 0.28f, 0.3f);
        public static readonly Color Gold = new Color(1f, 0.8f, 0.22f);
        public static readonly Color Cyan = new Color(0.35f, 0.88f, 1f);
        public static readonly Color Ink = new Color(0.06f, 0.08f, 0.15f);
        public static readonly Color Panel = new Color(0.07f, 0.1f, 0.2f, 0.94f);
        public static readonly Color PanelSoft = new Color(0.07f, 0.1f, 0.2f, 0.62f);
        public static readonly Color Card = new Color(0.13f, 0.18f, 0.32f, 1f);
        public static readonly Color Muted = new Color(0.62f, 0.68f, 0.8f);
        public static readonly Color Scrim = new Color(0.02f, 0.04f, 0.1f, 0.62f);
        public static readonly Color Locked = new Color(0.25f, 0.28f, 0.36f, 1f);

        // Type scale (reference px)
        public const int Display = 132;
        public const int H1 = 92;
        public const int H2 = 68;
        public const int H3 = 54;
        public const int Body = 44;
        public const int Caption = 36;
        public const int Small = 30;

        /// <summary>The UI font. Unity's built-in font today; see Docs/DEPENDENCIES_AND_LICENSES.md to swap in an OFL font.</summary>
        public static Font Font => Shapes.Font;

        public static Sprite Rounded { get; private set; }
        public static Sprite Circle { get; private set; }
        public static Sprite Ring { get; private set; }
        public static Sprite Star { get; private set; }
        public static Sprite White { get; private set; }

        public static void Init()
        {
            if (Rounded != null) return;
            Rounded = MakeRounded(96, 40);
            Circle = MakeShape(128, (x, y, s) => s * 0.5f - Vector2.Distance(new Vector2(x, y), new Vector2(s * 0.5f, s * 0.5f)));
            Ring = MakeShape(128, (x, y, s) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(s * 0.5f, s * 0.5f));
                return 7f - Mathf.Abs(d - (s * 0.5f - 9f));
            });
            Star = MakeStar(128);
            White = MakeShape(8, (x, y, s) => 10f);
        }

        /// <summary>A vertical gradient sprite (top to bottom), used for full-screen backgrounds.</summary>
        public static Sprite Gradient(Color top, Color bottom)
        {
            const int h = 128;
            var tex = new Texture2D(2, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[2 * h];
            for (int y = 0; y < h; y++)
            {
                Color32 c = Color.Lerp(bottom, top, y / (h - 1f));
                px[y * 2] = c;
                px[y * 2 + 1] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, 2, h), new Vector2(0.5f, 0.5f), 100f);
        }

        // ------------------------------------------------------------------ sprite generation

        /// <summary>Signed distance (positive inside) → anti-aliased alpha.</summary>
        static Sprite MakeShape(int size, System.Func<float, float, int, float> sdf, Vector4 border = default)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = Mathf.Clamp01(sdf(x + 0.5f, y + 0.5f, size) + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        static Sprite MakeRounded(int size, int radius)
        {
            return MakeShape(size, (x, y, s) =>
            {
                float half = s * 0.5f;
                float qx = Mathf.Abs(x - half) - (half - radius);
                float qy = Mathf.Abs(y - half) - (half - radius);
                float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f);
                return radius - outside;
            }, new Vector4(radius, radius, radius, radius));
        }

        static Sprite MakeStar(int size)
        {
            // Five-pointed star polygon, 4x4 supersampled for smooth edges.
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float r = (i % 2 == 0 ? 0.48f : 0.21f) * size;
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                pts[i] = new Vector2(size * 0.5f + Mathf.Cos(a) * r, size * 0.52f + Mathf.Sin(a) * r);
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < 4; sy++)
                for (int sx = 0; sx < 4; sx++)
                    if (InPolygon(new Vector2(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f), pts)) inside++;
                px[y * size + x] = new Color32(255, 255, 255, (byte)(inside * 255 / 16));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static bool InPolygon(Vector2 p, Vector2[] poly)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    c = !c;
            }
            return c;
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;

namespace ArmyGrowth
{
    /// <summary>Helpers for the few world objects that are real GameObjects (road, gates, walls, bosses).</summary>
    public static class Shapes
    {
        static Font font;

        /// <summary>Unity's built-in runtime font (ships with the engine, no licence to track).</summary>
        public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static MeshRenderer Solid(Transform parent, Mesh mesh, Vector3 localPos, Vector3 scale, Color color,
            Quaternion? rotation = null, Material material = null, string name = null)
        {
            var go = new GameObject(name ?? mesh.name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localRotation = rotation ?? Quaternion.identity;
            t.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material != null ? material : Materials.Lit;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Materials.SetColor(r, color);
            return r;
        }

        /// <summary>World-space text. <paramref name="height"/> is the approximate cap height in metres.</summary>
        public static TextMesh Text(Transform parent, string text, Vector3 localPos, float height, Color color,
            Quaternion? rotation = null, bool shadow = true)
        {
            var go = new GameObject("Text");
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localRotation = rotation ?? Quaternion.identity;
            var tm = Configure(go, text, height, color, 10);

            if (shadow)
            {
                var sgo = new GameObject("Shadow");
                sgo.transform.SetParent(t, false);
                sgo.transform.localPosition = new Vector3(height * 0.06f, -height * 0.06f, 0.02f);
                Configure(sgo, text, height, new Color(0f, 0f, 0f, 0.45f), 9);
            }
            return tm;
        }

        static TextMesh Configure(GameObject go, string text, float height, Color color, int sortingOrder)
        {
            var tm = go.AddComponent<TextMesh>();
            tm.font = LangFont;
            tm.fontSize = 96;
            tm.characterSize = height / 9.6f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.text = Baniantree.Lang.T(text);
            tm.color = color;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = LangFont.material;
            r.sortingOrder = sortingOrder;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return tm;
        }

        /// <summary>The game font, or the bundled one for Chinese, Japanese and Korean.</summary>
        static Font LangFont => Baniantree.Lang.CurrentFont ?? Font;

        static void SetFont(TextMesh tm)
        {
            if (tm.font == LangFont) return;
            tm.font = LangFont;
            tm.GetComponent<MeshRenderer>().sharedMaterial = LangFont.material;
        }

        /// <summary>Updates a text created by <see cref="Text"/>, including its shadow copy.</summary>
        public static void SetText(TextMesh tm, string text)
        {
            text = Baniantree.Lang.T(text);
            if (tm.text == text && tm.font == LangFont) return;
            SetFont(tm);
            tm.text = Baniantree.Lang.T(text);
            if (tm.transform.childCount > 0)
            {
                var shadow = tm.transform.GetChild(0).GetComponent<TextMesh>();
                if (shadow != null) { SetFont(shadow); shadow.text = text; }
            }
        }
    }
}

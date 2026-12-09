using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Shared materials. Assets live in Resources/Materials (created by "Army Growth/1. Setup Project")
    /// so the build keeps their GPU-instancing shader variants. If they are missing (first editor run),
    /// materials are created from the shaders directly.
    /// </summary>
    public static class Materials
    {
        public static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int LightDirId = Shader.PropertyToID("_AGLightDir");
        static readonly int LightColorId = Shader.PropertyToID("_AGLightColor");
        static readonly int SkyAmbientId = Shader.PropertyToID("_AGSkyAmbient");
        static readonly int GroundAmbientId = Shader.PropertyToID("_AGGroundAmbient");
        static readonly int FogColorId = Shader.PropertyToID("_AGFogColor");
        static readonly int FogRangeId = Shader.PropertyToID("_AGFogRange");

        public static Material Lit { get; private set; }
        public static Material Additive { get; private set; }
        public static Material Transparent { get; private set; }

        static MaterialPropertyBlock block;

        public static void Init()
        {
            if (Lit != null) return;
            Lit = Load("Materials/AGLit", "ArmyGrowth/Lit");
            Additive = Load("Materials/AGAdditive", "ArmyGrowth/Additive");
            Transparent = Load("Materials/AGTransparent", "ArmyGrowth/Transparent");
            block = new MaterialPropertyBlock();
            SetLighting(new Vector3(-0.35f, 0.85f, -0.4f), new Color(0.75f, 0.72f, 0.65f),
                new Color(0.62f, 0.68f, 0.78f), new Color(0.38f, 0.36f, 0.34f));
            SetFog(new Color(0.62f, 0.8f, 0.95f), 70f, 190f);
        }

        static Material Load(string resourcePath, string shaderName)
        {
            var asset = Resources.Load<Material>(resourcePath);
            Material m;
            if (asset != null) m = asset;
            else
            {
                var shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    Debug.LogError($"[ArmyGrowth] Shader '{shaderName}' not found. Run 'Army Growth/1. Setup Project'.");
                    shader = Shader.Find("Unlit/Color");
                }
                m = new Material(shader) { name = shaderName };
            }
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Global light used by all ArmyGrowth shaders (they ignore Unity lights to stay cheap on mobile).</summary>
        public static void SetLighting(Vector3 towardLight, Color light, Color skyAmbient, Color groundAmbient)
        {
            Shader.SetGlobalVector(LightDirId, towardLight.normalized);
            Shader.SetGlobalColor(LightColorId, light);
            Shader.SetGlobalColor(SkyAmbientId, skyAmbient);
            Shader.SetGlobalColor(GroundAmbientId, groundAmbient);
        }

        public static void SetFog(Color color, float start, float end)
        {
            Shader.SetGlobalColor(FogColorId, color);
            Shader.SetGlobalVector(FogRangeId, new Vector4(start, Mathf.Max(start + 1f, end), 0f, 0f));
        }

        /// <summary>Per-renderer colour without creating a material instance (keeps batching and memory low).</summary>
        public static void SetColor(Renderer r, Color c)
        {
            block.Clear();
            block.SetColor(ColorId, c);
            r.SetPropertyBlock(block);
        }
    }
}

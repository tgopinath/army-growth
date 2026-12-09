using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>Colours and add-ons for one kind of little soldier.</summary>
    public struct HumanoidLook
    {
        public Color Helmet, Body, Legs, Accent;
        public bool ShoulderPlates, Backpack, Unarmed;

        public static HumanoidLook Make(Color helmet, Color body, Color legs, Color accent) =>
            new HumanoidLook { Helmet = helmet, Body = body, Legs = legs, Accent = accent };

        public static HumanoidLook PlayerDefault => Make(
            new Color(0.13f, 0.55f, 0.95f), new Color(0.80f, 0.82f, 0.86f),
            new Color(0.15f, 0.50f, 0.90f), new Color(0.13f, 0.55f, 0.95f));

        /// <summary>Stranded soldiers waiting to be collected.</summary>
        public static HumanoidLook Neutral => new HumanoidLook
        {
            Helmet = new Color(0.62f, 0.64f, 0.68f), Body = new Color(0.86f, 0.87f, 0.9f),
            Legs = new Color(0.55f, 0.57f, 0.6f), Accent = Color.white, Unarmed = true
        };
    }

    /// <summary>
    /// Draws rigged low-poly humanoids (legs, torso, arms, gun, head, helmet, blob shadow) entirely with
    /// instancing. No GameObjects, no Animator: the run cycle is computed from a phase value.
    /// About 9 instances per soldier; 500 soldiers cost roughly 5 draw calls.
    /// </summary>
    public sealed class HumanoidRenderer
    {
        static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.26f);

        static readonly Matrix4x4 LegLocal = Matrix4x4.TRS(new Vector3(0f, -0.25f, 0f), Quaternion.identity, new Vector3(0.17f, 0.5f, 0.2f));
        static readonly Matrix4x4 Torso = Matrix4x4.TRS(new Vector3(0f, 0.8f, 0f), Quaternion.Euler(6f, 0f, 0f), new Vector3(0.44f, 0.5f, 0.28f));
        static readonly Matrix4x4 ArmL = Matrix4x4.TRS(new Vector3(-0.22f, 0.86f, 0.16f), Quaternion.Euler(100f, 12f, 0f), new Vector3(0.12f, 0.4f, 0.12f));
        static readonly Matrix4x4 ArmR = Matrix4x4.TRS(new Vector3(0.24f, 0.86f, 0.18f), Quaternion.Euler(100f, -8f, 0f), new Vector3(0.12f, 0.4f, 0.12f));
        static readonly Matrix4x4 ArmDownL = Matrix4x4.TRS(new Vector3(-0.29f, 0.8f, 0f), Quaternion.Euler(0f, 0f, -8f), new Vector3(0.12f, 0.42f, 0.12f));
        static readonly Matrix4x4 ArmDownR = Matrix4x4.TRS(new Vector3(0.29f, 0.8f, 0f), Quaternion.Euler(0f, 0f, 8f), new Vector3(0.12f, 0.42f, 0.12f));
        static readonly Matrix4x4 Gun = Matrix4x4.TRS(new Vector3(0.08f, 0.88f, 0.42f), Quaternion.identity, new Vector3(0.09f, 0.12f, 0.62f));
        static readonly Matrix4x4 Head = Matrix4x4.TRS(new Vector3(0f, 1.2f, 0f), Quaternion.identity, Vector3.one * 0.34f);
        static readonly Matrix4x4 Helmet = Matrix4x4.TRS(new Vector3(0f, 1.25f, 0f), Quaternion.identity, new Vector3(0.42f, 0.36f, 0.42f));
        static readonly Matrix4x4 PlateL = Matrix4x4.TRS(new Vector3(-0.3f, 1.03f, 0f), Quaternion.Euler(0f, 0f, 20f), new Vector3(0.2f, 0.1f, 0.32f));
        static readonly Matrix4x4 PlateR = Matrix4x4.TRS(new Vector3(0.3f, 1.03f, 0f), Quaternion.Euler(0f, 0f, -20f), new Vector3(0.2f, 0.1f, 0.32f));
        static readonly Matrix4x4 Pack = Matrix4x4.TRS(new Vector3(0f, 0.86f, -0.24f), Quaternion.identity, new Vector3(0.36f, 0.42f, 0.2f));

        readonly InstancedBatch boxes = new InstancedBatch(MeshFactory.Box, Materials.Lit);
        readonly InstancedBatch heads = new InstancedBatch(MeshFactory.Sphere, Materials.Lit);
        readonly InstancedBatch helmets = new InstancedBatch(MeshFactory.Hemisphere, Materials.Lit);
        readonly InstancedBatch shadows = new InstancedBatch(MeshFactory.Disc, Materials.Transparent);

        /// <param name="yaw">Facing in degrees (0 = +z, up the road).</param>
        /// <param name="run">0 = standing, 1 = full run cycle.</param>
        /// <param name="flash">0..1 white hit flash.</param>
        /// <param name="hop">Extra vertical offset (celebration jumps, spawn pop).</param>
        public void Draw(Vector3 pos, float yaw, float scale, float phase, float run, in HumanoidLook look, float flash = 0f, float hop = 0f)
        {
            if (scale <= 0.01f) return;
            float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.07f * run + hop;
            var root = Matrix4x4.TRS(new Vector3(pos.x, pos.y + bob * scale, pos.z), Quaternion.Euler(0f, yaw, 0f), new Vector3(scale, scale, scale));

            Color helmet = Tint(look.Helmet, flash), body = Tint(look.Body, flash), legs = Tint(look.Legs, flash);
            Color skin = Tint(GameConfig.SkinTone, flash), accent = Tint(look.Accent, flash);

            float swing = Mathf.Sin(phase) * 38f * run;
            boxes.Add(root * Leg(-0.11f, swing), legs);
            boxes.Add(root * Leg(0.11f, -swing), legs);
            boxes.Add(root * Torso, body);
            if (look.Unarmed)
            {
                boxes.Add(root * ArmDownL, body);
                boxes.Add(root * ArmDownR, body);
            }
            else
            {
                boxes.Add(root * ArmL, body);
                boxes.Add(root * ArmR, body);
                boxes.Add(root * Gun, GameConfig.GunColor);
            }
            if (look.ShoulderPlates)
            {
                boxes.Add(root * PlateL, accent);
                boxes.Add(root * PlateR, accent);
            }
            if (look.Backpack) boxes.Add(root * Pack, accent);
            heads.Add(root * Head, skin);
            helmets.Add(root * Helmet, helmet);

            float s = 0.8f * scale;
            shadows.Add(Matrix4x4.TRS(new Vector3(pos.x, 0.03f, pos.z), Quaternion.identity, new Vector3(s, 1f, s)), ShadowColor);
        }

        static Matrix4x4 Leg(float x, float swing) =>
            Matrix4x4.TRS(new Vector3(x, 0.5f, 0f), Quaternion.Euler(swing, 0f, 0f), Vector3.one) * LegLocal;

        static Color Tint(Color c, float flash) => flash <= 0f ? c : Color.Lerp(c, Color.white, Mathf.Clamp01(flash));

        public void Flush()
        {
            shadows.Flush();
            boxes.Flush();
            heads.Flush();
            helmets.Flush();
        }
    }
}

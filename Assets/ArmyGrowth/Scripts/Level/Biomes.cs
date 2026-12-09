using UnityEngine;

namespace ArmyGrowth
{
    public struct BiomePalette
    {
        public Color Sky, Fog, Ground, Road, Line, Curb, Rail;
        public Color Light, SkyAmbient, GroundAmbient;
        public Vector3 LightDir;
        public float FogStart, FogEnd;
    }

    /// <summary>
    /// The six battlefields: colour palettes plus procedural roadside props, all built from the
    /// low-poly primitives and drawn through <see cref="SceneryRenderer"/>.
    /// </summary>
    public static class Biomes
    {
        static Color C(float r, float g, float b) => new Color(r, g, b);

        public static BiomePalette Palette(Biome b)
        {
            var p = new BiomePalette
            {
                Line = Color.white, Curb = C(0.95f, 0.96f, 0.98f),
                Light = C(0.75f, 0.72f, 0.65f), LightDir = new Vector3(-0.35f, 0.85f, -0.4f),
                FogStart = 70f, FogEnd = 190f
            };
            switch (b)
            {
                case Biome.Desert:
                    p.Sky = C(0.98f, 0.82f, 0.6f); p.Fog = C(0.98f, 0.84f, 0.64f);
                    p.Ground = C(0.93f, 0.76f, 0.5f); p.Road = C(0.78f, 0.66f, 0.5f); p.Rail = C(0.85f, 0.45f, 0.2f);
                    p.Light = C(0.85f, 0.75f, 0.6f); p.SkyAmbient = C(0.7f, 0.66f, 0.6f); p.GroundAmbient = C(0.5f, 0.4f, 0.3f);
                    break;
                case Biome.City:
                    p.Sky = C(0.66f, 0.82f, 0.98f); p.Fog = C(0.7f, 0.82f, 0.95f);
                    p.Ground = C(0.62f, 0.66f, 0.7f); p.Road = C(0.32f, 0.34f, 0.38f); p.Line = C(1f, 0.85f, 0.3f); p.Rail = C(0.9f, 0.9f, 0.92f);
                    p.SkyAmbient = C(0.62f, 0.68f, 0.78f); p.GroundAmbient = C(0.36f, 0.36f, 0.38f);
                    break;
                case Biome.Snow:
                    p.Sky = C(0.8f, 0.88f, 0.96f); p.Fog = C(0.86f, 0.91f, 0.97f);
                    p.Ground = C(0.94f, 0.96f, 1f); p.Road = C(0.7f, 0.76f, 0.84f); p.Rail = C(0.25f, 0.5f, 0.85f);
                    p.Light = C(0.7f, 0.72f, 0.78f); p.SkyAmbient = C(0.7f, 0.76f, 0.86f); p.GroundAmbient = C(0.5f, 0.55f, 0.62f);
                    p.FogStart = 55f; p.FogEnd = 170f;
                    break;
                case Biome.Jungle:
                    p.Sky = C(0.62f, 0.86f, 0.82f); p.Fog = C(0.6f, 0.8f, 0.7f);
                    p.Ground = C(0.3f, 0.6f, 0.3f); p.Road = C(0.62f, 0.5f, 0.36f); p.Rail = C(0.45f, 0.3f, 0.18f);
                    p.SkyAmbient = C(0.55f, 0.7f, 0.6f); p.GroundAmbient = C(0.3f, 0.36f, 0.25f);
                    p.FogStart = 50f; p.FogEnd = 160f;
                    break;
                case Biome.Industrial:
                    p.Sky = C(0.78f, 0.74f, 0.7f); p.Fog = C(0.74f, 0.7f, 0.66f);
                    p.Ground = C(0.5f, 0.5f, 0.52f); p.Road = C(0.38f, 0.38f, 0.4f); p.Line = C(1f, 0.8f, 0.15f); p.Rail = C(1f, 0.75f, 0.1f);
                    p.Light = C(0.72f, 0.66f, 0.58f); p.SkyAmbient = C(0.6f, 0.6f, 0.62f); p.GroundAmbient = C(0.38f, 0.34f, 0.3f);
                    p.FogStart = 60f; p.FogEnd = 175f;
                    break;
                default: // Military base
                    p.Sky = C(0.62f, 0.8f, 0.95f); p.Fog = C(0.66f, 0.82f, 0.95f);
                    p.Ground = C(0.52f, 0.68f, 0.4f); p.Road = C(0.8f, 0.81f, 0.84f); p.Rail = C(0.2f, 0.55f, 0.92f);
                    p.SkyAmbient = C(0.62f, 0.68f, 0.78f); p.GroundAmbient = C(0.38f, 0.36f, 0.34f);
                    break;
            }
            return p;
        }

        /// <summary>Applies the palette's global lighting and fog to the shaders.</summary>
        public static void ApplyLighting(in BiomePalette p)
        {
            // Ambient + sun must stay under 1.0 on up-facing surfaces, or light roads clip to white.
            const float Exposure = 0.78f;
            Materials.SetLighting(p.LightDir, p.Light * Exposure, p.SkyAmbient * Exposure, p.GroundAmbient);
            // Fog closes in no later than the scenery draw distance, so props never pop in on lower tiers.
            float fogEnd = Mathf.Min(p.FogEnd, DeviceQuality.SceneryDistance);
            Materials.SetFog(p.Fog, Mathf.Min(p.FogStart, fogEnd * 0.4f), fogEnd);
        }

        // ------------------------------------------------------------------ props

        /// <summary>Scatters biome props on both sides of the road between z0 and z1.</summary>
        public static void Decorate(Biome b, SceneryRenderer sc, float z0, float z1, System.Random rng)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float z = z0 + R(rng, 0f, 6f);
                while (z < z1)
                {
                    float x = side * R(rng, 7.5f, 26f);
                    Prop(b, sc, rng, x, z, side);
                    z += R(rng, 4.5f, 9.5f);
                }
            }
            if (b == Biome.Industrial) Pipes(sc, z0, z1);
        }

        static void Prop(Biome b, SceneryRenderer sc, System.Random rng, float x, float z, int side)
        {
            float r = (float)rng.NextDouble();
            float s = R(rng, 0.8f, 1.25f);
            switch (b)
            {
                case Biome.Desert:
                    if (r < 0.3f) Dune(sc, x, z, s);
                    else if (r < 0.55f) Cactus(sc, rng, x, z, s);
                    else if (r < 0.8f) Rock(sc, rng, x, z, s, C(0.82f, 0.62f, 0.42f));
                    else if (r < 0.9f) Ruin(sc, rng, x, z, s);
                    else Palm(sc, rng, x, z, s);
                    break;
                case Biome.City:
                    if (Mathf.Abs(x) > 10f && r < 0.6f) Building(sc, rng, x, z, side);
                    else if (r < 0.75f) RoundTree(sc, x, z, s, C(0.35f, 0.65f, 0.32f), true);
                    else if (r < 0.88f) Car(sc, rng, x, z);
                    else Lamp(sc, x, z, side);
                    break;
                case Biome.Snow:
                    if (r < 0.5f) Pine(sc, x, z, s, true);
                    else if (r < 0.68f) Mound(sc, x, z, s);
                    else if (r < 0.82f) IceSpike(sc, rng, x, z, s);
                    else if (r < 0.92f) Cabin(sc, x, z, s);
                    else Rock(sc, rng, x, z, s, C(0.6f, 0.64f, 0.7f));
                    break;
                case Biome.Jungle:
                    if (r < 0.4f) Palm(sc, rng, x, z, s);
                    else if (r < 0.7f) Bush(sc, rng, x, z, s);
                    else if (r < 0.85f) RoundTree(sc, x, z, s * 1.3f, C(0.16f, 0.5f, 0.22f), false);
                    else Rock(sc, rng, x, z, s, C(0.42f, 0.5f, 0.38f));
                    break;
                case Biome.Industrial:
                    if (r < 0.28f) StorageTank(sc, x, z, s);
                    else if (r < 0.5f) Containers(sc, rng, x, z);
                    else if (r < 0.65f) Chimney(sc, x, z, s);
                    else if (r < 0.78f) Crane(sc, x, z, side);
                    else Crates(sc, rng, x, z);
                    break;
                default: // Military base
                    if (r < 0.22f) Tent(sc, x, z, s);
                    else if (r < 0.42f) Crates(sc, rng, x, z);
                    else if (r < 0.58f) Sandbags(sc, x, z, side);
                    else if (r < 0.68f) Watchtower(sc, x, z);
                    else if (r < 0.85f) RoundTree(sc, x, z, s, C(0.3f, 0.58f, 0.28f), false);
                    else Truck(sc, x, z, side);
                    break;
            }
        }

        // ---- individual props (all sizes in metres)

        static void RoundTree(SceneryRenderer sc, float x, float z, float s, Color leaves, bool planter)
        {
            if (planter) sc.Add(MeshFactory.Box, new Vector3(x, 0.3f, z), 0f, new Vector3(1.4f, 0.6f, 1.4f), C(0.6f, 0.58f, 0.55f));
            sc.Add(MeshFactory.Cylinder, new Vector3(x, 1f * s, z), 0f, new Vector3(0.3f, 2f, 0.3f) * s, C(0.45f, 0.3f, 0.18f));
            sc.Add(MeshFactory.Sphere, new Vector3(x, 2.6f * s, z), 0f, new Vector3(2.4f, 2.2f, 2.4f) * s, leaves);
        }

        static void Pine(SceneryRenderer sc, float x, float z, float s, bool snowy)
        {
            var green = C(0.18f, 0.42f, 0.3f);
            sc.Add(MeshFactory.Cylinder, new Vector3(x, 0.6f * s, z), 0f, new Vector3(0.35f, 1.2f, 0.35f) * s, C(0.4f, 0.27f, 0.17f));
            sc.Add(MeshFactory.Cone, new Vector3(x, 1.8f * s, z), 0f, new Vector3(2.6f, 1.8f, 2.6f) * s, green);
            sc.Add(MeshFactory.Cone, new Vector3(x, 2.8f * s, z), 0f, new Vector3(2f, 1.6f, 2f) * s, green);
            sc.Add(MeshFactory.Cone, new Vector3(x, 3.7f * s, z), 0f, new Vector3(1.3f, 1.3f, 1.3f) * s, snowy ? Color.white : green);
        }

        static void Palm(SceneryRenderer sc, System.Random rng, float x, float z, float s)
        {
            float lean = R(rng, -12f, 12f);
            var rot = Quaternion.Euler(0f, 0f, lean);
            Vector3 p = new Vector3(x, 0f, z);
            for (int i = 0; i < 4; i++)
            {
                var segPos = p + rot * new Vector3(0f, (0.8f + i * 1.4f) * s, 0f);
                sc.Add(MeshFactory.Cylinder, segPos, rot, new Vector3(0.35f - i * 0.04f, 1.5f, 0.35f - i * 0.04f) * s, C(0.55f, 0.4f, 0.25f));
            }
            var top = p + rot * new Vector3(0f, 6f * s, 0f);
            for (int i = 0; i < 6; i++)
            {
                var leaf = Quaternion.Euler(0f, i * 60f, 0f) * Quaternion.Euler(25f, 0f, 0f);
                sc.Add(MeshFactory.Box, top + leaf * new Vector3(0f, 0f, 1.3f * s), leaf, new Vector3(0.7f, 0.08f, 2.6f) * s, C(0.2f, 0.62f, 0.25f));
            }
        }

        static void Bush(SceneryRenderer sc, System.Random rng, float x, float z, float s)
        {
            int n = 2 + rng.Next(2);
            for (int i = 0; i < n; i++)
                sc.Add(MeshFactory.Sphere, new Vector3(x + R(rng, -1f, 1f), 0.6f * s, z + R(rng, -1f, 1f)), R(rng, 0f, 360f),
                    new Vector3(1.8f, 1.3f, 1.8f) * s, C(0.2f + R(rng, 0f, 0.1f), 0.55f + R(rng, 0f, 0.15f), 0.22f));
        }

        static void Rock(SceneryRenderer sc, System.Random rng, float x, float z, float s, Color c)
        {
            sc.Add(MeshFactory.Sphere, new Vector3(x, 0.4f * s, z), R(rng, 0f, 360f), new Vector3(R(rng, 1.4f, 2.4f), R(rng, 0.9f, 1.5f), R(rng, 1.4f, 2.2f)) * s, c);
        }

        static void Dune(SceneryRenderer sc, float x, float z, float s) =>
            sc.Add(MeshFactory.Hemisphere, new Vector3(x * 1.2f, -0.1f, z), 0f, new Vector3(10f, 2.6f, 14f) * s, C(0.96f, 0.8f, 0.55f));

        static void Mound(SceneryRenderer sc, float x, float z, float s) =>
            sc.Add(MeshFactory.Hemisphere, new Vector3(x, -0.1f, z), 0f, new Vector3(5f, 1.6f, 6f) * s, Color.white);

        static void Cactus(SceneryRenderer sc, System.Random rng, float x, float z, float s)
        {
            var g = C(0.3f, 0.6f, 0.32f);
            sc.Add(MeshFactory.Cylinder, new Vector3(x, 1.4f * s, z), 0f, new Vector3(0.6f, 2.8f, 0.6f) * s, g);
            float h = R(rng, 1.2f, 1.9f) * s;
            sc.Add(MeshFactory.Cylinder, new Vector3(x - 0.55f * s, h, z), 0f, new Vector3(0.4f, 0.9f, 0.4f) * s, g);
            sc.Add(MeshFactory.Cylinder, new Vector3(x + 0.55f * s, h + 0.4f * s, z), 0f, new Vector3(0.4f, 0.9f, 0.4f) * s, g);
        }

        static void Ruin(SceneryRenderer sc, System.Random rng, float x, float z, float s)
        {
            var c = C(0.86f, 0.72f, 0.55f);
            sc.Add(MeshFactory.Box, new Vector3(x, 1.2f * s, z), R(rng, -20f, 20f), new Vector3(4f, 2.4f, 0.6f) * s, c);
            sc.Add(MeshFactory.Box, new Vector3(x + 1.6f * s, 0.7f * s, z + 1.2f), 90f, new Vector3(2.4f, 1.4f, 0.6f) * s, c);
        }

        static void IceSpike(SceneryRenderer sc, System.Random rng, float x, float z, float s) =>
            sc.Add(MeshFactory.Cone, new Vector3(x, 1.2f * s, z), Quaternion.Euler(R(rng, -15f, 15f), 0f, R(rng, -15f, 15f)),
                new Vector3(1f, 2.6f, 1f) * s, C(0.65f, 0.88f, 1f));

        static void Cabin(SceneryRenderer sc, float x, float z, float s)
        {
            sc.Add(MeshFactory.Box, new Vector3(x, 1.2f * s, z), 0f, new Vector3(4f, 2.4f, 3.4f) * s, C(0.55f, 0.36f, 0.22f));
            sc.Add(MeshFactory.Wedge, new Vector3(x, 3f * s, z), 90f, new Vector3(3.8f, 1.4f, 4.4f) * s, Color.white);
        }

        static void Building(SceneryRenderer sc, System.Random rng, float x, float z, int side)
        {
            float w = R(rng, 5f, 8f), d = R(rng, 6f, 9f), h = R(rng, 6f, 22f);
            Color[] tones = { C(0.95f, 0.78f, 0.62f), C(0.7f, 0.82f, 0.95f), C(0.92f, 0.9f, 0.86f), C(0.85f, 0.65f, 0.6f), C(0.75f, 0.9f, 0.8f) };
            var c = tones[rng.Next(tones.Length)];
            float bx = side * (Mathf.Abs(x) + w * 0.5f);
            sc.Add(MeshFactory.Box, new Vector3(bx, h * 0.5f, z), 0f, new Vector3(w, h, d), c);
            sc.Add(MeshFactory.Box, new Vector3(bx, h + 0.2f, z), 0f, new Vector3(w + 0.3f, 0.4f, d + 0.3f), c * 0.85f);
            float face = bx - side * (w * 0.5f + 0.03f);
            var glass = C(0.35f, 0.5f, 0.7f);
            for (float y = 2f; y < h - 1f; y += 2.6f)
                sc.Add(MeshFactory.Box, new Vector3(face, y, z), 0f, new Vector3(0.06f, 1.1f, d * 0.8f), glass);
        }

        static void Car(SceneryRenderer sc, System.Random rng, float x, float z)
        {
            Color[] paint = { C(0.95f, 0.35f, 0.3f), C(0.3f, 0.6f, 0.95f), C(1f, 0.85f, 0.25f), C(0.95f, 0.95f, 0.95f) };
            var c = paint[rng.Next(paint.Length)];
            float px = Mathf.Sign(x) * 7f;
            sc.Add(MeshFactory.Box, new Vector3(px, 0.6f, z), 0f, new Vector3(1.8f, 0.7f, 3.8f), c);
            sc.Add(MeshFactory.Box, new Vector3(px, 1.15f, z - 0.2f), 0f, new Vector3(1.6f, 0.6f, 2f), C(0.45f, 0.6f, 0.75f));
            for (int i = 0; i < 4; i++)
                sc.Add(MeshFactory.Cylinder, new Vector3(px + (i % 2 == 0 ? -0.9f : 0.9f), 0.35f, z + (i < 2 ? -1.2f : 1.2f)),
                    Quaternion.Euler(0f, 0f, 90f), new Vector3(0.7f, 0.25f, 0.7f), C(0.15f, 0.15f, 0.17f));
        }

        static void Lamp(SceneryRenderer sc, float x, float z, int side)
        {
            float px = side * 6.6f;
            sc.Add(MeshFactory.Cylinder, new Vector3(px, 2.5f, z), 0f, new Vector3(0.18f, 5f, 0.18f), C(0.3f, 0.32f, 0.36f));
            sc.Add(MeshFactory.Box, new Vector3(px - side * 0.6f, 5f, z), 0f, new Vector3(1.4f, 0.2f, 0.4f), C(0.3f, 0.32f, 0.36f));
            sc.Add(MeshFactory.Box, new Vector3(px - side * 1.1f, 4.85f, z), 0f, new Vector3(0.5f, 0.12f, 0.35f), C(1f, 0.95f, 0.7f));
        }

        static void Tent(SceneryRenderer sc, float x, float z, float s)
        {
            sc.Add(MeshFactory.Wedge, new Vector3(x, 1f * s, z), 0f, new Vector3(3f, 2f, 4f) * s, C(0.45f, 0.52f, 0.3f));
            sc.Add(MeshFactory.Box, new Vector3(x, 0.5f * s, z - 2f * s), 0f, new Vector3(0.8f, 1f, 0.05f) * s, C(0.2f, 0.22f, 0.15f));
        }

        static void Crates(SceneryRenderer sc, System.Random rng, float x, float z)
        {
            int n = 1 + rng.Next(4);
            for (int i = 0; i < n; i++)
            {
                float y = i < 3 ? 0.6f : 1.8f;
                float ox = i < 3 ? (i - 1) * 1.25f : 0f;
                sc.Add(MeshFactory.Box, new Vector3(x + ox, y, z), R(rng, -8f, 8f), Vector3.one * 1.2f, C(0.7f, 0.5f, 0.28f));
            }
        }

        static void Sandbags(SceneryRenderer sc, float x, float z, int side)
        {
            float px = side * Mathf.Max(8f, Mathf.Abs(x) * 0.6f);
            for (int row = 0; row < 2; row++)
            for (int i = 0; i < 4; i++)
                sc.Add(MeshFactory.Sphere, new Vector3(px, 0.3f + row * 0.45f, z - 1.6f + i * 1.05f + row * 0.5f), 0f,
                    new Vector3(0.9f, 0.5f, 1.1f), C(0.82f, 0.74f, 0.55f));
        }

        static void Watchtower(SceneryRenderer sc, float x, float z)
        {
            var wood = C(0.55f, 0.4f, 0.26f);
            for (int i = 0; i < 4; i++)
                sc.Add(MeshFactory.Cylinder, new Vector3(x + (i % 2 == 0 ? -1f : 1f), 2.5f, z + (i < 2 ? -1f : 1f)), 0f, new Vector3(0.25f, 5f, 0.25f), wood);
            sc.Add(MeshFactory.Box, new Vector3(x, 5.2f, z), 0f, new Vector3(2.8f, 0.3f, 2.8f), wood);
            sc.Add(MeshFactory.Box, new Vector3(x, 5.8f, z), 0f, new Vector3(2.6f, 0.9f, 2.6f), C(0.45f, 0.52f, 0.3f));
            sc.Add(MeshFactory.Wedge, new Vector3(x, 6.9f, z), 0f, new Vector3(3.2f, 1.2f, 3.2f), C(0.3f, 0.36f, 0.22f));
        }

        static void Truck(SceneryRenderer sc, float x, float z, int side)
        {
            float px = side * 8.5f;
            var olive = C(0.4f, 0.46f, 0.28f);
            sc.Add(MeshFactory.Box, new Vector3(px, 1.2f, z), 0f, new Vector3(2.3f, 1.8f, 4.2f), olive);
            sc.Add(MeshFactory.Box, new Vector3(px, 1f, z - 2.9f), 0f, new Vector3(2.2f, 1.5f, 1.6f), olive * 0.9f);
            for (int i = 0; i < 4; i++)
                sc.Add(MeshFactory.Cylinder, new Vector3(px + (i % 2 == 0 ? -1.15f : 1.15f), 0.45f, z + (i < 2 ? -2.6f : 1.2f)),
                    Quaternion.Euler(0f, 0f, 90f), new Vector3(0.9f, 0.35f, 0.9f), C(0.15f, 0.15f, 0.17f));
        }

        static void StorageTank(SceneryRenderer sc, float x, float z, float s)
        {
            var c = C(0.82f, 0.84f, 0.86f);
            sc.Add(MeshFactory.Cylinder, new Vector3(x * 1.1f, 2.5f * s, z), 0f, new Vector3(5f, 5f, 5f) * s, c);
            sc.Add(MeshFactory.Hemisphere, new Vector3(x * 1.1f, 5f * s, z), 0f, new Vector3(5f, 1.6f, 5f) * s, c * 0.92f);
            sc.Add(MeshFactory.Cylinder, new Vector3(x * 1.1f, 2.5f * s, z), 0f, new Vector3(5.05f, 0.3f, 5.05f) * s, C(0.9f, 0.3f, 0.25f));
        }

        static void Containers(SceneryRenderer sc, System.Random rng, float x, float z)
        {
            Color[] cs = { C(0.85f, 0.3f, 0.25f), C(0.25f, 0.5f, 0.8f), C(0.3f, 0.6f, 0.35f), C(0.95f, 0.6f, 0.15f) };
            int stack = 1 + rng.Next(3);
            for (int i = 0; i < stack; i++)
                sc.Add(MeshFactory.Box, new Vector3(x, 1.25f + i * 2.5f, z), R(rng, -4f, 4f), new Vector3(2.5f, 2.5f, 6f), cs[rng.Next(cs.Length)]);
        }

        static void Chimney(SceneryRenderer sc, float x, float z, float s)
        {
            for (int i = 0; i < 6; i++)
                sc.Add(MeshFactory.Cylinder, new Vector3(x * 1.2f, (1.5f + i * 3f) * s, z), 0f, new Vector3(1.8f - i * 0.12f, 3f, 1.8f - i * 0.12f) * s,
                    i % 2 == 0 ? C(0.85f, 0.3f, 0.25f) : Color.white);
        }

        static void Crane(SceneryRenderer sc, float x, float z, int side)
        {
            var y = C(1f, 0.75f, 0.12f);
            float px = side * Mathf.Max(12f, Mathf.Abs(x));
            sc.Add(MeshFactory.Box, new Vector3(px, 7f, z), 0f, new Vector3(0.9f, 14f, 0.9f), y);
            sc.Add(MeshFactory.Box, new Vector3(px - side * 4f, 13.8f, z), 0f, new Vector3(10f, 0.7f, 0.7f), y);
            sc.Add(MeshFactory.Box, new Vector3(px - side * 8f, 11f, z), 0f, new Vector3(0.1f, 5f, 0.1f), C(0.2f, 0.2f, 0.2f));
        }

        static void Pipes(SceneryRenderer sc, float z0, float z1)
        {
            var c = C(0.55f, 0.58f, 0.62f);
            for (int side = -1; side <= 1; side += 2)
            for (float z = z0; z < z1; z += 12f)
            {
                sc.Add(MeshFactory.Cylinder, new Vector3(side * 8f, 2.2f, z + 6f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.6f, 12f, 0.6f), c);
                sc.Add(MeshFactory.Box, new Vector3(side * 8f, 1.1f, z), 0f, new Vector3(0.3f, 2.2f, 0.3f), C(0.35f, 0.36f, 0.4f));
            }
        }

        static float R(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
    }
}

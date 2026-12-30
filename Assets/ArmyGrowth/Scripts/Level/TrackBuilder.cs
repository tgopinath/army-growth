using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>Victory-runway layout shared by the track builder and the level runner.</summary>
    public static class Runway
    {
        public const int Tiles = 5;          // x2 .. x6
        public const float TileLength = 6f;

        public static float Start(LevelDef def) => def.Length + (def.HasBoss ? 28f : 8f);
        public static float TileZ(LevelDef def, int k) => Start(def) + k * TileLength;
        public static float End(LevelDef def) => TileZ(def, Tiles);
        public static int Multiplier(int tile) => tile + 2;

        /// <summary>Soldiers left behind to enter tile k (0-based): step x (k + 1).</summary>
        public static int Cost(LevelDef def, int tile) => Mathf.Max(1, def.RunwayStep) * (tile + 1);

        /// <summary>
        /// Multiplier reached by an army of <paramref name="soldiers"/>: each tile is entered only if the
        /// army is strictly larger than its cost, so at least one soldier always finishes.
        /// </summary>
        public static int Reach(LevelDef def, int soldiers, out int spent)
        {
            int mult = 1;
            spent = 0;
            for (int k = 0; k < Tiles; k++)
            {
                int cost = Cost(def, k);
                if (soldiers - spent <= cost) break;
                spent += cost;
                mult = Multiplier(k);
            }
            return mult;
        }
    }

    /// <summary>
    /// Builds the road for a level: biome palette and lighting, curbs and rails, lane markings,
    /// start line, finish arch or boss arena, the victory runway and the instanced scenery.
    /// </summary>
    public static class TrackBuilder
    {
        public static BiomePalette Build(LevelDef def, Transform root, SceneryRenderer scenery)
        {
            var pal = def.PaletteOverride ?? Biomes.Palette(def.Biome);
            Biomes.ApplyLighting(pal);
            scenery.Tint = def.PropTint;
            scenery.TintAmount = def.PropTintAmount;

            float start = -30f, end = Runway.End(def) + 40f;
            float mid = (start + end) * 0.5f, span = end - start;
            float hw = GameConfig.RoadHalfWidth;

            Shapes.Solid(root, MeshFactory.Box, new Vector3(0f, -0.6f, mid), new Vector3(220f, 1f, span + 260f), pal.Ground, name: "Ground");
            Shapes.Solid(root, MeshFactory.Box, new Vector3(0f, -0.06f, mid), new Vector3(hw * 2f + 0.4f, 0.1f, span), pal.Road, name: "Road");
            for (int s = -1; s <= 1; s += 2)
            {
                Shapes.Solid(root, MeshFactory.Box, new Vector3(s * (hw + 0.35f), 0.08f, mid), new Vector3(0.5f, 0.3f, span), pal.Curb, name: "Curb");
                Shapes.Solid(root, MeshFactory.Box, new Vector3(s * (hw + 0.35f), 0.75f, mid), new Vector3(0.14f, 0.14f, span), pal.Rail, name: "Rail");
                for (float z = start; z < end; z += 6f)
                    scenery.Add(MeshFactory.Cylinder, new Vector3(s * (hw + 0.35f), 0.45f, z), 0f, new Vector3(0.18f, 0.6f, 0.18f), pal.Rail);
                if (def.Biome == Biome.Jungle)
                    Shapes.Solid(root, MeshFactory.Box, new Vector3(s * 9f, -0.08f, mid), new Vector3(4f, 0.1f, span), new Color(0.25f, 0.55f, 0.7f), name: "River");
            }
            for (float z = 6f; z < def.Length; z += 9f)
                scenery.Add(MeshFactory.Box, new Vector3(0f, 0.005f, z), 0f, new Vector3(0.18f, 0.02f, 3.2f), pal.Line);

            Shapes.Solid(root, MeshFactory.Box, new Vector3(0f, 0.005f, 0.2f), new Vector3(hw * 2f, 0.02f, 0.4f), Color.white, name: "StartLine");
            if (def.HasBoss) BuildArena(root, def.Length, hw);
            BuildFinish(root, def.HasBoss ? Runway.Start(def) - 2f : def.Length, hw);
            BuildRunway(root, def, hw);

            Biomes.Decorate(def.Biome, scenery, start, end, new System.Random(def.Number * 3571 + 17));
            return pal;
        }

        static void BuildArena(Transform root, float z, float hw)
        {
            var danger = new Color(0.95f, 0.25f, 0.2f);
            for (int i = 0; i < 10; i++)
            {
                var c = i % 2 == 0 ? danger : new Color(1f, 0.85f, 0.2f);
                Shapes.Solid(root, MeshFactory.Box, new Vector3(-hw + (i + 0.5f) * hw * 0.2f, 0.01f, z - 0.4f), new Vector3(hw * 0.2f, 0.02f, 0.5f), c, name: "ArenaLine");
            }
            Shapes.Solid(root, MeshFactory.Ring, new Vector3(0f, 0.012f, z + 17f), new Vector3(16f, 1f, 16f), new Color(0.6f, 0.12f, 0.12f), name: "ArenaRing");
            Shapes.Text(root, "BOSS ARENA", new Vector3(0f, 0.03f, z + 3f), 1f, danger, Quaternion.Euler(90f, 0f, 0f), false);
        }

        static void BuildFinish(Transform root, float z, float hw)
        {
            const int cols = 10;
            float cell = hw * 2f / cols;
            for (int row = 0; row < 2; row++)
            for (int c = 0; c < cols; c++)
            {
                var color = (row + c) % 2 == 0 ? new Color(0.12f, 0.12f, 0.14f) : Color.white;
                Shapes.Solid(root, MeshFactory.Box, new Vector3(-hw + cell * (c + 0.5f), 0.01f, z + cell * (row + 0.5f)),
                    new Vector3(cell, 0.02f, cell), color, name: "Checker");
            }
            var gold = Theme.Gold;
            Shapes.Solid(root, MeshFactory.Box, new Vector3(-hw - 0.4f, 2.2f, z), new Vector3(0.5f, 4.4f, 0.5f), gold, name: "ArchPost");
            Shapes.Solid(root, MeshFactory.Box, new Vector3(hw + 0.4f, 2.2f, z), new Vector3(0.5f, 4.4f, 0.5f), gold, name: "ArchPost");
            Shapes.Solid(root, MeshFactory.Box, new Vector3(0f, 4.5f, z), new Vector3(hw * 2f + 1.3f, 0.9f, 0.4f), Theme.Primary, name: "ArchBanner");
            Shapes.Text(root, "FINISH", new Vector3(0f, 4.5f, z - 0.25f), 0.7f, Color.white);
        }

        static void BuildRunway(Transform root, LevelDef def, float hw)
        {
            var from = new Color(0.25f, 0.75f, 0.85f);
            var to = Theme.Gold;
            for (int k = 0; k < Runway.Tiles; k++)
            {
                float z = Runway.TileZ(def, k) + Runway.TileLength * 0.5f;
                var c = Color.Lerp(from, to, k / (Runway.Tiles - 1f));
                Shapes.Solid(root, MeshFactory.Box, new Vector3(0f, 0.02f, z), new Vector3(hw * 2f - 0.2f, 0.04f, Runway.TileLength - 0.3f), c, name: "RunwayTile");
                Shapes.Text(root, "×" + Runway.Multiplier(k), new Vector3(0f, 0.06f, z), 2.2f, Color.white, Quaternion.Euler(90f, 0f, 0f));
            }
        }
    }
}

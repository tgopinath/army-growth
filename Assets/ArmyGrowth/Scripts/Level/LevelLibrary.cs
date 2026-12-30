using System;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// The 50 campaign levels, generated deterministically from the level number (same on every
    /// device, no level files to ship). The generator walks down the road placing "beats"
    /// (gate rows, waves, recruits, obstacles, power-ups) while simulating an expected army size,
    /// so enemy counts and boss health scale with what a reasonable player will have.
    ///
    /// Curve: difficulty d = (n-1)/49. Length grows 170 → 360 m, waves grow from ~35% to ~80% of
    /// the expected army, new enemy types are introduced at levels 4 (runners), 7 (heavies) and
    /// 12 (armoured), obstacles from level 2, shootable gates from 3, and weapons on gates from
    /// the level each weapon is introduced. Every 5th level ends with a boss; 50 is the Warlord.
    /// </summary>
    public static class LevelLibrary
    {
        public const int Count = 50;

        /// <summary>Last level number of each biome, in Biome enum order.</summary>
        static readonly int[] BiomeEnds = { 8, 16, 25, 33, 42, 50 };

        static readonly string[][] Names =
        {
            new[] { "Boot Camp", "Drill Yard", "Supply Depot", "Firing Range", "Barracks Run", "Motor Pool", "Radar Hill", "Command Post", "Iron Gate" },
            new[] { "Dune Sea", "Mirage Pass", "Scorpion Ridge", "Oasis Road", "Sandstorm", "Sun Valley", "Canyon Run", "Dust Bowl", "Cactus Flats" },
            new[] { "Main Street", "Old Town", "Market Square", "Harbour Drive", "Neon Avenue", "Tower Block", "Metro Line", "City Hall", "Skyline", "Rush Hour" },
            new[] { "Frostbite", "Glacier Gap", "Pine Pass", "White Out", "Ice Bridge", "Avalanche", "Polar Base", "Snowcap", "Blizzard" },
            new[] { "Green Hell", "Vine Road", "River Bend", "Temple Run", "Monsoon", "Canopy", "Croc Creek", "Mudslide", "Lost Ruins", "Wild Trail" },
            new[] { "Steel Works", "Refinery", "Smoke Stack", "Rail Yard", "Pipe Maze", "Foundry", "Power Plant", "Last Stand" }
        };

        public static Biome BiomeFor(int n)
        {
            for (int i = 0; i < BiomeEnds.Length; i++)
                if (n <= BiomeEnds[i]) return (Biome)i;
            return Biome.Industrial;
        }

        /// <summary>First level number of a biome.</summary>
        public static int BiomeStart(Biome b) => b == Biome.MilitaryBase ? 1 : BiomeEnds[(int)b - 1] + 1;

        public static bool IsBossLevel(int n) => n % 5 == 0;

        public static BossType BossFor(int n) => n >= Count ? BossType.Warlord : (BossType)(((n / 5) - 1) % 3);

        public static string NameFor(int n)
        {
            if (IsBossLevel(n)) return GameConfig.BossName(BossFor(n));
            var biome = BiomeFor(n);
            var list = Names[(int)biome];
            return list[(n - BiomeStart(biome)) % list.Length];
        }

        // ------------------------------------------------------------------ generation

        enum Beat { Gates, ShootGate, Special, Wave, Recruits, Obstacle }

        public static LevelDef Generate(int n) => Generate(n, 0);

        /// <summary>
        /// Level <paramref name="n"/>'s difficulty with a different layout: <paramref name="salt"/> 0 is the
        /// campaign level itself; any other value reseeds the layout (season levels).
        /// </summary>
        public static LevelDef Generate(int n, int salt)
        {
            n = Mathf.Clamp(n, 1, Count);
            var rng = new System.Random(7919 * n + 104729 + salt * 15485863);
            float d = (n - 1) / (float)(Count - 1);
            bool boss = IsBossLevel(n);

            var def = new LevelDef
            {
                Number = n,
                Name = NameFor(n),
                Biome = BiomeFor(n),
                Difficulty = d,
                Length = Mathf.Round(170f + d * 190f)
            };

            // Expected army: base squad plus the permanent upgrades a typical player owns by now.
            float army = GameConfig.StartSoldiers + Mathf.Min(8f, n * 0.3f);
            float z = 22f;
            int beat = 0, sinceWave = 0, gates = 0;

            while (z < def.Length - 32f)
            {
                var kind = Choose(rng, n, beat, sinceWave, gates);
                if (kind == Beat.Gates || kind == Beat.ShootGate || kind == Beat.Special) gates++;
                switch (kind)
                {
                    case Beat.Gates: army = GateRow(def, rng, z, army, d, n); break;
                    case Beat.ShootGate: army = ShootGate(def, rng, z, army, d); break;
                    case Beat.Special: army = SpecialGate(def, rng, z, army, n); break;
                    case Beat.Wave: army = Wave(def, rng, z, army, d, n); break;
                    case Beat.Recruits: army = Recruits(def, rng, z, army, d); break;
                    case Beat.Obstacle: army = Obstacle(def, rng, z, army, d, n); break;
                }
                sinceWave = kind == Beat.Wave ? 0 : sinceWave + 1;
                beat++;
                z += Mathf.Lerp(24f, 20f, d) + Range(rng, 0f, 5f);
            }

            if (boss)
            {
                float duration = Mathf.Lerp(18f, 36f, d);
                float dpsPerSoldier = 1.6f * (1f + 0.04f * Mathf.Min(n, 30));
                def.Boss = new BossDef(BossFor(n), Mathf.Round(army * dpsPerSoldier * duration / 10f) * 10f);
            }
            else
            {
                int total = Mathf.Clamp(Mathf.RoundToInt(army * Mathf.Lerp(0.9f, 1.25f, d)), 8, 300);
                def.FinalHorde = MakeWave(def.Length - 12f, 0f, total, d, n);
                def.FinalHorde.Spread = 0.8f;
                army = Mathf.Max(4f, army - total * Mathf.Lerp(0.25f, 0.5f, d));
            }

            def.ExpectedArmy = Mathf.Max(4, Mathf.RoundToInt(army));
            def.RunwayStep = Mathf.Max(2, Mathf.RoundToInt(def.ExpectedArmy / 9f));
            return def;
        }

        /// <summary>Level 1 teaches in a fixed order: gates, gates, recruits, gates, a first wave.</summary>
        static readonly Beat[] FirstLevel = { Beat.Gates, Beat.Gates, Beat.Recruits, Beat.Gates, Beat.Wave, Beat.Gates };

        static Beat Choose(System.Random rng, int n, int beat, int sinceWave, int gatesSoFar)
        {
            if (n == 1) return FirstLevel[beat % FirstLevel.Length];
            if (beat == 0) return Beat.Gates;
            // Keep at least half of all beats as gate rows so the army always has room to grow.
            if (gatesSoFar * 2 <= beat) return Beat.Gates;
            if (sinceWave >= 2) return Beat.Wave;

            float wGates = 30f, wWave = 25f, wRecruit = 11f, wObstacle = 14f, wSpecial = 10f, wShoot = n >= 3 ? 9f : 0f;
            float total = wGates + wWave + wRecruit + wObstacle + wSpecial + wShoot;
            float r = (float)rng.NextDouble() * total;
            if ((r -= wGates) < 0f) return Beat.Gates;
            if ((r -= wWave) < 0f) return Beat.Wave;
            if ((r -= wRecruit) < 0f) return Beat.Recruits;
            if ((r -= wObstacle) < 0f) return Beat.Obstacle;
            if ((r -= wSpecial) < 0f) return Beat.Special;
            return Beat.ShootGate;
        }

        static float GateRow(LevelDef def, System.Random rng, float z, float army, float d, int n)
        {
            var good = GoodGate(rng, army, d);
            var alt = AltGate(rng, army, d, n, good);
            bool goodLeft = rng.NextDouble() < 0.5;
            Side(good, goodLeft);
            Side(alt, !goodLeft);
            def.GateRows.Add(new GateRowDef(z, good, alt));

            float a = Apply(army, good), b = Apply(army, alt);
            return Mathf.Max(Mathf.Max(a, b) * 0.85f + Mathf.Min(a, b) * 0.15f, 3f);
        }

        static GateDef GoodGate(System.Random rng, float army, float d)
        {
            double r = rng.NextDouble();
            if (army < 25f && r < 0.25) return new GateDef { Op = GateOp.Multiply, Value = 3f };
            if (army < 120f && r < 0.45) return new GateDef { Op = GateOp.Multiply, Value = 2f };
            int add = Mathf.Max(Mathf.RoundToInt(Mathf.Lerp(6f, 30f, d) * Range(rng, 0.8f, 1.3f)), Mathf.RoundToInt(army * 0.25f));
            return new GateDef { Op = GateOp.Add, Value = add };
        }

        static GateDef AltGate(System.Random rng, float army, float d, int n, GateDef good)
        {
            double r = rng.NextDouble();
            if (r < 0.35) return new GateDef { Op = GateOp.Subtract, Value = Mathf.Max(2, Mathf.RoundToInt(Mathf.Lerp(4f, 25f, d) * Range(rng, 0.8f, 1.2f))) };
            if (r < 0.5 && n >= 4) return new GateDef { Op = GateOp.Divide, Value = 2f };
            if (r < 0.8)
            {
                int small = Mathf.Max(2, Mathf.RoundToInt((good.Op == GateOp.Add ? good.Value : army) * Range(rng, 0.3f, 0.6f)));
                return new GateDef { Op = GateOp.Add, Value = small };
            }
            return new GateDef { Op = GateOp.Firepower, Value = rng.NextDouble() < 0.5 ? 25f : 50f };
        }

        static float ShootGate(LevelDef def, System.Random rng, float z, float army, float d)
        {
            int start = -Mathf.Max(4, Mathf.RoundToInt(Mathf.Lerp(5f, 20f, d) * Range(rng, 0.8f, 1.2f)));
            var shoot = new GateDef { Op = GateOp.Add, Value = start }.AsShootable(Mathf.Max(10f, -start * 1.5f));
            bool left = rng.NextDouble() < 0.5;
            Side(shoot, left);
            var other = new GateDef { Op = GateOp.Subtract, Value = Mathf.Max(2, Mathf.RoundToInt(army * 0.15f)) };
            Side(other, !left);
            def.GateRows.Add(new GateRowDef(z, shoot, other));
            // Assume the player shoots it up to about half its cap.
            return army + Mathf.Max(0f, shoot.ShootCap * 0.4f);
        }

        static float SpecialGate(LevelDef def, System.Random rng, float z, float army, int n)
        {
            GateDef power;
            switch (rng.Next(4))
            {
                case 0: power = new GateDef { Op = GateOp.Health, Value = 1f }; break;
                case 1: power = new GateDef { Op = GateOp.Speed, Value = 5f }; break;
                case 2: power = new GateDef { Op = GateOp.WeaponLevel, Value = 1f }; break;
                default: power = new GateDef { Op = GateOp.Firepower, Value = 50f }; break;
            }

            // Pick a weapon introduced by this level (not the rifle).
            int available = 0;
            for (int w = 1; w < GameConfig.WeaponCount; w++)
                if (GameConfig.Weapon((WeaponType)w).GateFromLevel <= n) available++;

            GateDef other;
            if (available > 0)
            {
                int pick = rng.Next(available), k = 0;
                var weapon = WeaponType.Shotgun;
                for (int w = 1; w < GameConfig.WeaponCount; w++)
                {
                    if (GameConfig.Weapon((WeaponType)w).GateFromLevel > n) continue;
                    if (k++ == pick) { weapon = (WeaponType)w; break; }
                }
                other = new GateDef { Op = GateOp.Weapon, Weapon = weapon };
            }
            else other = new GateDef { Op = GateOp.Add, Value = Mathf.Max(3, Mathf.RoundToInt(army * 0.3f)) };

            bool left = rng.NextDouble() < 0.5;
            Side(power, left);
            Side(other, !left);
            def.GateRows.Add(new GateRowDef(z, power, other));
            return army;
        }

        static float Wave(LevelDef def, System.Random rng, float z, float army, float d, int n)
        {
            int total = Mathf.Clamp(Mathf.RoundToInt(army * Mathf.Lerp(0.6f, 0.95f, d) * Range(rng, 0.85f, 1.15f)), 3, 220);
            var w = MakeWave(z, Range(rng, -2.5f, 2.5f), total, d, n);
            def.Waves.Add(w);
            return Mathf.Max(4f, army - total * Mathf.Lerp(0.2f, 0.45f, d));
        }

        /// <summary>Splits <paramref name="total"/> threat units into enemy types available at level n.</summary>
        static WaveDef MakeWave(float z, float x, int total, float d, int n)
        {
            int fast = n >= 4 ? Mathf.RoundToInt(total * Mathf.Lerp(0.1f, 0.3f, d)) : 0;
            int heavy = n >= 7 ? Mathf.RoundToInt(total * Mathf.Lerp(0.04f, 0.1f, d)) : 0;
            int armoured = n >= 12 ? Mathf.RoundToInt(total * Mathf.Lerp(0.06f, 0.16f, d)) : 0;
            int basic = Mathf.Max(1, total - fast - heavy * 3 - armoured * 2);
            return new WaveDef(z, x, basic, fast, heavy, armoured);
        }

        static float Recruits(LevelDef def, System.Random rng, float z, float army, float d)
        {
            int count = Mathf.RoundToInt(Mathf.Lerp(4f, 15f, d) * Range(rng, 0.8f, 1.2f));
            float x = (rng.NextDouble() < 0.5 ? -1f : 1f) * Range(rng, 1f, 3.3f);
            def.Recruits.Add(new RecruitDef(z, x, count));
            return army + count * 0.8f;
        }

        static float Obstacle(LevelDef def, System.Random rng, float z, float army, float d, int n)
        {
            double r = rng.NextDouble();
            if (n < 2 || r < 0.45)
            {
                float hp = Mathf.Round(Mathf.Lerp(8f, 60f, d) * Range(rng, 0.8f, 1.2f));
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                def.Obstacles.Add(ObstacleDef.Wall(z, side * Range(1.5f, 2.6f, rng), hp, Range(rng, 3.4f, 5f)));
                return Mathf.Max(4f, army - hp * 0.15f);
            }
            if (r < 0.75)
            {
                def.Obstacles.Add(ObstacleDef.Saw(z, 0f, Range(rng, 2.5f, 3.6f), Mathf.Lerp(1.6f, 3.4f, d)));
                return army * 0.95f;
            }
            // Barrel cluster guarding a small wave: shoot the barrels into the enemies.
            int barrels = 2 + rng.Next(3);
            for (int i = 0; i < barrels; i++)
                def.Obstacles.Add(ObstacleDef.Barrel(z + Range(rng, -0.5f, 0.5f), -3.5f + i * (7f / Mathf.Max(1, barrels - 1))));
            def.Waves.Add(MakeWave(z + 4f, 0f, Mathf.Max(4, Mathf.RoundToInt(army * 0.3f)), d, n));
            return army * 0.95f;
        }

        // ------------------------------------------------------------------ helpers

        static void Side(GateDef g, bool left)
        {
            g.XMin = left ? -GameConfig.RoadHalfWidth : 0f;
            g.XMax = left ? 0f : GameConfig.RoadHalfWidth;
        }

        static float Apply(float army, GateDef g)
        {
            if (GateMath.ChangesCount(g.Op)) return GateMath.ApplyCount(Mathf.RoundToInt(army), g.Op, g.Value);
            return army * (g.Op == GateOp.Firepower ? 1.05f : 1f);
        }

        static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static float Range(float a, float b, System.Random rng) => Range(rng, a, b);
    }
}

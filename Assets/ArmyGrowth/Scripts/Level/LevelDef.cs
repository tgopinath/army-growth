using System.Collections.Generic;

namespace ArmyGrowth
{
    /// <summary>One gate panel. XMin/XMax are road-space metres (road spans -5..5).</summary>
    public sealed class GateDef
    {
        public GateOp Op;
        public float Value;
        public WeaponType Weapon;
        public float XMin;
        public float XMax;
        /// <summary>Bullets raise the value by 1 per hit (start negative, shoot it positive).</summary>
        public bool Shootable;
        public float ShootCap = 30f;

        public static GateDef Left(GateOp op, float value, WeaponType weapon = WeaponType.AssaultRifle) =>
            new GateDef { Op = op, Value = value, Weapon = weapon, XMin = -GameConfig.RoadHalfWidth, XMax = 0f };

        public static GateDef Right(GateOp op, float value, WeaponType weapon = WeaponType.AssaultRifle) =>
            new GateDef { Op = op, Value = value, Weapon = weapon, XMin = 0f, XMax = GameConfig.RoadHalfWidth };

        public GateDef AsShootable(float cap = 30f)
        {
            Shootable = true;
            ShootCap = cap;
            return this;
        }
    }

    /// <summary>Gates side by side at one distance. The army passes through exactly one (or none).</summary>
    public sealed class GateRowDef
    {
        public float Z;
        public readonly List<GateDef> Gates = new List<GateDef>();

        public GateRowDef(float z, params GateDef[] gates)
        {
            Z = z;
            Gates.AddRange(gates);
        }
    }

    /// <summary>An enemy formation waiting on the road. Enemies wake when the army comes within aggro range.</summary>
    public sealed class WaveDef
    {
        public float Z;
        public float X;
        public int Basic, Fast, Heavy, Armoured;
        /// <summary>Metres between enemies in the blob.</summary>
        public float Spread = 0.9f;

        public int Total => Basic + Fast + Heavy + Armoured;

        public WaveDef(float z, float x, int basic, int fast = 0, int heavy = 0, int armoured = 0)
        {
            Z = z; X = x; Basic = basic; Fast = fast; Heavy = heavy; Armoured = armoured;
        }
    }

    /// <summary>Stranded friendly soldiers that join the army on contact.</summary>
    public sealed class RecruitDef
    {
        public float Z, X;
        public int Count;

        public RecruitDef(float z, float x, int count) { Z = z; X = x; Count = count; }
    }

    public sealed class ObstacleDef
    {
        public ObstacleType Type;
        public float Z, X;
        /// <summary>Wall width in metres.</summary>
        public float Width = 3.4f;
        /// <summary>Wall / barrel hit points. A wall also absorbs one soldier per point.</summary>
        public float Hp = 10f;
        /// <summary>Saw: half-distance travelled sideways, and metres per second.</summary>
        public float MoveRange = 3.5f, MoveSpeed = 2f;

        public static ObstacleDef Wall(float z, float x, float hp, float width = 3.4f) =>
            new ObstacleDef { Type = ObstacleType.Wall, Z = z, X = x, Hp = hp, Width = width };

        public static ObstacleDef Saw(float z, float x, float range, float speed) =>
            new ObstacleDef { Type = ObstacleType.Saw, Z = z, X = x, MoveRange = range, MoveSpeed = speed };

        public static ObstacleDef Barrel(float z, float x) =>
            new ObstacleDef { Type = ObstacleType.Barrel, Z = z, X = x, Hp = 3f };
    }

    public sealed class BossDef
    {
        public BossType Type;
        public float Hp;
        /// <summary>Display name; empty uses the boss type's name.</summary>
        public string Name = "";

        public BossDef(BossType type, float hp) { Type = type; Hp = hp; }
    }

    /// <summary>
    /// Everything needed to build a level. Ordered lists are not required: the runner sorts by Z.
    /// Levels end either with a final horde (army holds at the finish until it is cleared)
    /// or with a boss arena at <see cref="Length"/>.
    /// </summary>
    public sealed class LevelDef
    {
        public int Number = 1;
        public string Name = "";
        public Biome Biome;
        public float Length = 200f;
        public int StartSoldiers = GameConfig.StartSoldiers;
        public readonly List<GateRowDef> GateRows = new List<GateRowDef>();
        public readonly List<WaveDef> Waves = new List<WaveDef>();
        public readonly List<RecruitDef> Recruits = new List<RecruitDef>();
        public readonly List<ObstacleDef> Obstacles = new List<ObstacleDef>();
        /// <summary>Final battle in front of the finish line (non-boss levels).</summary>
        public WaveDef FinalHorde;
        public BossDef Boss;

        /// <summary>0..1 position on the difficulty curve (level 1 = 0, level 50 = 1).</summary>
        public float Difficulty;
        /// <summary>Generator's estimate of the army size at the finish (used for balancing and tests).</summary>
        public int ExpectedArmy;
        /// <summary>Soldiers left behind per victory-runway tile step (tile k costs RunwayStep x k).</summary>
        public int RunwayStep = 2;

        public bool HasBoss => Boss != null;

        // ---- Season levels (see Seasons.CreateLevel). Campaign levels leave these at their defaults.

        /// <summary>1..10 for a season level, 0 for a campaign level.</summary>
        public int SeasonLevel;
        /// <summary>Season id ("yyyy-MM") a season level belongs to.</summary>
        public string SeasonId = "";
        /// <summary>Replaces the biome palette (season look).</summary>
        public BiomePalette? PaletteOverride;
        /// <summary>Roadside props are pulled toward this colour by <see cref="PropTintAmount"/> (0 = untouched).</summary>
        public UnityEngine.Color PropTint = UnityEngine.Color.white;
        public float PropTintAmount;
        /// <summary>Multiplies the coins paid for this level (season Bounty rule).</summary>
        public float CoinMultiplier = 1f;

        public bool IsSeason => SeasonLevel > 0;

        /// <summary>HUD / result label: "LEVEL 12" or "SEASON 3".</summary>
        public string Title => IsSeason ? $"SEASON {SeasonLevel}" : $"LEVEL {Number}";
    }
}

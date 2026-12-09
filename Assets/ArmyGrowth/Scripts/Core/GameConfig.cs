using UnityEngine;

namespace ArmyGrowth
{
    // ---------------------------------------------------------------------
    // Shared enums. Integer values are persisted in the save file, so only
    // ever append new members; never reorder or remove.
    // ---------------------------------------------------------------------
    public enum WeaponType { AssaultRifle = 0, Shotgun = 1, MachineGun = 2, RocketLauncher = 3, Laser = 4 }
    public enum EnemyType { Basic = 0, Fast = 1, Heavy = 2, Armoured = 3 }
    public enum Biome { MilitaryBase = 0, Desert = 1, City = 2, Snow = 3, Jungle = 4, Industrial = 5 }
    public enum BossType { Brute = 0, MechWalker = 1, SiegeTank = 2, Warlord = 3 }
    public enum GateOp { Add = 0, Subtract = 1, Multiply = 2, Divide = 3, Firepower = 4, Weapon = 5, WeaponLevel = 6, Speed = 7, Health = 8 }
    public enum FormationType { Blob = 0, Phalanx = 1, Wedge = 2, Line = 3 }
    public enum ObstacleType { Wall = 0, Saw = 1, Barrel = 2 }
    public enum UpgradeType { StartSoldiers = 0, Firepower = 1, FireRate = 2, Income = 3 }

    public struct WeaponStats
    {
        public string Name;
        public float Damage;          // damage per shot at weapon level 1
        public float FireRate;        // shots per soldier per second
        public float Range;           // metres
        public float ProjectileSpeed; // metres per second
        public int Pellets;           // >1 = spread weapon
        public float Spread;          // degrees
        public float SplashRadius;    // >0 = explosive
        public bool Beam;             // instant hit
        public int Pierce;            // beam: enemies hit per shot
        public float ArmourPierce;    // 0..1, how much enemy armour is ignored
        public int VisualCap;         // max visible projectiles per second (damage is merged above this)
        public int UnlockCost;        // shop price in coins
        public int GateFromLevel;     // first level where this weapon can appear on a gate
        public Color Color;
        public float TrailLength;
        public float TrailWidth;
    }

    public struct EnemyStats
    {
        public string Name;
        public float Hp;
        public float Speed;
        public int ContactKills;      // soldiers lost when this enemy reaches the army
        public float Scale;
        public float Armour;          // 0..1 damage reduction
        public float Coins;
        public bool Ranged;
        public float FireInterval;
        public Color Helmet, Body, Legs, Accent;
    }

    /// <summary>All gameplay tuning in one place so balance changes never touch system code.</summary>
    public static class GameConfig
    {
        public const string Version = "1.0.0";

        /// <summary>
        /// Master switch for advertising. Off: no rewarded or interstitial ads anywhere, no Remove Ads
        /// product, and revive is bought with coins. The ad code stays in the project, dormant, until
        /// the owner decides to turn it on.
        /// </summary>
        public static readonly bool AdsEnabled = false;

        /// <summary>Coins to revive once after a defeat when ads are off (scales with level, always below a win's pay).</summary>
        public static int ReviveCost(int level) => 15 + 4 * Mathf.Max(1, level);

        // World
        public const float RoadHalfWidth = 5f;
        public const float ArmySpeed = 7.5f;
        public const float AggroRange = 26f;

        // Army
        public const int StartSoldiers = 5;
        public const int MaxArmy = 9999;
        public const int MaxRenderedSoldiers = 320;
        public const float SoldierSpacing = 0.62f;

        // Progression
        public const int LevelCount = 50;
        public const int WeaponMaxLevel = 10;
        public const int UpgradeMaxLevel = 30;

        public static readonly Color SkinTone = new Color(0.98f, 0.80f, 0.66f);
        public static readonly Color GunColor = new Color(0.20f, 0.22f, 0.26f);

        static WeaponStats[] weapons;
        static EnemyStats[] enemies;

        public static WeaponStats Weapon(WeaponType t)
        {
            if (weapons == null) BuildTables();
            return weapons[(int)t];
        }

        public static EnemyStats Enemy(EnemyType t)
        {
            if (enemies == null) BuildTables();
            return enemies[(int)t];
        }

        public static int WeaponCount => 5;

        /// <summary>Damage multiplier for a weapon level (shop level + in-run gate bonuses).</summary>
        public static float WeaponLevelMultiplier(int level) => 1f + 0.18f * (Mathf.Max(1, level) - 1);

        public static int WeaponUpgradeCost(WeaponType t, int currentLevel) =>
            Mathf.RoundToInt((120 + 60 * (int)t) * Mathf.Pow(1.45f, Mathf.Max(1, currentLevel) - 1));

        public static int UpgradeCost(UpgradeType t, int level)
        {
            int baseCost = t == UpgradeType.StartSoldiers ? 60 : t == UpgradeType.Income ? 100 : 80;
            return Mathf.RoundToInt(baseCost * Mathf.Pow(1.32f, level));
        }

        /// <summary>Effect of a permanent upgrade at a given level (additive soldiers, or multiplier).</summary>
        public static float UpgradeValue(UpgradeType t, int level)
        {
            switch (t)
            {
                case UpgradeType.StartSoldiers: return level;               // +1 soldier per level
                case UpgradeType.Firepower: return 1f + 0.08f * level;      // +8% damage
                case UpgradeType.FireRate: return 1f + 0.06f * level;       // +6% fire rate
                case UpgradeType.Income: return 1f + 0.10f * level;         // +10% coins
                default: return 0f;
            }
        }

        /// <summary>Damage after armour: armour reduces damage, armour pierce ignores part of the armour.</summary>
        public static float ArmouredDamage(float damage, float armour, float armourPierce) =>
            damage * (1f - Mathf.Clamp01(armour) * (1f - Mathf.Clamp01(armourPierce)));

        public static string BossName(BossType t)
        {
            switch (t)
            {
                case BossType.MechWalker: return "Iron Strider";
                case BossType.SiegeTank: return "Siege Crusher";
                case BossType.Warlord: return "The Warlord";
                default: return "Bonecrusher";
            }
        }

        /// <summary>Boss armour (fraction of damage blocked before armour pierce).</summary>
        public static float BossArmour(BossType t) => t == BossType.SiegeTank ? 0.25f : t == BossType.Warlord ? 0.15f : 0f;

        /// <summary>Enemy health scales gently with level number.</summary>
        public static float EnemyHpMultiplier(int level) => 1f + 0.03f * (level - 1);

        static void BuildTables()
        {
            weapons = new WeaponStats[5];
            weapons[(int)WeaponType.AssaultRifle] = new WeaponStats
            {
                Name = "Assault Rifle", Damage = 1f, FireRate = 1.6f, Range = 22f, ProjectileSpeed = 45f,
                Pellets = 1, ArmourPierce = 0.2f, VisualCap = 40, UnlockCost = 0, GateFromLevel = 1,
                Color = new Color(1f, 0.82f, 0.3f), TrailLength = 0.9f, TrailWidth = 0.07f
            };
            weapons[(int)WeaponType.Shotgun] = new WeaponStats
            {
                Name = "Shotgun", Damage = 4f, FireRate = 0.6f, Range = 14f, ProjectileSpeed = 38f,
                Pellets = 5, Spread = 18f, ArmourPierce = 0.3f, VisualCap = 45, UnlockCost = 600, GateFromLevel = 3,
                Color = new Color(1f, 0.6f, 0.25f), TrailLength = 0.5f, TrailWidth = 0.06f
            };
            weapons[(int)WeaponType.MachineGun] = new WeaponStats
            {
                Name = "Machine Gun", Damage = 0.55f, FireRate = 4f, Range = 20f, ProjectileSpeed = 55f,
                Pellets = 1, ArmourPierce = 0.1f, VisualCap = 60, UnlockCost = 1500, GateFromLevel = 6,
                Color = new Color(1f, 0.95f, 0.55f), TrailLength = 1.1f, TrailWidth = 0.05f
            };
            weapons[(int)WeaponType.RocketLauncher] = new WeaponStats
            {
                Name = "Rocket Launcher", Damage = 4f, FireRate = 0.35f, Range = 26f, ProjectileSpeed = 22f,
                Pellets = 1, SplashRadius = 2.6f, ArmourPierce = 1f, VisualCap = 12, UnlockCost = 3000, GateFromLevel = 10,
                Color = new Color(1f, 0.45f, 0.2f), TrailLength = 0.7f, TrailWidth = 0.18f
            };
            weapons[(int)WeaponType.Laser] = new WeaponStats
            {
                Name = "Laser", Damage = 2.2f, FireRate = 0.9f, Range = 24f, ProjectileSpeed = 0f,
                Pellets = 1, Beam = true, Pierce = 4, ArmourPierce = 0.8f, VisualCap = 18, UnlockCost = 6000, GateFromLevel = 18,
                Color = new Color(0.35f, 0.95f, 1f), TrailLength = 0f, TrailWidth = 0.12f
            };

            var enemyHelmet = new Color(0.86f, 0.16f, 0.18f);
            var enemyBody = new Color(0.93f, 0.78f, 0.74f);
            var enemyLegs = new Color(0.78f, 0.12f, 0.14f);
            enemies = new EnemyStats[4];
            enemies[(int)EnemyType.Basic] = new EnemyStats
            {
                Name = "Grunt", Hp = 2f, Speed = 3.2f, ContactKills = 1, Scale = 1f, Coins = 1f,
                Helmet = enemyHelmet, Body = enemyBody, Legs = enemyLegs, Accent = enemyHelmet
            };
            enemies[(int)EnemyType.Fast] = new EnemyStats
            {
                Name = "Runner", Hp = 1.2f, Speed = 6.5f, ContactKills = 1, Scale = 0.85f, Coins = 1f,
                Helmet = new Color(1f, 0.45f, 0.2f), Body = enemyBody, Legs = new Color(0.9f, 0.35f, 0.15f), Accent = Color.white
            };
            enemies[(int)EnemyType.Heavy] = new EnemyStats
            {
                Name = "Heavy", Hp = 9f, Speed = 2.2f, ContactKills = 3, Scale = 1.45f, Coins = 3f,
                Ranged = true, FireInterval = 2.5f,
                Helmet = new Color(0.55f, 0.08f, 0.1f), Body = new Color(0.45f, 0.42f, 0.42f), Legs = new Color(0.35f, 0.08f, 0.1f),
                Accent = new Color(0.3f, 0.3f, 0.32f)
            };
            enemies[(int)EnemyType.Armoured] = new EnemyStats
            {
                Name = "Armoured", Hp = 6f, Speed = 2.6f, ContactKills = 2, Scale = 1.15f, Armour = 0.6f, Coins = 2f,
                Helmet = new Color(0.4f, 0.42f, 0.46f), Body = new Color(0.62f, 0.15f, 0.17f), Legs = new Color(0.3f, 0.32f, 0.36f),
                Accent = new Color(0.7f, 0.72f, 0.76f)
            };
        }
    }
}

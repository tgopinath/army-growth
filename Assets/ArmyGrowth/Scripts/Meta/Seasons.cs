using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>Rule twists a season puts on its ten levels.</summary>
    public enum SeasonMod { Horde = 0, Ironclad = 1, Blitz = 2, Fortified = 3, Bounty = 4, Barrage = 5, Overdrive = 6, Whiteout = 7 }

    /// <summary>
    /// One month's theme: a look built from an existing biome (its props and track) re-coloured,
    /// a featured weapon that shows up on gates, two rule twists and two bosses.
    /// </summary>
    public sealed class SeasonTheme
    {
        public string Name;
        public string Blurb;
        public Biome Biome;
        public Color Accent;
        public Color Sky, Fog, Ground, Road, Rail, Light, Ambient;
        /// <summary>Roadside props are pulled toward this colour by <see cref="PropTintAmount"/>.</summary>
        public Color PropTint;
        public float PropTintAmount;
        /// <summary>Fog distance multiplier (below 1 = closer fog).</summary>
        public float FogScale = 1f;
        public WeaponType Featured;
        public SeasonMod ModA, ModB;
        public BossType MidBoss, FinalBoss;
        public string MidBossName, FinalBossName;
        /// <summary>Existing coin skin given at tier 10 (coins instead if already owned).</summary>
        public int LinkedSkin;
        /// <summary>Season recolour skin colours (helmet, body, legs).</summary>
        public Color SkinHelmet, SkinBody, SkinLegs;
    }

    public enum SeasonRewardKind { Coins = 0, Skin = 1, SeasonSkin = 2, Badge = 3 }

    public struct SeasonReward
    {
        public SeasonRewardKind Kind;
        public int Coins;
        /// <summary>Skin index for Skin / SeasonSkin rewards.</summary>
        public int Skin;
    }

    /// <summary>What a claim actually paid out (a skin you already own turns into coins).</summary>
    public struct SeasonGrant
    {
        public bool Ok;
        public int Coins;
        public int Skin;      // -1 if no skin was unlocked
        public bool Badge;
        public string Text;
    }

    public enum MissionKind { PlayLevels = 0, WinLevels = 1, WinSeasonOps = 2, DefeatEnemies = 3, PassGates = 4, DefeatBosses = 5, EarnStars = 6, EarnCoins = 7, ThreeStarWins = 8, ReachArmy = 9 }

    public struct MissionDef
    {
        public MissionKind Kind;
        public int Target;
        public int Xp;
        public string Text => Seasons.MissionText(Kind, Target);
    }

    /// <summary>Season XP and missions earned by one finished attempt.</summary>
    public struct SeasonGain
    {
        public int Xp;
        public int TierBefore, TierAfter;
        public int MissionsCompleted;
        public int MissionXp;
    }

    /// <summary>One month's pass progress. Serialized inside the profile.</summary>
    [Serializable]
    public sealed class SeasonState
    {
        /// <summary>"yyyy-MM" of the season, "" when empty.</summary>
        public string id = "";
        public int xp;
        public bool[] claimed = new bool[0];
        /// <summary>Best stars per season level (0 = not won yet).</summary>
        public int[] opStars = new int[0];
        public int plays;

        public bool Empty => string.IsNullOrEmpty(id);
    }

    [Serializable]
    public sealed class SeasonMissions
    {
        public string dayKey = "";
        public int[] daily = new int[0];
        public bool[] dailyDone = new bool[0];
        public string weekKey = "";
        public int[] weekly = new int[0];
        public bool[] weeklyDone = new bool[0];
    }

    /// <summary>A finished season in the player's record.</summary>
    [Serializable]
    public sealed class SeasonRecord
    {
        public string id = "";
        public int tier;
        public int xp;
        public int opsWon;
        public bool badge;
    }

    /// <summary>
    /// Free, offline monthly seasons. The season is the local calendar month, so it is the same for
    /// every player and needs no server: the month picks one of twelve themes and seeds ten season
    /// levels from the campaign generator. Season XP from any play fills a 30-tier free pass; daily
    /// and weekly missions (also picked from the date) add XP. When the month changes the pass resets,
    /// the finished season goes into the record, and its unclaimed rewards stay claimable for three days.
    /// A device clock moved backwards never resets or re-opens anything.
    /// </summary>
    public static class Seasons
    {
        public const int Tiers = 30;
        public const int OpCount = 10;
        public const int ClaimDays = 3;
        public const int DailyCount = 3;
        public const int WeeklyCount = 3;
        public const int HistoryLimit = 24;

        /// <summary>Time source (AutoPilot can shift it to preview other months).</summary>
        public static Func<DateTime> Clock = () => DateTime.Now;

        static Color C(float r, float g, float b) => new Color(r, g, b);

        // ------------------------------------------------------------------ themes (one per calendar month)

        public static readonly SeasonTheme[] Themes =
        {
            new SeasonTheme // January
            {
                Name = "Snow Ridge", Blurb = "Hold the high passes through the deep freeze.", Biome = Biome.Snow,
                Accent = C(0.3f, 0.62f, 0.92f), Sky = C(0.78f, 0.9f, 1f), Fog = C(0.86f, 0.93f, 1f), Ground = C(0.96f, 0.98f, 1f),
                Road = C(0.66f, 0.74f, 0.86f), Rail = C(0.2f, 0.45f, 0.85f), Light = C(0.72f, 0.76f, 0.84f), Ambient = C(0.72f, 0.8f, 0.92f),
                PropTint = C(0.75f, 0.88f, 1f), PropTintAmount = 0.2f, FogScale = 0.85f,
                Featured = WeaponType.Laser, ModA = SeasonMod.Whiteout, ModB = SeasonMod.Ironclad,
                MidBoss = BossType.MechWalker, MidBossName = "Frost Strider", FinalBoss = BossType.SiegeTank, FinalBossName = "Glacier Crusher",
                LinkedSkin = 3, SkinHelmet = C(0.55f, 0.8f, 1f), SkinBody = C(0.92f, 0.96f, 1f), SkinLegs = C(0.3f, 0.5f, 0.75f)
            },
            new SeasonTheme // February
            {
                Name = "Ember Forge", Blurb = "Fight through the foundries while the furnaces roar.", Biome = Biome.Industrial,
                Accent = C(0.92f, 0.42f, 0.15f), Sky = C(0.95f, 0.66f, 0.45f), Fog = C(0.88f, 0.6f, 0.45f), Ground = C(0.52f, 0.44f, 0.4f),
                Road = C(0.36f, 0.32f, 0.32f), Rail = C(1f, 0.5f, 0.12f), Light = C(0.85f, 0.66f, 0.5f), Ambient = C(0.7f, 0.56f, 0.48f),
                PropTint = C(1f, 0.6f, 0.35f), PropTintAmount = 0.25f, FogScale = 0.9f,
                Featured = WeaponType.RocketLauncher, ModA = SeasonMod.Fortified, ModB = SeasonMod.Barrage,
                MidBoss = BossType.Brute, MidBossName = "Forge Brute", FinalBoss = BossType.SiegeTank, FinalBossName = "Molten Crusher",
                LinkedSkin = 4, SkinHelmet = C(0.95f, 0.45f, 0.12f), SkinBody = C(0.3f, 0.26f, 0.26f), SkinLegs = C(0.55f, 0.2f, 0.1f)
            },
            new SeasonTheme // March
            {
                Name = "Spring Offensive", Blurb = "The thaw is here. Push the front line forward.", Biome = Biome.MilitaryBase,
                Accent = C(0.3f, 0.72f, 0.36f), Sky = C(0.68f, 0.88f, 0.96f), Fog = C(0.74f, 0.9f, 0.92f), Ground = C(0.5f, 0.76f, 0.38f),
                Road = C(0.78f, 0.8f, 0.76f), Rail = C(0.25f, 0.65f, 0.35f), Light = C(0.8f, 0.78f, 0.66f), Ambient = C(0.64f, 0.74f, 0.7f),
                PropTint = C(0.55f, 0.9f, 0.5f), PropTintAmount = 0.15f, FogScale = 1.05f,
                Featured = WeaponType.Shotgun, ModA = SeasonMod.Horde, ModB = SeasonMod.Overdrive,
                MidBoss = BossType.Brute, MidBossName = "Drill Brute", FinalBoss = BossType.MechWalker, FinalBossName = "Bloom Strider",
                LinkedSkin = 1, SkinHelmet = C(0.4f, 0.78f, 0.35f), SkinBody = C(0.9f, 0.95f, 0.82f), SkinLegs = C(0.3f, 0.5f, 0.28f)
            },
            new SeasonTheme // April
            {
                Name = "Desert Storm", Blurb = "A sandstorm rolls over the dunes. Keep moving.", Biome = Biome.Desert,
                Accent = C(0.88f, 0.6f, 0.2f), Sky = C(0.96f, 0.76f, 0.5f), Fog = C(0.92f, 0.74f, 0.5f), Ground = C(0.92f, 0.72f, 0.46f),
                Road = C(0.74f, 0.6f, 0.44f), Rail = C(0.8f, 0.4f, 0.15f), Light = C(0.86f, 0.74f, 0.58f), Ambient = C(0.72f, 0.64f, 0.54f),
                PropTint = C(0.95f, 0.75f, 0.5f), PropTintAmount = 0.25f, FogScale = 0.7f,
                Featured = WeaponType.MachineGun, ModA = SeasonMod.Whiteout, ModB = SeasonMod.Blitz,
                MidBoss = BossType.MechWalker, MidBossName = "Dune Strider", FinalBoss = BossType.Brute, FinalBossName = "Sandstorm Brute",
                LinkedSkin = 2, SkinHelmet = C(0.9f, 0.62f, 0.25f), SkinBody = C(0.96f, 0.88f, 0.7f), SkinLegs = C(0.6f, 0.42f, 0.22f)
            },
            new SeasonTheme // May
            {
                Name = "Emerald Canopy", Blurb = "Deep jungle, dense cover and enemies everywhere.", Biome = Biome.Jungle,
                Accent = C(0.15f, 0.66f, 0.45f), Sky = C(0.6f, 0.9f, 0.78f), Fog = C(0.56f, 0.82f, 0.68f), Ground = C(0.26f, 0.62f, 0.3f),
                Road = C(0.6f, 0.5f, 0.34f), Rail = C(0.2f, 0.5f, 0.3f), Light = C(0.74f, 0.8f, 0.62f), Ambient = C(0.52f, 0.72f, 0.58f),
                PropTint = C(0.3f, 0.85f, 0.5f), PropTintAmount = 0.15f, FogScale = 0.95f,
                Featured = WeaponType.Shotgun, ModA = SeasonMod.Horde, ModB = SeasonMod.Bounty,
                MidBoss = BossType.Brute, MidBossName = "Vine Brute", FinalBoss = BossType.MechWalker, FinalBossName = "Canopy Strider",
                LinkedSkin = 1, SkinHelmet = C(0.15f, 0.7f, 0.45f), SkinBody = C(0.7f, 0.85f, 0.6f), SkinLegs = C(0.18f, 0.4f, 0.26f)
            },
            new SeasonTheme // June
            {
                Name = "Monsoon Front", Blurb = "Rain, mud and low cloud. Watch the road ahead.", Biome = Biome.Jungle,
                Accent = C(0.2f, 0.55f, 0.62f), Sky = C(0.5f, 0.6f, 0.64f), Fog = C(0.52f, 0.62f, 0.64f), Ground = C(0.24f, 0.46f, 0.34f),
                Road = C(0.42f, 0.4f, 0.36f), Rail = C(0.25f, 0.55f, 0.65f), Light = C(0.6f, 0.64f, 0.66f), Ambient = C(0.5f, 0.58f, 0.6f),
                PropTint = C(0.4f, 0.55f, 0.6f), PropTintAmount = 0.3f, FogScale = 0.6f,
                Featured = WeaponType.Laser, ModA = SeasonMod.Whiteout, ModB = SeasonMod.Blitz,
                MidBoss = BossType.SiegeTank, MidBossName = "Mudslide Tank", FinalBoss = BossType.Warlord, FinalBossName = "Monsoon Warlord",
                LinkedSkin = 4, SkinHelmet = C(0.25f, 0.6f, 0.7f), SkinBody = C(0.4f, 0.48f, 0.5f), SkinLegs = C(0.2f, 0.3f, 0.34f)
            },
            new SeasonTheme // July
            {
                Name = "Neon Nights", Blurb = "The city never sleeps, and neither do its gangs.", Biome = Biome.City,
                Accent = C(0.85f, 0.3f, 0.85f), Sky = C(0.22f, 0.2f, 0.42f), Fog = C(0.3f, 0.24f, 0.46f), Ground = C(0.36f, 0.36f, 0.46f),
                Road = C(0.26f, 0.26f, 0.34f), Rail = C(0.95f, 0.3f, 0.9f), Light = C(0.7f, 0.62f, 0.85f), Ambient = C(0.55f, 0.5f, 0.75f),
                PropTint = C(0.8f, 0.5f, 1f), PropTintAmount = 0.3f, FogScale = 0.9f,
                Featured = WeaponType.Laser, ModA = SeasonMod.Overdrive, ModB = SeasonMod.Bounty,
                MidBoss = BossType.MechWalker, MidBossName = "Neon Strider", FinalBoss = BossType.SiegeTank, FinalBossName = "Gridlock Crusher",
                LinkedSkin = 4, SkinHelmet = C(0.95f, 0.3f, 0.9f), SkinBody = C(0.2f, 0.18f, 0.32f), SkinLegs = C(0.3f, 0.8f, 0.95f)
            },
            new SeasonTheme // August
            {
                Name = "Sunscorch Canyon", Blurb = "Red rock walls and nowhere to hide from the heat.", Biome = Biome.Desert,
                Accent = C(0.86f, 0.32f, 0.22f), Sky = C(0.98f, 0.7f, 0.52f), Fog = C(0.95f, 0.66f, 0.5f), Ground = C(0.84f, 0.5f, 0.34f),
                Road = C(0.7f, 0.5f, 0.4f), Rail = C(0.75f, 0.25f, 0.15f), Light = C(0.9f, 0.72f, 0.56f), Ambient = C(0.72f, 0.56f, 0.5f),
                PropTint = C(0.85f, 0.42f, 0.28f), PropTintAmount = 0.35f, FogScale = 1f,
                Featured = WeaponType.RocketLauncher, ModA = SeasonMod.Fortified, ModB = SeasonMod.Ironclad,
                MidBoss = BossType.SiegeTank, MidBossName = "Canyon Tank", FinalBoss = BossType.Warlord, FinalBossName = "Canyon Warlord",
                LinkedSkin = 2, SkinHelmet = C(0.85f, 0.3f, 0.2f), SkinBody = C(0.95f, 0.78f, 0.62f), SkinLegs = C(0.5f, 0.24f, 0.16f)
            },
            new SeasonTheme // September
            {
                Name = "Steel Harvest", Blurb = "Take the rail yards before the convoys roll out.", Biome = Biome.Industrial,
                Accent = C(0.95f, 0.68f, 0.12f), Sky = C(0.84f, 0.8f, 0.66f), Fog = C(0.8f, 0.76f, 0.64f), Ground = C(0.54f, 0.52f, 0.46f),
                Road = C(0.38f, 0.37f, 0.36f), Rail = C(1f, 0.72f, 0.1f), Light = C(0.8f, 0.72f, 0.56f), Ambient = C(0.64f, 0.62f, 0.56f),
                PropTint = C(1f, 0.82f, 0.4f), PropTintAmount = 0.15f, FogScale = 1f,
                Featured = WeaponType.MachineGun, ModA = SeasonMod.Barrage, ModB = SeasonMod.Horde,
                MidBoss = BossType.Brute, MidBossName = "Rail Brute", FinalBoss = BossType.MechWalker, FinalBossName = "Harvest Strider",
                LinkedSkin = 5, SkinHelmet = C(0.98f, 0.72f, 0.12f), SkinBody = C(0.34f, 0.34f, 0.36f), SkinLegs = C(0.2f, 0.2f, 0.22f)
            },
            new SeasonTheme // October
            {
                Name = "Harvest Moon", Blurb = "Night raids under a huge orange moon.", Biome = Biome.MilitaryBase,
                Accent = C(0.62f, 0.38f, 0.85f), Sky = C(0.46f, 0.36f, 0.6f), Fog = C(0.52f, 0.42f, 0.6f), Ground = C(0.38f, 0.48f, 0.34f),
                Road = C(0.6f, 0.58f, 0.64f), Rail = C(1f, 0.55f, 0.2f), Light = C(0.78f, 0.64f, 0.6f), Ambient = C(0.58f, 0.52f, 0.7f),
                PropTint = C(0.7f, 0.5f, 0.85f), PropTintAmount = 0.25f, FogScale = 0.85f,
                Featured = WeaponType.RocketLauncher, ModA = SeasonMod.Blitz, ModB = SeasonMod.Bounty,
                MidBoss = BossType.MechWalker, MidBossName = "Moon Strider", FinalBoss = BossType.Brute, FinalBossName = "Harvest Brute",
                LinkedSkin = 4, SkinHelmet = C(1f, 0.55f, 0.2f), SkinBody = C(0.36f, 0.28f, 0.5f), SkinLegs = C(0.22f, 0.18f, 0.32f)
            },
            new SeasonTheme // November
            {
                Name = "Festival of Lights", Blurb = "Lanterns line every street. Light the way home.", Biome = Biome.City,
                Accent = C(0.96f, 0.6f, 0.12f), Sky = C(0.3f, 0.22f, 0.4f), Fog = C(0.42f, 0.3f, 0.42f), Ground = C(0.5f, 0.42f, 0.4f),
                Road = C(0.34f, 0.3f, 0.32f), Rail = C(1f, 0.8f, 0.25f), Light = C(0.92f, 0.76f, 0.56f), Ambient = C(0.66f, 0.54f, 0.6f),
                PropTint = C(1f, 0.75f, 0.35f), PropTintAmount = 0.3f, FogScale = 0.95f,
                Featured = WeaponType.MachineGun, ModA = SeasonMod.Bounty, ModB = SeasonMod.Overdrive,
                MidBoss = BossType.Brute, MidBossName = "Lantern Brute", FinalBoss = BossType.SiegeTank, FinalBossName = "Firework Crusher",
                LinkedSkin = 5, SkinHelmet = C(1f, 0.75f, 0.2f), SkinBody = C(0.85f, 0.25f, 0.3f), SkinLegs = C(0.45f, 0.12f, 0.2f)
            },
            new SeasonTheme // December
            {
                Name = "Winter Siege", Blurb = "Long nights and northern lights. Break the siege.", Biome = Biome.Snow,
                Accent = C(0.25f, 0.75f, 0.7f), Sky = C(0.24f, 0.36f, 0.5f), Fog = C(0.4f, 0.55f, 0.62f), Ground = C(0.82f, 0.88f, 0.94f),
                Road = C(0.52f, 0.6f, 0.7f), Rail = C(0.3f, 0.85f, 0.75f), Light = C(0.66f, 0.72f, 0.8f), Ambient = C(0.6f, 0.7f, 0.82f),
                PropTint = C(0.5f, 0.85f, 0.85f), PropTintAmount = 0.2f, FogScale = 0.8f,
                Featured = WeaponType.RocketLauncher, ModA = SeasonMod.Ironclad, ModB = SeasonMod.Fortified,
                MidBoss = BossType.SiegeTank, MidBossName = "Snowplough Tank", FinalBoss = BossType.Warlord, FinalBossName = "Winter Warlord",
                LinkedSkin = 3, SkinHelmet = C(0.3f, 0.85f, 0.78f), SkinBody = C(0.9f, 0.95f, 1f), SkinLegs = C(0.2f, 0.36f, 0.5f)
            },
        };

        public static string ModName(SeasonMod m)
        {
            switch (m)
            {
                case SeasonMod.Horde: return "Horde";
                case SeasonMod.Ironclad: return "Ironclad";
                case SeasonMod.Blitz: return "Blitz";
                case SeasonMod.Fortified: return "Fortified";
                case SeasonMod.Bounty: return "Bounty";
                case SeasonMod.Barrage: return "Barrage";
                case SeasonMod.Overdrive: return "Overdrive";
                default: return "Whiteout";
            }
        }

        public static string ModText(SeasonMod m)
        {
            switch (m)
            {
                case SeasonMod.Horde: return "30% more enemies, 50% more stranded soldiers";
                case SeasonMod.Ironclad: return "Armoured troops in every wave";
                case SeasonMod.Blitz: return "Runners lead every wave, speed gates appear";
                case SeasonMod.Fortified: return "Tougher walls, shield gates appear";
                case SeasonMod.Bounty: return "+50% coins from season levels";
                case SeasonMod.Barrage: return "Explosive barrels guard every wave";
                case SeasonMod.Overdrive: return "Every +/− gate hits 25% harder";
                default: return "Low visibility: the fog closes in";
            }
        }

        // ------------------------------------------------------------------ calendar

        /// <summary>Season id for a date: "yyyy-MM" of the local calendar month. Ids sort chronologically.</summary>
        public static string Id(DateTime t) => t.ToString("yyyy-MM", CultureInfo.InvariantCulture);

        public static bool TryParse(string id, out int year, out int month)
        {
            year = month = 0;
            if (string.IsNullOrEmpty(id) || id.Length != 7 || id[4] != '-') return false;
            return int.TryParse(id.Substring(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out year)
                && int.TryParse(id.Substring(5, 2), NumberStyles.None, CultureInfo.InvariantCulture, out month)
                && month >= 1 && month <= 12;
        }

        public static DateTime Start(string id) => TryParse(id, out int y, out int m) ? new DateTime(y, m, 1) : DateTime.MinValue;
        public static DateTime End(string id) => Start(id).AddMonths(1);
        /// <summary>Unclaimed rewards of a finished season can be claimed until this moment.</summary>
        public static DateTime ClaimDeadline(string id) => End(id).AddDays(ClaimDays);

        /// <summary>Months since year 0: used as the level seed salt.</summary>
        public static int Index(string id) => TryParse(id, out int y, out int m) ? y * 12 + (m - 1) : 0;

        public static SeasonTheme ThemeFor(string id) => Themes[TryParse(id, out _, out int m) ? m - 1 : 0];
        public static int ThemeIndex(string id) => TryParse(id, out _, out int m) ? m - 1 : 0;

        public static string MonthLabel(string id)
        {
            var s = Start(id);
            return s == DateTime.MinValue ? "" : s.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        }

        public static string DayKey(DateTime t) => t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>Weeks start on Monday; the key is that Monday's date.</summary>
        public static DateTime WeekStart(DateTime t)
        {
            int back = ((int)t.DayOfWeek + 6) % 7;
            return t.Date.AddDays(-back);
        }

        public static string WeekKey(DateTime t) => DayKey(WeekStart(t));

        public static TimeSpan UntilSeasonEnd(DateTime now, string id) => End(id) - now;
        public static TimeSpan UntilNextDay(DateTime now) => now.Date.AddDays(1) - now;
        public static TimeSpan UntilNextWeek(DateTime now) => WeekStart(now).AddDays(7) - now;

        public static string FormatSpan(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            if (t.TotalDays >= 1) return $"{(int)t.TotalDays}d {t.Hours:00}h {t.Minutes:00}m";
            return $"{t.Hours:00}:{t.Minutes:00}:{t.Seconds:00}";
        }

        // ------------------------------------------------------------------ XP and tiers

        /// <summary>XP needed to go from tier t-1 to tier t (t = 1..30).</summary>
        public static int XpForTier(int t) => 200 + 20 * (Mathf.Clamp(t, 1, Tiers) - 1);

        /// <summary>Total XP to reach tier t (0 for tier 0).</summary>
        public static int XpToReach(int t)
        {
            t = Mathf.Clamp(t, 0, Tiers);
            return 200 * t + 10 * t * (t - 1);
        }

        public static int TierFor(int xp)
        {
            int t = 0;
            while (t < Tiers && xp >= XpToReach(t + 1)) t++;
            return t;
        }

        /// <summary>0..1 progress inside the current tier (1 when the pass is complete).</summary>
        public static float TierProgress(int xp)
        {
            int t = TierFor(xp);
            if (t >= Tiers) return 1f;
            return (xp - XpToReach(t)) / (float)XpForTier(t + 1);
        }

        /// <summary>Season XP for a finished attempt.</summary>
        public static int XpFor(LevelResult r)
        {
            if (r.SeasonLevel > 0) return r.Won ? 120 + 20 * r.Stars : 30;
            return r.Won ? 50 + 10 * r.Stars + (r.BossLevel ? 30 : 0) : 15;
        }

        // ------------------------------------------------------------------ rewards

        /// <summary>First index of the twelve season recolour skins in <see cref="Progression.Skins"/>.</summary>
        public static int SeasonSkinStart => Progression.Skins.Length - Themes.Length;
        public static int SeasonSkinFor(string id) => SeasonSkinStart + ThemeIndex(id);

        public static SeasonReward RewardFor(string id, int tier)
        {
            var theme = ThemeFor(id);
            if (tier >= Tiers) return new SeasonReward { Kind = SeasonRewardKind.Badge, Coins = 1500, Skin = -1 };
            if (tier == 20) return new SeasonReward { Kind = SeasonRewardKind.SeasonSkin, Skin = SeasonSkinFor(id), Coins = 600 };
            if (tier == 10) return new SeasonReward { Kind = SeasonRewardKind.Skin, Skin = theme.LinkedSkin, Coins = Mathf.Max(300, Progression.Skins[theme.LinkedSkin].Cost / 2) };
            int coins = 100 + 10 * tier;
            if (tier % 5 == 0) coins *= 2;
            return new SeasonReward { Kind = SeasonRewardKind.Coins, Coins = coins, Skin = -1 };
        }

        public static string RewardText(SeasonReward r, string id)
        {
            switch (r.Kind)
            {
                case SeasonRewardKind.Badge: return $"{ThemeFor(id).Name} badge + {UIKit.FormatNumber(r.Coins)} coins";
                case SeasonRewardKind.SeasonSkin:
                case SeasonRewardKind.Skin: return $"{Progression.Skins[r.Skin].Name} skin";
                default: return $"{UIKit.FormatNumber(r.Coins)} coins";
            }
        }

        // ------------------------------------------------------------------ state

        public static void Ensure(PlayerProfile p)
        {
            if (p.season == null) p.season = new SeasonState();
            if (p.prevSeason == null) p.prevSeason = new SeasonState();
            if (p.missions == null) p.missions = new SeasonMissions();
            if (p.seasonHistory == null) p.seasonHistory = new SeasonRecord[0];
            Size(p.season);
            Size(p.prevSeason);
            var m = p.missions;
            if (m.dayKey == null) m.dayKey = "";
            if (m.weekKey == null) m.weekKey = "";
            Fit(ref m.daily, DailyCount);
            Fit(ref m.dailyDone, DailyCount);
            Fit(ref m.weekly, WeeklyCount);
            Fit(ref m.weeklyDone, WeeklyCount);
        }

        static void Size(SeasonState s)
        {
            if (s.id == null) s.id = "";
            Fit(ref s.claimed, Tiers);
            Fit(ref s.opStars, OpCount);
            s.xp = Mathf.Max(0, s.xp);
        }

        static void Fit<T>(ref T[] a, int n)
        {
            if (a == null) a = new T[n];
            else if (a.Length != n) Array.Resize(ref a, n);
        }

        static SeasonState Fresh(string id)
        {
            var s = new SeasonState { id = id };
            Size(s);
            return s;
        }

        /// <summary>
        /// Brings the profile up to date with the clock: starts the current season, rolls a finished one
        /// into the record and the claim window, expires the window, and refreshes missions.
        /// Moving the clock backwards changes nothing.
        /// </summary>
        public static void Refresh(PlayerProfile p, DateTime now)
        {
            Ensure(p);
            string cur = Id(now);
            if (p.season.Empty) p.season = Fresh(cur);
            else if (string.CompareOrdinal(cur, p.season.id) > 0)
            {
                Archive(p, p.season);
                p.prevSeason = p.season;
                p.season = Fresh(cur);
            }
            if (!p.prevSeason.Empty && now >= ClaimDeadline(p.prevSeason.id)) p.prevSeason = Fresh("");

            var m = p.missions;
            string day = DayKey(now);
            if (string.CompareOrdinal(day, m.dayKey) > 0)
            {
                m.dayKey = day;
                m.daily = new int[DailyCount];
                m.dailyDone = new bool[DailyCount];
            }
            string week = WeekKey(now);
            if (string.CompareOrdinal(week, m.weekKey) > 0)
            {
                m.weekKey = week;
                m.weekly = new int[WeeklyCount];
                m.weeklyDone = new bool[WeeklyCount];
            }
        }

        /// <summary>The live season (after <see cref="Refresh"/>).</summary>
        public static SeasonState Current(PlayerProfile p, DateTime now)
        {
            Refresh(p, now);
            return p.season;
        }

        static void Archive(PlayerProfile p, SeasonState s)
        {
            if (s.Empty) return;
            var rec = Record(p, s.id);
            if (rec == null)
            {
                rec = new SeasonRecord { id = s.id };
                var list = new List<SeasonRecord>(p.seasonHistory);
                list.Insert(0, rec);
                list.Sort((a, b) => string.CompareOrdinal(b.id, a.id));
                if (list.Count > HistoryLimit) list.RemoveRange(HistoryLimit, list.Count - HistoryLimit);
                p.seasonHistory = list.ToArray();
            }
            rec.xp = s.xp;
            rec.tier = TierFor(s.xp);
            rec.opsWon = OpsWon(s);
            rec.badge = s.claimed.Length >= Tiers && s.claimed[Tiers - 1];
        }

        public static SeasonRecord Record(PlayerProfile p, string id)
        {
            if (p.seasonHistory == null) return null;
            foreach (var r in p.seasonHistory) if (r != null && r.id == id) return r;
            return null;
        }

        public static int OpsWon(SeasonState s)
        {
            int n = 0;
            if (s.opStars != null) foreach (var v in s.opStars) if (v > 0) n++;
            return n;
        }

        public static int Tier(SeasonState s) => TierFor(s.xp);

        public static bool CanClaim(SeasonState s, int tier) =>
            !s.Empty && tier >= 1 && tier <= Tiers && tier <= Tier(s) && !s.claimed[tier - 1];

        public static int ClaimableCount(SeasonState s)
        {
            if (s == null || s.Empty || s.claimed == null || s.claimed.Length < Tiers) return 0;
            int n = 0, top = Tier(s);
            for (int t = 1; t <= top; t++) if (!s.claimed[t - 1]) n++;
            return n;
        }

        /// <summary>Rewards waiting in the current season plus the previous one's claim window.</summary>
        public static int ClaimableCount(PlayerProfile p, DateTime now)
        {
            Refresh(p, now);
            return ClaimableCount(p.season) + ClaimableCount(p.prevSeason);
        }

        /// <summary>Claims one tier of the current (<paramref name="previous"/> false) or the previous season.</summary>
        public static SeasonGrant Claim(PlayerProfile p, bool previous, int tier, DateTime now)
        {
            Refresh(p, now);
            var s = previous ? p.prevSeason : p.season;
            if (!CanClaim(s, tier)) return new SeasonGrant { Skin = -1 };
            s.claimed[tier - 1] = true;
            var grant = Grant(p, RewardFor(s.id, tier), s.id);
            if (previous) Archive(p, s);
            return grant;
        }

        /// <summary>Claims every reached tier. Returns the combined grant (coins summed).</summary>
        public static SeasonGrant ClaimAll(PlayerProfile p, bool previous, DateTime now, List<SeasonGrant> each = null)
        {
            Refresh(p, now);
            var s = previous ? p.prevSeason : p.season;
            var total = new SeasonGrant { Skin = -1 };
            int top = Tier(s);
            for (int t = 1; t <= top; t++)
            {
                var g = Claim(p, previous, t, now);
                if (!g.Ok) continue;
                each?.Add(g);
                total.Ok = true;
                total.Coins += g.Coins;
                if (g.Skin >= 0) total.Skin = g.Skin;
                total.Badge |= g.Badge;
            }
            return total;
        }

        static SeasonGrant Grant(PlayerProfile p, SeasonReward r, string id)
        {
            p.EnsureSize(LevelCatalog.Count);
            var g = new SeasonGrant { Ok = true, Skin = -1 };
            switch (r.Kind)
            {
                case SeasonRewardKind.Skin:
                case SeasonRewardKind.SeasonSkin:
                    if (r.Skin >= 0 && r.Skin < p.skinsOwned.Length && !p.skinsOwned[r.Skin])
                    {
                        p.skinsOwned[r.Skin] = true;
                        g.Skin = r.Skin;
                        g.Text = $"{Progression.Skins[r.Skin].Name} skin unlocked!";
                    }
                    else
                    {
                        g.Coins = r.Coins;
                        g.Text = $"Skin already owned: +{UIKit.FormatNumber(r.Coins)} coins";
                    }
                    break;
                case SeasonRewardKind.Badge:
                    g.Badge = true;
                    g.Coins = r.Coins;
                    g.Text = $"{ThemeFor(id).Name} badge earned! +{UIKit.FormatNumber(r.Coins)} coins";
                    break;
                default:
                    g.Coins = r.Coins;
                    g.Text = $"+{UIKit.FormatNumber(r.Coins)} coins";
                    break;
            }
            p.coins += g.Coins;
            p.coinsEarned += g.Coins;
            return g;
        }

        /// <summary>Gold badges earned across all finished and current seasons.</summary>
        public static int BadgeCount(PlayerProfile p)
        {
            Ensure(p);
            int n = 0;
            foreach (var r in p.seasonHistory) if (r != null && r.badge) n++;
            if (!p.season.Empty && p.season.claimed[Tiers - 1] && Record(p, p.season.id) == null) n++;
            return n;
        }

        // ------------------------------------------------------------------ missions

        static readonly MissionDef[] DailyPool =
        {
            new MissionDef { Kind = MissionKind.PlayLevels, Target = 3, Xp = 100 },
            new MissionDef { Kind = MissionKind.WinLevels, Target = 2, Xp = 100 },
            new MissionDef { Kind = MissionKind.WinSeasonOps, Target = 1, Xp = 150 },
            new MissionDef { Kind = MissionKind.DefeatEnemies, Target = 150, Xp = 100 },
            new MissionDef { Kind = MissionKind.PassGates, Target = 15, Xp = 100 },
            new MissionDef { Kind = MissionKind.EarnStars, Target = 5, Xp = 100 },
            new MissionDef { Kind = MissionKind.EarnCoins, Target = 500, Xp = 100 },
            new MissionDef { Kind = MissionKind.ThreeStarWins, Target = 1, Xp = 120 },
            new MissionDef { Kind = MissionKind.ReachArmy, Target = 60, Xp = 100 },
        };

        static readonly MissionDef[] WeeklyPool =
        {
            new MissionDef { Kind = MissionKind.WinLevels, Target = 12, Xp = 400 },
            new MissionDef { Kind = MissionKind.WinSeasonOps, Target = 4, Xp = 500 },
            new MissionDef { Kind = MissionKind.DefeatEnemies, Target = 2000, Xp = 400 },
            new MissionDef { Kind = MissionKind.PassGates, Target = 120, Xp = 400 },
            new MissionDef { Kind = MissionKind.DefeatBosses, Target = 2, Xp = 450 },
            new MissionDef { Kind = MissionKind.EarnStars, Target = 25, Xp = 400 },
            new MissionDef { Kind = MissionKind.EarnCoins, Target = 5000, Xp = 400 },
            new MissionDef { Kind = MissionKind.ThreeStarWins, Target = 6, Xp = 450 },
            new MissionDef { Kind = MissionKind.ReachArmy, Target = 150, Xp = 400 },
        };

        public static string MissionText(MissionKind k, int target)
        {
            string n = UIKit.FormatNumber(target);
            switch (k)
            {
                case MissionKind.PlayLevels: return $"Play {n} battles";
                case MissionKind.WinLevels: return $"Win {n} battles";
                case MissionKind.WinSeasonOps: return target == 1 ? "Win a season level" : $"Win {n} season levels";
                case MissionKind.DefeatEnemies: return $"Defeat {n} enemies";
                case MissionKind.PassGates: return $"Pass through {n} gates";
                case MissionKind.DefeatBosses: return target == 1 ? "Defeat a boss" : $"Defeat {n} bosses";
                case MissionKind.EarnStars: return $"Earn {n} stars";
                case MissionKind.EarnCoins: return $"Earn {n} coins from battles";
                case MissionKind.ThreeStarWins: return target == 1 ? "Win with 3 stars" : $"Win {n} battles with 3 stars";
                default: return $"Lead an army of {n}";
            }
        }

        /// <summary>FNV-1a: a stable hash (string.GetHashCode is not guaranteed across runtimes).</summary>
        static uint Hash(string s)
        {
            uint h = 2166136261;
            foreach (char c in s) { h ^= c; h *= 16777619; }
            return h;
        }

        /// <summary>Picks <paramref name="count"/> different missions from a pool for a date key (same for everyone).</summary>
        static MissionDef[] Pick(MissionDef[] pool, string key, int count)
        {
            var order = new List<int>();
            for (int i = 0; i < pool.Length; i++) order.Add(i);
            uint h = Hash(key);
            var result = new MissionDef[count];
            for (int i = 0; i < count; i++)
            {
                h = h * 1664525u + 1013904223u;
                int j = (int)((h >> 8) % (uint)order.Count);
                result[i] = pool[order[j]];
                order.RemoveAt(j);
            }
            return result;
        }

        public static MissionDef[] DailyMissions(DateTime day) => Pick(DailyPool, "d" + DayKey(day), DailyCount);
        public static MissionDef[] WeeklyMissions(DateTime day) => Pick(WeeklyPool, "w" + WeekKey(day), WeeklyCount);

        static int Amount(MissionKind k, LevelResult r)
        {
            switch (k)
            {
                case MissionKind.PlayLevels: return 1;
                case MissionKind.WinLevels: return r.Won ? 1 : 0;
                case MissionKind.WinSeasonOps: return r.Won && r.SeasonLevel > 0 ? 1 : 0;
                case MissionKind.DefeatEnemies: return Mathf.Max(0, r.Kills);
                case MissionKind.PassGates: return Mathf.Max(0, r.Gates);
                case MissionKind.DefeatBosses: return r.Won && r.BossLevel ? 1 : 0;
                case MissionKind.EarnStars: return r.Won ? r.Stars : 0;
                case MissionKind.EarnCoins: return Mathf.Max(0, r.Coins);
                case MissionKind.ThreeStarWins: return r.Won && r.Stars >= 3 ? 1 : 0;
                default: return Mathf.Max(0, r.PeakArmy);
            }
        }

        /// <summary>Adds progress to a mission set; completed missions add their XP once. Returns XP gained.</summary>
        static int Advance(MissionDef[] defs, int[] progress, bool[] done, LevelResult r, ref int completed)
        {
            int xp = 0;
            for (int i = 0; i < defs.Length; i++)
            {
                if (done[i]) continue;
                int a = Amount(defs[i].Kind, r);
                progress[i] = defs[i].Kind == MissionKind.ReachArmy ? Mathf.Max(progress[i], a) : progress[i] + a;
                if (progress[i] >= defs[i].Target)
                {
                    progress[i] = defs[i].Target;
                    done[i] = true;
                    xp += defs[i].Xp;
                    completed++;
                }
            }
            return xp;
        }

        // ------------------------------------------------------------------ results

        /// <summary>
        /// Records a finished attempt (campaign or season level) into the season: XP, mission progress
        /// and season-level stars. Call once per recorded result, after <see cref="PlayerProfile.Apply"/>.
        /// </summary>
        public static SeasonGain RecordResult(PlayerProfile p, ref LevelResult r, DateTime now)
        {
            Refresh(p, now);
            var s = p.season;
            var gain = new SeasonGain { TierBefore = Tier(s) };
            gain.Xp = XpFor(r);
            s.plays++;

            if (r.SeasonLevel > 0 && r.Won && r.SeasonLevel <= OpCount && (string.IsNullOrEmpty(r.SeasonId) || r.SeasonId == s.id))
            {
                int i = r.SeasonLevel - 1;
                if (r.Stars > s.opStars[i]) { s.opStars[i] = r.Stars; r.NewBest = true; }
            }

            var m = p.missions;
            int done = 0;
            gain.MissionXp += Advance(DailyMissions(now), m.daily, m.dailyDone, r, ref done);
            gain.MissionXp += Advance(WeeklyMissions(now), m.weekly, m.weeklyDone, r, ref done);
            gain.MissionsCompleted = done;
            gain.Xp += gain.MissionXp;
            s.xp += gain.Xp;
            gain.TierAfter = Tier(s);
            return gain;
        }

        // ------------------------------------------------------------------ season levels

        /// <summary>Campaign difficulty each season level is generated at. Levels 5 and 10 are boss fights.</summary>
        static readonly int[] OpBase = { 3, 6, 9, 12, 15, 18, 22, 26, 31, 35 };

        public static int OpBaseLevel(int op) => OpBase[Mathf.Clamp(op, 1, OpCount) - 1];
        public static bool OpHasBoss(int op) => op == 5 || op == OpCount;

        public static bool IsOpUnlocked(SeasonState s, int op) =>
            op >= 1 && op <= OpCount && (op == 1 || (s.opStars != null && s.opStars.Length >= op - 1 && s.opStars[op - 2] > 0));

        static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

        public static string OpName(string id, int op)
        {
            var t = ThemeFor(id);
            op = Mathf.Clamp(op, 1, OpCount);
            if (op == 5) return t.MidBossName;
            if (op == OpCount) return t.FinalBossName;
            return $"{t.Name} {Roman[op - 1]}";
        }

        /// <summary>The season's palette: its biome's palette re-coloured by the theme.</summary>
        public static BiomePalette Palette(SeasonTheme t)
        {
            var p = Biomes.Palette(t.Biome);
            p.Sky = t.Sky;
            p.Fog = t.Fog;
            p.Ground = t.Ground;
            p.Road = t.Road;
            p.Rail = t.Rail;
            p.Light = t.Light;
            p.SkyAmbient = t.Ambient;
            p.GroundAmbient = Color.Lerp(p.GroundAmbient, t.Ambient * 0.6f, 0.5f);
            p.FogStart *= t.FogScale;
            p.FogEnd *= t.FogScale;
            return p;
        }

        static bool Has(SeasonTheme t, SeasonMod m) => t.ModA == m || t.ModB == m;

        /// <summary>
        /// Season level <paramref name="op"/> (1..10) of season <paramref name="id"/>: a campaign level
        /// generated with a season seed, then given the theme's look, rule twists, featured-weapon gate
        /// and boss. Same input → same level on every device.
        /// </summary>
        public static LevelDef CreateLevel(string id, int op)
        {
            op = Mathf.Clamp(op, 1, OpCount);
            var theme = ThemeFor(id);
            int n = OpBaseLevel(op);
            var def = LevelLibrary.Generate(n, Index(id) * 16 + op);
            def.SeasonLevel = op;
            def.SeasonId = id;
            def.Biome = theme.Biome;
            def.Name = OpName(id, op);
            def.PaletteOverride = Palette(theme);
            def.PropTint = theme.PropTint;
            def.PropTintAmount = theme.PropTintAmount;

            var rng = new System.Random(Index(id) * 131 + op * 17 + 5);
            ApplyMod(def, theme.ModA, rng);
            ApplyMod(def, theme.ModB, rng);
            FeaturedGate(def, theme.Featured);

            if (def.Boss != null)
            {
                bool final = op == OpCount;
                def.Boss.Type = final ? theme.FinalBoss : theme.MidBoss;
                def.Boss.Name = final ? theme.FinalBossName : theme.MidBossName;
                def.Boss.Hp = Mathf.Round(def.Boss.Hp * (final ? 1.1f : 1f) / 10f) * 10f;
            }
            return def;
        }

        static void ScaleWave(WaveDef w, float k)
        {
            w.Basic = Mathf.Max(1, Mathf.RoundToInt(w.Basic * k));
            w.Fast = Mathf.RoundToInt(w.Fast * k);
            w.Heavy = Mathf.RoundToInt(w.Heavy * k);
            w.Armoured = Mathf.RoundToInt(w.Armoured * k);
        }

        static IEnumerable<WaveDef> AllWaves(LevelDef def)
        {
            foreach (var w in def.Waves) yield return w;
            if (def.FinalHorde != null) yield return def.FinalHorde;
        }

        static void ApplyMod(LevelDef def, SeasonMod mod, System.Random rng)
        {
            switch (mod)
            {
                case SeasonMod.Horde:
                    foreach (var w in AllWaves(def)) ScaleWave(w, 1.3f);
                    foreach (var r in def.Recruits) r.Count = Mathf.RoundToInt(r.Count * 1.5f);
                    break;
                case SeasonMod.Ironclad:
                    foreach (var w in AllWaves(def))
                    {
                        int k = Mathf.Max(1, Mathf.RoundToInt(w.Basic * 0.15f));
                        if (w.Basic - k * 2 < 1) continue;
                        w.Basic -= k * 2;
                        w.Armoured += k;
                    }
                    break;
                case SeasonMod.Blitz:
                    foreach (var w in AllWaves(def))
                    {
                        int k = Mathf.RoundToInt(w.Basic * 0.3f);
                        if (w.Basic - k < 1) continue;
                        w.Basic -= k;
                        w.Fast += k;
                    }
                    ReplaceWeakGate(def, 2, new GateDef { Op = GateOp.Speed, Value = 5f });
                    break;
                case SeasonMod.Fortified:
                    foreach (var o in def.Obstacles) if (o.Type == ObstacleType.Wall) o.Hp = Mathf.Round(o.Hp * 1.5f);
                    ReplaceWeakGate(def, 3, new GateDef { Op = GateOp.Health, Value = 1f });
                    break;
                case SeasonMod.Bounty:
                    def.CoinMultiplier *= 1.5f;
                    break;
                case SeasonMod.Barrage:
                    foreach (var w in def.Waves)
                    {
                        float z = w.Z - 3.5f;
                        if (z < 15f) continue;
                        def.Obstacles.Add(ObstacleDef.Barrel(z, -2.5f));
                        def.Obstacles.Add(ObstacleDef.Barrel(z, 2.5f));
                    }
                    break;
                case SeasonMod.Overdrive:
                    foreach (var row in def.GateRows)
                    foreach (var g in row.Gates)
                        if (!g.Shootable && (g.Op == GateOp.Add || g.Op == GateOp.Subtract))
                            g.Value = Mathf.Max(1f, Mathf.Round(g.Value * 1.25f));
                    break;
                case SeasonMod.Whiteout:
                    break; // purely visual: the theme's palette brings the fog in
            }
        }

        static float Worth(GateDef g)
        {
            if (g.Shootable) return 10000f;
            switch (g.Op)
            {
                case GateOp.Subtract: return -g.Value;
                case GateOp.Divide: return -100f;
                case GateOp.Add: return g.Value;
                case GateOp.Multiply: return 1000f;
                default: return 500f;
            }
        }

        /// <summary>Swaps the weakest gate of the <paramref name="rowIndex"/>-th gate row (by distance) for <paramref name="with"/>.</summary>
        static void ReplaceWeakGate(LevelDef def, int rowIndex, GateDef with)
        {
            var rows = new List<GateRowDef>(def.GateRows);
            rows.Sort((a, b) => a.Z.CompareTo(b.Z));
            if (rows.Count == 0) return;
            var row = rows[Mathf.Min(rowIndex, rows.Count - 1)];
            int worst = -1;
            for (int i = 0; i < row.Gates.Count; i++)
                if (!row.Gates[i].Shootable && (worst < 0 || Worth(row.Gates[i]) < Worth(row.Gates[worst]))) worst = i;
            if (worst < 0) return;
            var old = row.Gates[worst];
            with.XMin = old.XMin;
            with.XMax = old.XMax;
            row.Gates[worst] = with;
        }

        /// <summary>The theme's weapon always shows up on the second gate row.</summary>
        static void FeaturedGate(LevelDef def, WeaponType w) =>
            ReplaceWeakGate(def, 1, new GateDef { Op = GateOp.Weapon, Weapon = w });
    }
}

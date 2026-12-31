using System;
using System.Collections.Generic;
using System.Globalization;

namespace ArmyGrowth
{
    public struct LeagueTier
    {
        public string Name;
        public int Min;            // trophies needed
        public int RewardCoins;    // paid once when the month ends in this league
        public int RewardSkin;     // existing coin skin given once (coins instead if owned), -1 for none
        public UnityEngine.Color Color;
    }

    /// <summary>
    /// Ranked league maths (pure, unit tested): trophies per raid, leagues Bronze → Legend, the monthly
    /// reset (UTC calendar month, the same month ids as the seasons), loot and league rewards.
    /// The database rules re-check the same bounds (see scripts/rules/gen-block.mjs).
    /// </summary>
    public static class League
    {
        public static readonly LeagueTier[] Tiers =
        {
            new LeagueTier { Name = "Bronze", Min = 0, RewardCoins = 200, RewardSkin = -1, Color = new UnityEngine.Color(0.80f, 0.52f, 0.30f) },
            new LeagueTier { Name = "Silver", Min = 400, RewardCoins = 400, RewardSkin = -1, Color = new UnityEngine.Color(0.75f, 0.80f, 0.88f) },
            new LeagueTier { Name = "Gold", Min = 800, RewardCoins = 700, RewardSkin = 1, Color = new UnityEngine.Color(1f, 0.78f, 0.2f) },
            new LeagueTier { Name = "Crystal", Min = 1200, RewardCoins = 1000, RewardSkin = 3, Color = new UnityEngine.Color(0.55f, 0.85f, 1f) },
            new LeagueTier { Name = "Master", Min = 1600, RewardCoins = 1500, RewardSkin = 4, Color = new UnityEngine.Color(0.70f, 0.45f, 1f) },
            new LeagueTier { Name = "Champion", Min = 2000, RewardCoins = 2200, RewardSkin = 5, Color = new UnityEngine.Color(1f, 0.38f, 0.35f) },
            new LeagueTier { Name = "Legend", Min = 2600, RewardCoins = 3000, RewardSkin = 5, Color = new UnityEngine.Color(1f, 0.92f, 0.55f) },
        };

        public const int ResetFloor = 400;
        public const int MaxWin = 50, MinWin = 10, MaxLoss = 35, MinLoss = 5;
        public const int MaxLoot = 480;
        public const int LostDefenseCoins = 25, HeldDefenseCoins = 40;
        /// <summary>Bases within this many trophies are preferred opponents.</summary>
        public const int MatchWindow = 200;

        public static int TierIndex(int trophies)
        {
            int t = 0;
            for (int i = 0; i < Tiers.Length; i++) if (trophies >= Tiers[i].Min) t = i;
            return t;
        }

        public static LeagueTier TierFor(int trophies) => Tiers[TierIndex(trophies)];

        /// <summary>Trophy range [min, max] of a league (Legend has no top).</summary>
        public static void Range(int tier, out int min, out int max)
        {
            tier = Math.Max(0, Math.Min(Tiers.Length - 1, tier));
            min = Tiers[tier].Min;
            max = tier + 1 < Tiers.Length ? Tiers[tier + 1].Min - 1 : 99999;
        }

        public static float TierProgress(int trophies)
        {
            int i = TierIndex(trophies);
            if (i + 1 >= Tiers.Length) return 1f;
            return (trophies - Tiers[i].Min) / (float)(Tiers[i + 1].Min - Tiers[i].Min);
        }

        static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;

        /// <summary>Base trophies for a full win: more for beating a stronger player.</summary>
        public static int WinBase(int attacker, int defender) => Clamp(30 + (defender - attacker) / 12, MinWin, MaxWin);

        public static int LossBase(int attacker, int defender) => Clamp(20 + (attacker - defender) / 15, MinLoss, MaxLoss);

        /// <summary>Raider's trophy change: 1 star half, 2 stars three quarters, 3 stars all of the win base; 0 stars loses.</summary>
        public static int AttackDelta(int attacker, int defender, int stars)
        {
            if (stars <= 0) return -LossBase(attacker, defender);
            return (WinBase(attacker, defender) * (Math.Min(stars, 3) + 1) + 3) / 4;
        }

        /// <summary>Defender's change: loses what the raider won, or gains half a loss when the base held.</summary>
        public static int DefenseDelta(int attacker, int defender, int stars)
        {
            if (stars <= 0) return (LossBase(attacker, defender) + 1) / 2;
            return -AttackDelta(attacker, defender, stars);
        }

        public static int Apply(int trophies, int delta) => Math.Max(0, trophies + delta);

        /// <summary>Coins a raid pays (in-game coins only; nothing is taken from the defender).</summary>
        public static int Loot(int defenderTrophies, int stars)
        {
            if (stars <= 0) return 0;
            int full = Math.Min(MaxLoot, 120 + 60 * TierIndex(defenderTrophies));
            return full * Math.Min(stars, 3) / 3;
        }

        /// <summary>Start of a new month: everything above 400 is halved.</summary>
        public static int MonthlyReset(int trophies) => trophies <= ResetFloor ? Math.Max(0, trophies) : ResetFloor + (trophies - ResetFloor) / 2;

        // ------------------------------------------------------------------ time (UTC, matches the rules' `now`)

        public static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        /// <summary>Monday 1970-01-05 00:00 UTC in ms: weeks run Monday to Sunday, UTC.</summary>
        public const long WeekZeroMs = 345600000L;
        public const long WeekMs = 604800000L;

        public static long ToMs(DateTime utc) => (long)(utc.ToUniversalTime() - Epoch).TotalMilliseconds;
        public static DateTime FromMs(long ms) => Epoch.AddMilliseconds(ms);

        /// <summary>League month id ("yyyy-MM", UTC).</summary>
        public static string SeasonId(DateTime utc) => utc.ToUniversalTime().ToString("yyyy-MM", CultureInfo.InvariantCulture);

        public static string PreviousSeasonId(string id)
        {
            if (!Seasons.TryParse(id, out int y, out int m)) return "";
            var d = new DateTime(y, m, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-1);
            return d.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        }

        public static DateTime SeasonEndUtc(string id) =>
            Seasons.TryParse(id, out int y, out int m) ? new DateTime(y, m, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1) : Epoch;

        public static long WeekId(long ms) => (long)Math.Floor((ms - WeekZeroMs) / (double)WeekMs);
        public static long WeekId(DateTime utc) => WeekId(ToMs(utc));
        public static DateTime WeekStartUtc(long week) => FromMs(WeekZeroMs + week * WeekMs);
        public static DateTime WeekEndUtc(long week) => WeekStartUtc(week + 1);

        public static long DayId(long ms) => ms / 86400000L;
    }

    public struct City
    {
        public string Id, Name, Country;
        public bool India;
    }

    /// <summary>
    /// The fixed city list for City Clash (no location permission: players pick one) and the weekly
    /// city ranking. A city's score is the trophies its members won in raids this week (UTC, Monday to Sunday).
    /// </summary>
    public static class Cities
    {
        static City C(string id, string name, string country, bool india = false) => new City { Id = id, Name = name, Country = country, India = india };

        public static readonly City[] All =
        {
            C("chennai", "Chennai", "India", true), C("mumbai", "Mumbai", "India", true), C("delhi", "Delhi", "India", true),
            C("bengaluru", "Bengaluru", "India", true), C("hyderabad", "Hyderabad", "India", true), C("kolkata", "Kolkata", "India", true),
            C("pune", "Pune", "India", true), C("ahmedabad", "Ahmedabad", "India", true), C("jaipur", "Jaipur", "India", true),
            C("lucknow", "Lucknow", "India", true), C("kochi", "Kochi", "India", true), C("coimbatore", "Coimbatore", "India", true),
            C("madurai", "Madurai", "India", true), C("trichy", "Tiruchirappalli", "India", true), C("salem", "Salem", "India", true),
            C("vizag", "Visakhapatnam", "India", true), C("vijayawada", "Vijayawada", "India", true), C("mysuru", "Mysuru", "India", true),
            C("mangaluru", "Mangaluru", "India", true), C("tvm", "Thiruvananthapuram", "India", true), C("kozhikode", "Kozhikode", "India", true),
            C("chandigarh", "Chandigarh", "India", true), C("indore", "Indore", "India", true), C("bhopal", "Bhopal", "India", true),
            C("nagpur", "Nagpur", "India", true), C("surat", "Surat", "India", true), C("patna", "Patna", "India", true),
            C("bhubaneswar", "Bhubaneswar", "India", true), C("guwahati", "Guwahati", "India", true), C("ranchi", "Ranchi", "India", true),
            C("dehradun", "Dehradun", "India", true), C("goa", "Goa", "India", true), C("puducherry", "Puducherry", "India", true),
            C("varanasi", "Varanasi", "India", true), C("amritsar", "Amritsar", "India", true), C("nashik", "Nashik", "India", true),
            C("london", "London", "UK"), C("newyork", "New York", "USA"), C("sanfrancisco", "San Francisco", "USA"),
            C("toronto", "Toronto", "Canada"), C("dubai", "Dubai", "UAE"), C("singapore", "Singapore", "Singapore"),
            C("kualalumpur", "Kuala Lumpur", "Malaysia"), C("colombo", "Colombo", "Sri Lanka"), C("dhaka", "Dhaka", "Bangladesh"),
            C("kathmandu", "Kathmandu", "Nepal"), C("tokyo", "Tokyo", "Japan"), C("seoul", "Seoul", "South Korea"),
            C("sydney", "Sydney", "Australia"), C("melbourne", "Melbourne", "Australia"), C("paris", "Paris", "France"),
            C("berlin", "Berlin", "Germany"), C("madrid", "Madrid", "Spain"), C("rome", "Rome", "Italy"),
            C("saopaulo", "Sao Paulo", "Brazil"), C("mexicocity", "Mexico City", "Mexico"), C("lagos", "Lagos", "Nigeria"),
            C("nairobi", "Nairobi", "Kenya"), C("cairo", "Cairo", "Egypt"), C("istanbul", "Istanbul", "Turkiye"),
            C("jakarta", "Jakarta", "Indonesia"), C("manila", "Manila", "Philippines"), C("bangkok", "Bangkok", "Thailand"),
            C("riyadh", "Riyadh", "Saudi Arabia"), C("doha", "Doha", "Qatar"), C("johannesburg", "Johannesburg", "South Africa"),
        };

        public static int IndexOf(string id)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].Id == id) return i;
            return -1;
        }

        public static bool IsValid(string id) => IndexOf(id) >= 0;
        public static string Name(string id) { int i = IndexOf(id); return i >= 0 ? All[i].Name : "No city"; }

        public struct Entry { public string City; public long Score; public int Rank; }

        /// <summary>Ranks cities by score (highest first; ties share a rank and list by name). Unknown ids are dropped.</summary>
        public static List<Entry> Rank(IDictionary<string, long> scores)
        {
            var list = new List<Entry>();
            foreach (var kv in scores)
                if (IsValid(kv.Key) && kv.Value > 0) list.Add(new Entry { City = kv.Key, Score = kv.Value });
            list.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : string.CompareOrdinal(Name(a.City), Name(b.City)));
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                e.Rank = i > 0 && list[i - 1].Score == e.Score ? list[i - 1].Rank : i + 1;
                list[i] = e;
            }
            return list;
        }

        /// <summary>1-based rank of <paramref name="city"/>, or 0 when it has no score this week.</summary>
        public static int RankOf(List<Entry> ranked, string city)
        {
            foreach (var e in ranked) if (e.City == city) return e.Rank;
            return 0;
        }

        /// <summary>A city's score change from one raid: only wins count (the trophies won).</summary>
        public static int ScoreGain(int stars, int attackDelta) => stars > 0 ? Math.Max(0, attackDelta) : 0;
    }

    /// <summary>Kid-safe generated player names (no typed text): adjective + noun + number from the guest id.</summary>
    public static class CallSigns
    {
        static readonly string[] Adjectives = { "Iron", "Swift", "Brave", "Silent", "Golden", "Storm", "Steel", "Royal", "Thunder", "Shadow", "Crimson", "Arctic", "Desert", "Jungle", "Rapid", "Bold" };
        static readonly string[] Nouns = { "Falcon", "Tiger", "Wolf", "Cobra", "Eagle", "Rhino", "Panther", "Hawk", "Lion", "Bison", "Shark", "Bear", "Viper", "Stallion", "Jaguar", "Raven" };

        public static string For(string uid)
        {
            uint h = 2166136261u;
            foreach (char c in uid ?? "") { h ^= c; h *= 16777619u; }
            return Adjectives[h % 16] + " " + Nouns[(h >> 4) % 16] + " " + (10 + (h >> 8) % 90);
        }
    }
}

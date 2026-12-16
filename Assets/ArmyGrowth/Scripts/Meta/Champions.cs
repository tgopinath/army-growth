using System;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Champion cards: commanders you collect by reaching milestones (never bought), level up with
    /// coins and lead your squad one at a time. Each one boosts the loadout in a single, readable way.
    /// </summary>
    public struct ChampionDef
    {
        public string Name;
        public string Role;
        public string UnlockText;
        public Color Color;
        public Func<PlayerProfile, bool> Earned;
        /// <summary>Human-readable effect at card level 1..MaxLevel.</summary>
        public Func<int, string> Effect;
        public Action<int, Loadout[]> Apply;
    }

    public static class Champions
    {
        public const int MaxLevel = 3;
        static readonly int[] UpgradeCosts = { 0, 600, 1800 }; // to reach level 2, then 3

        static int ThreeStarLevels(PlayerProfile p)
        {
            int n = 0;
            if (p.stars != null) foreach (var s in p.stars) if (s >= 3) n++;
            return n;
        }

        static float Pick(int level, float a, float b, float c) => level <= 1 ? a : level == 2 ? b : c;

        public static readonly ChampionDef[] All =
        {
            new ChampionDef
            {
                Name = "Drill Sergeant", Role = "Recruiter", Color = new Color(0.35f, 0.75f, 0.35f),
                UnlockText = "Complete 5 levels", Earned = p => p.levelsCompleted >= 5,
                Effect = l => $"+{(int)Pick(l, 3, 6, 10)} soldiers at the start",
                Apply = (l, o) => o[0].StartSoldiers += (int)Pick(l, 3, 6, 10),
            },
            new ChampionDef
            {
                Name = "Gunsmith", Role = "Firepower", Color = new Color(0.95f, 0.55f, 0.2f),
                UnlockText = "Defeat 3 bosses", Earned = p => p.bossesDefeated >= 3,
                Effect = l => $"+{Mathf.RoundToInt(Pick(l, 10, 20, 30))}% damage",
                Apply = (l, o) => o[0].DamageMultiplier *= 1f + Pick(l, 0.10f, 0.20f, 0.30f),
            },
            new ChampionDef
            {
                Name = "Marksman", Role = "Fire rate", Color = new Color(0.3f, 0.65f, 1f),
                UnlockText = "Defeat 2,000 enemies", Earned = p => p.totalKills >= 2000,
                Effect = l => $"+{Mathf.RoundToInt(Pick(l, 10, 18, 25))}% fire rate",
                Apply = (l, o) => o[0].FireRateMultiplier *= 1f + Pick(l, 0.10f, 0.18f, 0.25f),
            },
            new ChampionDef
            {
                Name = "Quartermaster", Role = "Income", Color = new Color(1f, 0.8f, 0.2f),
                UnlockText = "Earn 5,000 coins in total", Earned = p => p.coinsEarned >= 5000,
                Effect = l => $"+{Mathf.RoundToInt(Pick(l, 15, 30, 50))}% coins from levels",
                Apply = (l, o) => o[0].IncomeMultiplier *= 1f + Pick(l, 0.15f, 0.30f, 0.50f),
            },
            new ChampionDef
            {
                Name = "Field Marshal", Role = "All-rounder", Color = new Color(0.8f, 0.35f, 0.9f),
                UnlockText = "Get 3 stars on 20 levels", Earned = p => ThreeStarLevels(p) >= 20,
                Effect = l => $"+{(int)Pick(l, 2, 4, 6)} soldiers, +{Mathf.RoundToInt(Pick(l, 5, 10, 15))}% damage and fire rate",
                Apply = (l, o) =>
                {
                    o[0].StartSoldiers += (int)Pick(l, 2, 4, 6);
                    float m = 1f + Pick(l, 0.05f, 0.10f, 0.15f);
                    o[0].DamageMultiplier *= m;
                    o[0].FireRateMultiplier *= m;
                },
            },
        };

        public static int Count => All.Length;

        public static bool IsEarned(PlayerProfile p, int i) => i >= 0 && i < All.Length && All[i].Earned(p);

        /// <summary>Card level (1..3) for an earned champion, 0 if not earned yet.</summary>
        public static int Level(PlayerProfile p, int i)
        {
            if (!IsEarned(p, i)) return 0;
            p.EnsureChampions();
            return Mathf.Clamp(p.championLevels[i], 1, MaxLevel);
        }

        public static int UpgradeCost(PlayerProfile p, int i)
        {
            int l = Level(p, i);
            return l <= 0 || l >= MaxLevel ? -1 : UpgradeCosts[l];
        }

        public static bool Upgrade(PlayerProfile p, int i)
        {
            int cost = UpgradeCost(p, i);
            if (cost < 0 || p.coins < cost) return false;
            p.coins -= cost;
            p.championLevels[i] = Level(p, i) + 1;
            return true;
        }

        public static bool Equip(PlayerProfile p, int i)
        {
            if (i == -1) { p.champion = -1; return true; }
            if (!IsEarned(p, i)) return false;
            p.champion = i;
            return true;
        }

        /// <summary>The equipped champion's boost, applied on top of upgrades.</summary>
        public static Loadout ApplyTo(PlayerProfile p, Loadout o)
        {
            int i = p.champion;
            int l = Level(p, i);
            if (l <= 0) return o;
            var box = new[] { o };
            All[i].Apply(l, box);
            return box[0];
        }

        /// <summary>Champions earned since the last call, so the game can announce them once.</summary>
        public static int[] NewlyEarned(PlayerProfile p)
        {
            p.EnsureChampions();
            var list = new System.Collections.Generic.List<int>();
            for (int i = 0; i < All.Length; i++)
                if (IsEarned(p, i) && p.championLevels[i] <= 0) { p.championLevels[i] = 1; list.Add(i); }
            return list.ToArray();
        }
    }
}

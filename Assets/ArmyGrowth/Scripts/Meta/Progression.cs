using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>What the army starts a level with, derived from the profile's purchases.</summary>
    public struct Loadout
    {
        public int StartSoldiers;
        public WeaponType Weapon;
        public int WeaponLevel;
        public float DamageMultiplier;
        public float FireRateMultiplier;
        public float IncomeMultiplier;
        public FormationType Formation;
        public HumanoidLook Look;

        public static Loadout Default => new Loadout
        {
            StartSoldiers = GameConfig.StartSoldiers, Weapon = WeaponType.AssaultRifle, WeaponLevel = 1,
            DamageMultiplier = 1f, FireRateMultiplier = 1f, IncomeMultiplier = 1f,
            Formation = FormationType.Blob, Look = HumanoidLook.PlayerDefault
        };
    }

    public struct SkinDef
    {
        public string Name;
        /// <summary>Coin price; -1 for premium skins sold through the store.</summary>
        public int Cost;
        public HumanoidLook Look;
        /// <summary>Store product for premium skins (null for coin skins).</summary>
        public string ProductId;
        /// <summary>Season pass recolour: earned in that month's free pass, never sold.</summary>
        public bool SeasonOnly;
        public bool Premium => !string.IsNullOrEmpty(ProductId);
    }

    public struct FormationDef
    {
        public FormationType Type;
        public string Description;
        public int Cost;
    }

    /// <summary>
    /// Shop rules: permanent upgrades, weapons, skins and formations. Every purchase goes through
    /// here, so prices and effects live in one tested place and the UI only displays them.
    /// </summary>
    public static class Progression
    {
        static HumanoidLook Look(Color helmet, Color body, Color legs) => HumanoidLook.Make(helmet, body, legs, helmet);
        static Color C(float r, float g, float b) => new Color(r, g, b);

        public static readonly SkinDef[] Skins = WithSeasonSkins(new[]
        {
            new SkinDef { Name = "Blue Squad", Cost = 0, Look = HumanoidLook.PlayerDefault },
            new SkinDef { Name = "Forest Rangers", Cost = 400, Look = Look(C(0.25f, 0.55f, 0.25f), C(0.72f, 0.76f, 0.62f), C(0.3f, 0.45f, 0.25f)) },
            new SkinDef { Name = "Desert Foxes", Cost = 800, Look = Look(C(0.85f, 0.68f, 0.4f), C(0.92f, 0.85f, 0.7f), C(0.7f, 0.55f, 0.35f)) },
            new SkinDef { Name = "Arctic Wolves", Cost = 1200, Look = Look(C(0.92f, 0.96f, 1f), C(0.75f, 0.85f, 0.95f), C(0.55f, 0.7f, 0.85f)) },
            new SkinDef { Name = "Night Ops", Cost = 2000, Look = Look(C(0.18f, 0.2f, 0.26f), C(0.32f, 0.34f, 0.4f), C(0.15f, 0.16f, 0.2f)) },
            new SkinDef { Name = "Royal Guard", Cost = 3500, Look = Look(C(1f, 0.78f, 0.2f), C(0.18f, 0.24f, 0.5f), C(0.12f, 0.16f, 0.36f)) },
            new SkinDef { Name = "Gold Elite", Cost = -1, ProductId = Products.SkinGold,
                Look = HumanoidLook.Make(C(1f, 0.82f, 0.2f), C(0.98f, 0.92f, 0.7f), C(0.85f, 0.65f, 0.15f), C(1f, 0.9f, 0.4f)) },
            new SkinDef { Name = "Neon Cyber", Cost = -1, ProductId = Products.SkinNeon,
                Look = HumanoidLook.Make(C(0.2f, 1f, 0.85f), C(0.15f, 0.12f, 0.25f), C(0.85f, 0.25f, 1f), C(0.2f, 1f, 0.85f)) },
        });

        /// <summary>Appends one recolour skin per season theme (always last, in month order).</summary>
        static SkinDef[] WithSeasonSkins(SkinDef[] shop)
        {
            var all = new SkinDef[shop.Length + Seasons.Themes.Length];
            shop.CopyTo(all, 0);
            for (int i = 0; i < Seasons.Themes.Length; i++)
            {
                var t = Seasons.Themes[i];
                all[shop.Length + i] = new SkinDef
                {
                    Name = t.Name + " Squad", Cost = -1, SeasonOnly = true,
                    Look = HumanoidLook.Make(t.SkinHelmet, t.SkinBody, t.SkinLegs, t.SkinHelmet)
                };
            }
            return all;
        }

        public static int SkinIndexFor(string productId)
        {
            for (int i = 0; i < Skins.Length; i++)
                if (Skins[i].ProductId == productId) return i;
            return -1;
        }

        public static readonly FormationDef[] Formations =
        {
            new FormationDef { Type = FormationType.Blob, Cost = 0, Description = "Tight round swarm. Fits through any gate." },
            new FormationDef { Type = FormationType.Phalanx, Cost = 600, Description = "Square block. Steady and compact." },
            new FormationDef { Type = FormationType.Wedge, Cost = 1000, Description = "Arrowhead that spreads behind the leader." },
            new FormationDef { Type = FormationType.Line, Cost = 1500, Description = "Wide battle line: more guns on the front." },
        };

        // ------------------------------------------------------------------ loadout

        public static Loadout LoadoutFor(PlayerProfile p)
        {
            p.EnsureSize(LevelCatalog.Count);
            var w = (WeaponType)p.equippedWeapon;
            return Champions.ApplyTo(p, new Loadout
            {
                StartSoldiers = GameConfig.StartSoldiers + Mathf.RoundToInt(GameConfig.UpgradeValue(UpgradeType.StartSoldiers, p.upgrades[0])),
                Weapon = w,
                WeaponLevel = p.weaponLevels[(int)w],
                DamageMultiplier = GameConfig.UpgradeValue(UpgradeType.Firepower, p.upgrades[1]),
                FireRateMultiplier = GameConfig.UpgradeValue(UpgradeType.FireRate, p.upgrades[2]),
                IncomeMultiplier = GameConfig.UpgradeValue(UpgradeType.Income, p.upgrades[3]),
                Formation = Formations[p.formation].Type,
                Look = Skins[p.skin].Look
            });
        }

        static bool TrySpend(PlayerProfile p, int cost)
        {
            if (cost < 0 || p.coins < cost) return false;
            p.coins -= cost;
            return true;
        }

        // ------------------------------------------------------------------ upgrades

        public static string UpgradeName(UpgradeType t)
        {
            switch (t)
            {
                case UpgradeType.StartSoldiers: return "Reinforcements";
                case UpgradeType.Firepower: return "Firepower";
                case UpgradeType.FireRate: return "Fire Rate";
                default: return "Bounty";
            }
        }

        public static string UpgradeEffect(UpgradeType t, int level)
        {
            float v = GameConfig.UpgradeValue(t, level);
            switch (t)
            {
                case UpgradeType.StartSoldiers: return $"Start with {GameConfig.StartSoldiers + Mathf.RoundToInt(v)} soldiers";
                case UpgradeType.Firepower: return $"+{Mathf.RoundToInt((v - 1f) * 100f)}% damage";
                case UpgradeType.FireRate: return $"+{Mathf.RoundToInt((v - 1f) * 100f)}% fire rate";
                default: return $"+{Mathf.RoundToInt((v - 1f) * 100f)}% coins";
            }
        }

        public static int UpgradeLevel(PlayerProfile p, UpgradeType t) => p.upgrades[(int)t];
        public static bool UpgradeMaxed(PlayerProfile p, UpgradeType t) => UpgradeLevel(p, t) >= GameConfig.UpgradeMaxLevel;
        public static int UpgradePrice(PlayerProfile p, UpgradeType t) => GameConfig.UpgradeCost(t, UpgradeLevel(p, t));

        public static bool BuyUpgrade(PlayerProfile p, UpgradeType t)
        {
            if (UpgradeMaxed(p, t) || !TrySpend(p, UpgradePrice(p, t))) return false;
            p.upgrades[(int)t]++;
            return true;
        }

        // ------------------------------------------------------------------ weapons

        public static bool OwnsWeapon(PlayerProfile p, WeaponType w) => p.weaponOwned[(int)w];
        public static bool WeaponMaxed(PlayerProfile p, WeaponType w) => p.weaponLevels[(int)w] >= GameConfig.WeaponMaxLevel;
        public static int WeaponUpgradePrice(PlayerProfile p, WeaponType w) => GameConfig.WeaponUpgradeCost(w, p.weaponLevels[(int)w]);

        public static bool BuyWeapon(PlayerProfile p, WeaponType w)
        {
            if (OwnsWeapon(p, w) || !TrySpend(p, GameConfig.Weapon(w).UnlockCost)) return false;
            p.weaponOwned[(int)w] = true;
            p.equippedWeapon = (int)w;
            return true;
        }

        public static bool UpgradeWeapon(PlayerProfile p, WeaponType w)
        {
            if (!OwnsWeapon(p, w) || WeaponMaxed(p, w) || !TrySpend(p, WeaponUpgradePrice(p, w))) return false;
            p.weaponLevels[(int)w]++;
            return true;
        }

        public static bool EquipWeapon(PlayerProfile p, WeaponType w)
        {
            if (!OwnsWeapon(p, w)) return false;
            p.equippedWeapon = (int)w;
            return true;
        }

        // ------------------------------------------------------------------ skins / formations

        public static bool BuySkin(PlayerProfile p, int i)
        {
            if (i < 0 || i >= Skins.Length || p.skinsOwned[i] || !TrySpend(p, Skins[i].Cost)) return false;
            p.skinsOwned[i] = true;
            p.skin = i;
            return true;
        }

        public static bool EquipSkin(PlayerProfile p, int i)
        {
            if (i < 0 || i >= Skins.Length || !p.skinsOwned[i]) return false;
            p.skin = i;
            return true;
        }

        public static bool BuyFormation(PlayerProfile p, int i)
        {
            if (i < 0 || i >= Formations.Length || p.formationsOwned[i] || !TrySpend(p, Formations[i].Cost)) return false;
            p.formationsOwned[i] = true;
            p.formation = i;
            return true;
        }

        public static bool EquipFormation(PlayerProfile p, int i)
        {
            if (i < 0 || i >= Formations.Length || !p.formationsOwned[i]) return false;
            p.formation = i;
            return true;
        }

        /// <summary>True if any upgrade or weapon purchase is affordable (menu badge).</summary>
        public static bool AnythingAffordable(PlayerProfile p)
        {
            for (int t = 0; t < 4; t++)
                if (!UpgradeMaxed(p, (UpgradeType)t) && p.coins >= UpgradePrice(p, (UpgradeType)t)) return true;
            return false;
        }
    }
}

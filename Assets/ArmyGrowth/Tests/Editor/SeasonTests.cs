using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ArmyGrowth.Tests
{
    public class SeasonTests
    {
        static PlayerProfile Fresh()
        {
            var p = new PlayerProfile();
            p.EnsureSize(LevelCatalog.Count);
            return p;
        }

        static DateTime D(int y, int m, int d, int h = 12) => new DateTime(y, m, d, h, 0, 0);

        static LevelResult Win(int level = 5, int stars = 3, int season = 0) => new LevelResult
        {
            Level = level, Won = true, Stars = stars, Coins = 100, Kills = 40, Gates = 5, PeakArmy = 30, ArmyLeft = 25,
            SeasonLevel = season, BossLevel = false
        };

        // ------------------------------------------------------------------ determinism by date

        [Test]
        public void SeasonId_IsTheCalendarMonth_AndSortsAcrossYears()
        {
            Assert.AreEqual("2026-12", Seasons.Id(D(2026, 12, 1, 0)));
            Assert.AreEqual("2026-12", Seasons.Id(D(2026, 12, 31, 23)));
            Assert.AreEqual("2027-01", Seasons.Id(D(2027, 1, 1, 0)));
            Assert.Less(string.CompareOrdinal("2026-12", "2027-01"), 0);
            Assert.AreEqual(new DateTime(2027, 1, 1), Seasons.End("2026-12"));
            Assert.AreEqual(new DateTime(2027, 1, 4), Seasons.ClaimDeadline("2026-12"));
            Assert.IsFalse(Seasons.TryParse("2026-13", out _, out _));
            Assert.IsFalse(Seasons.TryParse("garbage", out _, out _));
        }

        [Test]
        public void TwelveMonths_GiveTwelveDifferentThemes_AndTheSameThemeEveryYear()
        {
            Assert.GreaterOrEqual(Seasons.Themes.Length, 12);
            var names = new HashSet<string>();
            for (int m = 1; m <= 12; m++) names.Add(Seasons.ThemeFor(Seasons.Id(D(2027, m, 15))).Name);
            Assert.AreEqual(12, names.Count, "a full year without repeats");
            Assert.AreEqual(Seasons.ThemeFor("2026-06").Name, Seasons.ThemeFor("2031-06").Name);
            Assert.AreEqual("Desert Storm", Seasons.ThemeFor("2027-04").Name);
            Assert.AreEqual("Monsoon Front", Seasons.ThemeFor("2027-06").Name);
            Assert.AreEqual("Festival of Lights", Seasons.ThemeFor("2027-11").Name);
            Assert.AreEqual("Snow Ridge", Seasons.ThemeFor("2027-01").Name);
        }

        static string Fingerprint(LevelDef d)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(d.Name).Append('|').Append(d.Length).Append('|').Append(d.GateRows.Count).Append('|');
            foreach (var r in d.GateRows) foreach (var g in r.Gates) sb.Append(r.Z).Append(g.Op).Append(g.Value).Append(g.Weapon).Append(',');
            foreach (var w in d.Waves) sb.Append(w.Z).Append(':').Append(w.Total).Append(',');
            foreach (var o in d.Obstacles) sb.Append(o.Type).Append(o.Z).Append(o.Hp).Append(',');
            if (d.Boss != null) sb.Append(d.Boss.Type).Append(d.Boss.Hp).Append(d.Boss.Name);
            return sb.ToString();
        }

        [Test]
        public void SeasonLevels_AreDeterministic_AndDifferPerMonth()
        {
            for (int op = 1; op <= Seasons.OpCount; op++)
            {
                string a = Fingerprint(Seasons.CreateLevel("2026-12", op));
                Assert.AreEqual(a, Fingerprint(Seasons.CreateLevel("2026-12", op)), $"level {op} same on every device");
                Assert.AreNotEqual(a, Fingerprint(Seasons.CreateLevel("2027-12", op)), $"level {op} new layout next year");
                Assert.AreNotEqual(a, Fingerprint(Seasons.CreateLevel("2026-11", op)));
            }
        }

        [Test]
        public void CampaignLevels_AreUnchangedBySeasonGeneration()
        {
            Assert.AreEqual(Fingerprint(LevelLibrary.Generate(12)), Fingerprint(LevelLibrary.Generate(12, 0)));
            Seasons.CreateLevel("2026-12", 4);
            Assert.AreEqual(Fingerprint(LevelLibrary.Generate(12)), Fingerprint(LevelCatalog.Create(12)));
            Assert.AreEqual(0, LevelCatalog.Create(12).SeasonLevel);
            Assert.IsNull(LevelCatalog.Create(12).PaletteOverride);
        }

        [Test]
        public void SeasonLevels_AreWellFormed_WithBossesAtFiveAndTen()
        {
            foreach (var id in new[] { "2026-12", "2027-04", "2027-06", "2027-11" })
            {
                var theme = Seasons.ThemeFor(id);
                for (int op = 1; op <= Seasons.OpCount; op++)
                {
                    var d = Seasons.CreateLevel(id, op);
                    Assert.AreEqual(op, d.SeasonLevel);
                    Assert.AreEqual(id, d.SeasonId);
                    Assert.AreEqual(theme.Biome, d.Biome);
                    Assert.IsTrue(d.PaletteOverride.HasValue, "season look");
                    Assert.AreEqual(theme.Sky, d.PaletteOverride.Value.Sky);
                    Assert.AreEqual(Seasons.OpHasBoss(op), d.HasBoss, $"{id} level {op}");
                    if (d.HasBoss)
                    {
                        Assert.AreEqual(op == 10 ? theme.FinalBoss : theme.MidBoss, d.Boss.Type);
                        Assert.AreEqual(op == 10 ? theme.FinalBossName : theme.MidBossName, d.Boss.Name);
                        Assert.Greater(d.Boss.Hp, 0f);
                    }
                    else Assert.IsNotNull(d.FinalHorde);

                    bool featured = false;
                    foreach (var row in d.GateRows)
                    foreach (var g in row.Gates)
                    {
                        Assert.GreaterOrEqual(g.XMin, -GameConfig.RoadHalfWidth - 0.01f);
                        Assert.LessOrEqual(g.XMax, GameConfig.RoadHalfWidth + 0.01f);
                        Assert.Less(g.XMin, g.XMax);
                        if (g.Op == GateOp.Weapon && g.Weapon == theme.Featured) featured = true;
                    }
                    Assert.IsTrue(featured, $"{id} level {op} has the featured weapon gate");
                    foreach (var w in d.Waves) Assert.Greater(w.Total, 0);
                    Assert.Greater(d.Length, 100f);
                }
            }
        }

        [Test]
        public void SeasonModifiers_ChangeTheLevel()
        {
            // Winter Siege: Ironclad + Fortified. Compare against the same seed without the rules.
            string id = "2026-12";
            var plain = LevelLibrary.Generate(Seasons.OpBaseLevel(1), Seasons.Index(id) * 16 + 1);
            var season = Seasons.CreateLevel(id, 1);
            int plainArmoured = 0, seasonArmoured = 0;
            foreach (var w in plain.Waves) plainArmoured += w.Armoured;
            foreach (var w in season.Waves) seasonArmoured += w.Armoured;
            Assert.Greater(seasonArmoured, plainArmoured, "Ironclad adds armoured troops");

            // Festival of Lights pays a coin bonus (Bounty); Monsoon Front does not.
            Assert.AreEqual(1.5f, Seasons.CreateLevel("2027-11", 2).CoinMultiplier, 1e-4f);
            Assert.AreEqual(1f, Seasons.CreateLevel("2027-06", 2).CoinMultiplier, 1e-4f);
            // Monsoon fog closes in.
            Assert.Less(Seasons.CreateLevel("2027-06", 1).PaletteOverride.Value.FogEnd, Biomes.Palette(Biome.Jungle).FogEnd);
        }

        // ------------------------------------------------------------------ XP and tiers

        [Test]
        public void XpToTier_Math()
        {
            Assert.AreEqual(0, Seasons.XpToReach(0));
            Assert.AreEqual(200, Seasons.XpToReach(1));
            Assert.AreEqual(420, Seasons.XpToReach(2));
            Assert.AreEqual(200 * 30 + 10 * 30 * 29, Seasons.XpToReach(30));
            for (int t = 1; t <= Seasons.Tiers; t++)
                Assert.AreEqual(Seasons.XpToReach(t - 1) + Seasons.XpForTier(t), Seasons.XpToReach(t));

            Assert.AreEqual(0, Seasons.TierFor(0));
            Assert.AreEqual(0, Seasons.TierFor(199));
            Assert.AreEqual(1, Seasons.TierFor(200));
            Assert.AreEqual(1, Seasons.TierFor(419));
            Assert.AreEqual(2, Seasons.TierFor(420));
            Assert.AreEqual(29, Seasons.TierFor(Seasons.XpToReach(30) - 1));
            Assert.AreEqual(30, Seasons.TierFor(Seasons.XpToReach(30)));
            Assert.AreEqual(30, Seasons.TierFor(int.MaxValue / 2), "capped at 30");

            Assert.AreEqual(0f, Seasons.TierProgress(0), 1e-5f);
            Assert.AreEqual(0.5f, Seasons.TierProgress(100), 1e-5f);
            Assert.AreEqual(1f, Seasons.TierProgress(Seasons.XpToReach(30) + 5), 1e-5f);
        }

        [Test]
        public void XpPerResult()
        {
            Assert.AreEqual(80, Seasons.XpFor(Win(5, 3)));
            Assert.AreEqual(15, Seasons.XpFor(new LevelResult { Level = 5, Won = false }));
            Assert.AreEqual(180, Seasons.XpFor(Win(15, 3, season: 2)));
            Assert.AreEqual(30, Seasons.XpFor(new LevelResult { Won = false, SeasonLevel = 2 }));
            var boss = Win(10, 1);
            boss.BossLevel = true;
            Assert.AreEqual(90, Seasons.XpFor(boss));
        }

        [Test]
        public void PlayingAddsSeasonXp_AndSeasonStars_WithoutTouchingCampaignProgress()
        {
            var p = Fresh();
            var now = D(2026, 12, 30);
            var r = Win(Seasons.OpBaseLevel(1), 2, season: 1);
            r.SeasonId = "2026-12";
            r = p.Apply(r, LevelCatalog.Count);
            var gain = Seasons.RecordResult(p, ref r, now);
            Assert.AreEqual(1, p.unlockedLevel, "season wins don't unlock campaign levels");
            Assert.AreEqual(0, p.TotalStars, "season stars stay in the season");
            Assert.AreEqual(2, p.season.opStars[0]);
            Assert.IsTrue(r.NewBest);
            Assert.IsTrue(Seasons.IsOpUnlocked(p.season, 2));
            Assert.IsFalse(Seasons.IsOpUnlocked(p.season, 3));
            Assert.GreaterOrEqual(gain.Xp, 160);
            Assert.AreEqual(gain.Xp, p.season.xp);
            Assert.AreEqual(100, p.coins, "coins still paid");
        }

        // ------------------------------------------------------------------ month rollover

        [Test]
        public void MonthChange_ResetsThePass_AndArchivesTheRecord()
        {
            var p = Fresh();
            Seasons.Refresh(p, D(2026, 12, 10));
            p.season.xp = Seasons.XpToReach(12) + 50;
            p.season.opStars[0] = 3;
            p.season.opStars[1] = 1;
            Assert.IsTrue(Seasons.Claim(p, false, 1, D(2026, 12, 10)).Ok);

            Seasons.Refresh(p, D(2027, 1, 1, 0));
            Assert.AreEqual("2027-01", p.season.id);
            Assert.AreEqual(0, p.season.xp, "clean reset");
            CollectionAssert.AreEqual(new int[Seasons.OpCount], p.season.opStars);
            Assert.AreEqual(0, Seasons.ClaimableCount(p.season));
            Assert.IsFalse(Seasons.IsOpUnlocked(p.season, 2));

            var rec = Seasons.Record(p, "2026-12");
            Assert.IsNotNull(rec);
            Assert.AreEqual(12, rec.tier);
            Assert.AreEqual(2, rec.opsWon);
            Assert.IsFalse(rec.badge);
            Assert.AreEqual("2026-12", p.prevSeason.id);

            // Several months away: the record keeps every season in order, newest first.
            Seasons.Refresh(p, D(2027, 4, 2));
            Assert.AreEqual("2027-04", p.season.id);
            Assert.AreEqual("2027-01", p.seasonHistory[0].id);
            Assert.AreEqual("2026-12", p.seasonHistory[1].id);
            Assert.IsTrue(p.prevSeason.Empty, "January's window closed long ago");
        }

        [Test]
        public void ClockMovedBackwards_NeverResetsTheSeason()
        {
            var p = Fresh();
            Seasons.Refresh(p, D(2027, 2, 3));
            p.season.xp = 999;
            p.missions.daily[0] = 2;
            Seasons.Refresh(p, D(2027, 1, 20));
            Assert.AreEqual("2027-02", p.season.id);
            Assert.AreEqual(999, p.season.xp);
            Assert.AreEqual(2, p.missions.daily[0], "missions don't reset either");
            Assert.AreEqual(0, p.seasonHistory.Length);
        }

        // ------------------------------------------------------------------ claims and the 3-day window

        [Test]
        public void Claims_OnlyReachedTiers_Once()
        {
            var p = Fresh();
            var now = D(2026, 12, 5);
            Seasons.Refresh(p, now);
            p.season.xp = Seasons.XpToReach(3);
            Assert.IsFalse(Seasons.Claim(p, false, 4, now).Ok, "not reached");
            var g = Seasons.Claim(p, false, 1, now);
            Assert.IsTrue(g.Ok);
            Assert.AreEqual(Seasons.RewardFor("2026-12", 1).Coins, g.Coins);
            Assert.AreEqual(g.Coins, p.coins);
            Assert.IsFalse(Seasons.Claim(p, false, 1, now).Ok, "no double claim");
            Assert.AreEqual(2, Seasons.ClaimableCount(p.season));
            var all = Seasons.ClaimAll(p, false, now);
            Assert.IsTrue(all.Ok);
            Assert.AreEqual(0, Seasons.ClaimableCount(p.season));
        }

        [Test]
        public void UnclaimedRewards_StayClaimableForThreeDays()
        {
            var p = Fresh();
            Seasons.Refresh(p, D(2026, 12, 20));
            p.season.xp = Seasons.XpToReach(5);

            Seasons.Refresh(p, D(2027, 1, 2));
            Assert.AreEqual(5, Seasons.ClaimableCount(p.prevSeason));
            Assert.AreEqual(5, Seasons.ClaimableCount(p, D(2027, 1, 2)));
            Assert.IsTrue(Seasons.Claim(p, true, 2, D(2027, 1, 3, 23)).Ok, "inside the window");
            Assert.AreEqual(4, Seasons.ClaimableCount(p.prevSeason));

            Assert.IsFalse(Seasons.Claim(p, true, 3, new DateTime(2027, 1, 4, 0, 0, 0)).Ok, "window closes 3 days after the month");
            Assert.IsTrue(p.prevSeason.Empty);
            Assert.AreEqual(0, Seasons.ClaimableCount(p, D(2027, 1, 4)));
            Assert.IsNotNull(Seasons.Record(p, "2026-12"), "the record survives");
        }

        [Test]
        public void LateClaimOfTheBadge_UpdatesTheRecord()
        {
            var p = Fresh();
            Seasons.Refresh(p, D(2027, 3, 30));
            p.season.xp = Seasons.XpToReach(30);
            Seasons.Refresh(p, D(2027, 4, 1));
            Assert.IsFalse(Seasons.Record(p, "2027-03").badge);
            var g = Seasons.Claim(p, true, 30, D(2027, 4, 1));
            Assert.IsTrue(g.Ok && g.Badge);
            Assert.IsTrue(Seasons.Record(p, "2027-03").badge);
            Assert.AreEqual(1, Seasons.BadgeCount(p));
        }

        [Test]
        public void SkinRewards_UnlockFreeSkins_OrPayCoinsIfOwned()
        {
            var p = Fresh();
            var now = D(2027, 4, 10); // Desert Storm
            Seasons.Refresh(p, now);
            p.season.xp = Seasons.XpToReach(20);

            var r10 = Seasons.RewardFor(p.season.id, 10);
            Assert.AreEqual(SeasonRewardKind.Skin, r10.Kind);
            Assert.AreEqual("Desert Foxes", Progression.Skins[r10.Skin].Name);
            var g10 = Seasons.Claim(p, false, 10, now);
            Assert.AreEqual(r10.Skin, g10.Skin);
            Assert.IsTrue(p.skinsOwned[r10.Skin]);
            Assert.AreEqual(0, g10.Coins);

            var r20 = Seasons.RewardFor(p.season.id, 20);
            Assert.AreEqual(SeasonRewardKind.SeasonSkin, r20.Kind);
            Assert.IsTrue(Progression.Skins[r20.Skin].SeasonOnly);
            Assert.AreEqual("Desert Storm Squad", Progression.Skins[r20.Skin].Name);
            Assert.IsTrue(Seasons.Claim(p, false, 20, now).Ok);
            Assert.IsTrue(p.skinsOwned[r20.Skin]);
            Assert.IsTrue(Progression.EquipSkin(p, r20.Skin));

            // Next April the same skins are owned: they turn into coins.
            Seasons.Refresh(p, D(2028, 4, 10));
            p.season.xp = Seasons.XpToReach(20);
            int before = p.coins;
            var again = Seasons.Claim(p, false, 20, D(2028, 4, 10));
            Assert.IsTrue(again.Ok);
            Assert.AreEqual(-1, again.Skin);
            Assert.AreEqual(before + r20.Coins, p.coins);
        }

        [Test]
        public void SeasonSkins_CannotBeBought_AndEveryThemeHasOne()
        {
            var p = Fresh();
            p.coins = 1_000_000;
            for (int m = 0; m < 12; m++)
            {
                int i = Seasons.SeasonSkinFor($"2027-{m + 1:00}");
                Assert.IsTrue(Progression.Skins[i].SeasonOnly);
                Assert.IsFalse(Progression.BuySkin(p, i), "free pass only: no coin or real-money price");
                Assert.IsTrue(string.IsNullOrEmpty(Progression.Skins[i].ProductId));
            }
            Assert.AreEqual(1_000_000, p.coins);
        }

        [Test]
        public void EveryTier_HasAReward_EndingInTheBadge()
        {
            for (int t = 1; t <= Seasons.Tiers; t++)
            {
                var r = Seasons.RewardFor("2026-12", t);
                Assert.GreaterOrEqual(r.Coins, 0);
                if (r.Kind == SeasonRewardKind.Coins) Assert.Greater(r.Coins, 0);
                Assert.IsNotEmpty(Seasons.RewardText(r, "2026-12"));
            }
            Assert.AreEqual(SeasonRewardKind.Badge, Seasons.RewardFor("2026-12", 30).Kind);
        }

        // ------------------------------------------------------------------ missions

        [Test]
        public void Missions_AreTheSameForEveryone_AndChangeDaily()
        {
            var a = Seasons.DailyMissions(D(2027, 1, 5, 8));
            var b = Seasons.DailyMissions(D(2027, 1, 5, 22));
            Assert.AreEqual(Seasons.DailyCount, a.Length);
            for (int i = 0; i < a.Length; i++) Assert.AreEqual(a[i].Kind, b[i].Kind);
            var kinds = new HashSet<MissionKind>();
            foreach (var m in a) kinds.Add(m.Kind);
            Assert.AreEqual(a.Length, kinds.Count, "three different missions");

            bool differs = false;
            for (int d = 6; d < 20 && !differs; d++)
            {
                var c = Seasons.DailyMissions(D(2027, 1, d));
                for (int i = 0; i < a.Length; i++) if (c[i].Kind != a[i].Kind) differs = true;
            }
            Assert.IsTrue(differs, "daily missions rotate");
        }

        [Test]
        public void Missions_RefreshAtMidnight_AndOnMonday()
        {
            Assert.AreEqual(new DateTime(2027, 1, 4), Seasons.WeekStart(D(2027, 1, 10)), "Sunday belongs to the week that began Monday");
            Assert.AreEqual(new DateTime(2027, 1, 11), Seasons.WeekStart(D(2027, 1, 11)));

            var p = Fresh();
            Seasons.Refresh(p, D(2027, 1, 6, 9));
            p.missions.daily[0] = 1;
            p.missions.dailyDone[1] = true;
            p.missions.weekly[0] = 7;
            Seasons.Refresh(p, D(2027, 1, 6, 23));
            Assert.AreEqual(1, p.missions.daily[0], "same day: kept");

            Seasons.Refresh(p, D(2027, 1, 7, 0));
            Assert.AreEqual(0, p.missions.daily[0], "new day: daily reset");
            Assert.IsFalse(p.missions.dailyDone[1]);
            Assert.AreEqual(7, p.missions.weekly[0], "same week: weekly kept");

            Seasons.Refresh(p, D(2027, 1, 11, 0));
            Assert.AreEqual(0, p.missions.weekly[0], "Monday: weekly reset");
        }

        [Test]
        public void CompletingAMission_GrantsItsXpOnce()
        {
            var p = Fresh();
            var now = D(2027, 1, 6);
            Seasons.Refresh(p, now);
            var daily = Seasons.DailyMissions(now);
            int expectedMissionXp = 0;
            var r = Win(3, 3);
            r.Kills = 100000; r.Gates = 100000; r.Coins = 100000; r.PeakArmy = 100000; r.Stars = 3;
            // A huge result completes every daily mission that a single campaign win can complete.
            foreach (var m in daily)
                if (m.Kind != MissionKind.WinSeasonOps && (m.Kind != MissionKind.PlayLevels || m.Target <= 1) && (m.Kind != MissionKind.WinLevels || m.Target <= 1)
                    && (m.Kind != MissionKind.EarnStars || m.Target <= 3))
                    expectedMissionXp += m.Xp;

            var gain = Seasons.RecordResult(p, ref r, now);
            Assert.GreaterOrEqual(gain.MissionXp, expectedMissionXp);
            Assert.AreEqual(Seasons.XpFor(r) + gain.MissionXp, gain.Xp);
            int xpAfterFirst = p.season.xp;

            var r2 = r;
            var gain2 = Seasons.RecordResult(p, ref r2, now);
            int doneBefore = gain.MissionsCompleted;
            Assert.AreEqual(xpAfterFirst + gain2.Xp, p.season.xp);
            for (int i = 0; i < daily.Length; i++)
                if (p.missions.dailyDone[i]) Assert.AreEqual(daily[i].Target, p.missions.daily[i], "progress capped at the target");
            Assert.GreaterOrEqual(doneBefore, 1);
        }

        // ------------------------------------------------------------------ persistence

        [Test]
        public void SeasonState_SurvivesTheSaveFile()
        {
            var p = Fresh();
            Seasons.Refresh(p, D(2026, 12, 20));
            p.season.xp = 1234;
            p.season.claimed[0] = true;
            p.season.opStars[2] = 2;
            Seasons.Refresh(p, D(2027, 1, 1));
            p.season.xp = 50;
            p.missions.weekly[1] = 9;

            var copy = JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(p));
            copy.EnsureSize(LevelCatalog.Count);
            Assert.AreEqual("2027-01", copy.season.id);
            Assert.AreEqual(50, copy.season.xp);
            Assert.AreEqual("2026-12", copy.prevSeason.id);
            Assert.AreEqual(1234, copy.prevSeason.xp);
            Assert.IsTrue(copy.prevSeason.claimed[0]);
            Assert.AreEqual(2, copy.prevSeason.opStars[2]);
            Assert.AreEqual(9, copy.missions.weekly[1]);
            Assert.AreEqual(1, copy.seasonHistory.Length);
            Assert.AreEqual(Seasons.TierFor(1234), copy.seasonHistory[0].tier);
        }

        [Test]
        public void OldSaves_WithoutSeasons_StartTheCurrentSeason()
        {
            var json = "{\"coins\":500,\"unlockedLevel\":7,\"currentLevel\":7}";
            var p = JsonUtility.FromJson<PlayerProfile>(json);
            p.season = null; p.prevSeason = null; p.missions = null; p.seasonHistory = null;
            p.EnsureSize(LevelCatalog.Count);
            Seasons.Refresh(p, D(2026, 12, 30));
            Assert.AreEqual("2026-12", p.season.id);
            Assert.AreEqual(Seasons.Tiers, p.season.claimed.Length);
            Assert.AreEqual(Seasons.OpCount, p.season.opStars.Length);
            Assert.AreEqual(Seasons.DailyCount, p.missions.daily.Length);
            Assert.AreEqual(500, p.coins);
        }
    }
}

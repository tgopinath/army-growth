using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace ArmyGrowth.Tests
{
    /// <summary>Raid simulation, base rules, league maths, monthly reset, city ranking and the REST client (fake server).</summary>
    public class ArenaTests
    {
        static List<BasePiece> Starter => BaseRules.TryDecode(BaseRules.Starter, out var p) ? p : null;
        static readonly RaidParams P60 = new RaidParams { Seed = 42, Troops = 60, Dps = 6000 };

        /// <summary>Scripted steering: weaves across the road.</summary>
        static int Weave(int tick) => ((tick / 90) % 3 - 1) * 12;

        /// <summary>Test bot: picks the lane with the fewest blockers and traps ahead and the most lures.</summary>
        internal static int Bot(RaidSim sim)
        {
            int best = RaidSim.LaneOf(sim.X), bestScore = int.MinValue;
            for (int lane = 0; lane < BaseRules.Cols; lane++)
            {
                int score = -Math.Abs(lane - RaidSim.LaneOf(sim.X));
                foreach (var p in sim.Pieces)
                {
                    int dz = RaidSim.RowZ(p.Row) - sim.Z;
                    if (p.Col != lane || dz < 0 || dz > 20000) continue;
                    if (p.IsLure) score += 6;
                    else if (p.Kind == PieceKind.Minus || p.Kind == PieceKind.Divide || p.Kind == PieceKind.Mine) score -= 6;
                }
                foreach (var s in sim.Structures)
                    if (s.Alive && !s.IsHq && s.Col == lane && s.Z - sim.Z > -1000 && s.Z - sim.Z < 20000) score -= 8;
                if (score > bestScore) { bestScore = score; best = lane; }
            }
            return RaidSim.ColX(best) / RaidSim.LaneQ;
        }

        static RaidOutcome RunLive(IList<BasePiece> pieces, RaidParams p, Func<RaidSim, int> steer, RaidInputs record, List<uint> hashes = null)
        {
            var sim = new RaidSim(pieces, p);
            while (!sim.Finished)
            {
                int input = steer(sim);
                record?.Record(sim.Tick, input);
                sim.Step(input);
                hashes?.Add(sim.StateHash());
            }
            return sim.Outcome();
        }

        // ------------------------------------------------------------------ determinism

        [Test]
        public void Raid_SameBaseParamsAndInputs_GiveTheSameResultEveryStep()
        {
            var h1 = new List<uint>();
            var h2 = new List<uint>();
            var a = RunLive(Starter, P60, s => Weave(s.Tick), null, h1);
            var b = RunLive(Starter, P60, s => Weave(s.Tick), null, h2);
            CollectionAssert.AreEqual(h1, h2);
            Assert.AreEqual(a.Hash, b.Hash);
            Assert.AreEqual(a.Stars, b.Stars);
            Assert.AreEqual(a.Destruction, b.Destruction);
            Assert.Greater(a.Ticks, 100);
        }

        [Test]
        public void Raid_ReplayFromEncodedInputs_ReproducesTheLiveRaid()
        {
            foreach (var steer in new Func<RaidSim, int>[] { s => Weave(s.Tick), Bot, s => 0, s => (s.Tick * 7919) % 33 - 16 })
            {
                var rec = new RaidInputs();
                var live = RunLive(Starter, P60, steer, rec);
                string text = rec.Encode();
                Assert.LessOrEqual(text.Length, RaidInputs.MaxLength);
                Assert.IsTrue(RaidInputs.TryDecode(text, out var back));
                var replay = RaidSim.Run(Starter, P60, back, live.Ticks);
                Assert.AreEqual(live.Hash, replay.Hash);
                Assert.AreEqual(live.Stars, replay.Stars);
                Assert.AreEqual(live.Destruction, replay.Destruction);
                Assert.AreEqual(live.Survivors, replay.Survivors);
            }
        }

        [Test]
        public void Raid_IsFrameRateIndependent()
        {
            // The runner only decides how many fixed steps to take per frame; the result must not depend on frame times.
            uint Play(float[] frames)
            {
                var sim = new RaidSim(Starter, P60);
                float acc = 0f;
                int f = 0;
                while (!sim.Finished)
                {
                    acc += frames[f++ % frames.Length];
                    while (acc >= RaidRunner.StepSeconds && !sim.Finished) { acc -= RaidRunner.StepSeconds; sim.Step(Weave(sim.Tick)); }
                }
                return sim.Outcome().Hash;
            }
            uint at60 = Play(new[] { 1f / 60f });
            Assert.AreEqual(at60, Play(new[] { 1f / 30f }));
            Assert.AreEqual(at60, Play(new[] { 1f / 24f, 0.05f, 0.004f, 1f / 144f }));
        }

        [Test]
        public void Raid_RetreatEndsAtThatTick_AndTheReplayStopsThereToo()
        {
            var sim = new RaidSim(Starter, P60);
            var rec = new RaidInputs();
            while (sim.Tick < 400) { rec.Record(sim.Tick, Weave(sim.Tick)); sim.Step(Weave(sim.Tick)); }
            sim.Retreat();
            var o = sim.Outcome();
            Assert.IsTrue(sim.Finished);
            Assert.AreEqual(400, o.Ticks);
            RaidInputs.TryDecode(rec.Encode(), out var back);
            Assert.AreEqual(o.Hash, RaidSim.Run(Starter, P60, back, o.Ticks).Hash);
        }

        [Test]
        public void Raid_DifferentInputsOrSeedsChangeTheOutcomeHash()
        {
            var a = RunLive(Starter, P60, s => Weave(s.Tick), null);
            var b = RunLive(Starter, P60, s => -Weave(s.Tick), null);
            var c = RunLive(Starter, new RaidParams { Seed = 43, Troops = 60, Dps = 6000 }, s => Weave(s.Tick), null);
            Assert.AreNotEqual(a.Hash, b.Hash);
            Assert.AreNotEqual(a.Hash, c.Hash);
        }

        [Test]
        public void Raid_SimulationStateHasNoFloatingPoint()
        {
            // Floats can differ between CPUs/runtimes; the simulation keeps to integers so replays match everywhere.
            var types = new[] { typeof(RaidSim), typeof(RaidSim.Structure), typeof(RaidSim.Guard), typeof(RaidSim.Shell), typeof(DetRng), typeof(RaidParams), typeof(BasePiece), typeof(RaidOutcome), typeof(RaidInputs) };
            foreach (var t in types)
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    Assert.IsFalse(f.FieldType == typeof(float) || f.FieldType == typeof(double) || f.FieldType == typeof(decimal), $"{t.Name}.{f.Name} is {f.FieldType.Name}");
        }

        [Test]
        public void Raid_GoldenResult_IsStableAcrossBuilds()
        {
            // Pinned result for a fixed raid: if this changes, stored replays stop verifying (bump the layout format instead).
            var o = RunLive(Starter, P60, s => Weave(s.Tick), null);
            Assert.AreEqual(GoldenHash, o.Hash, $"stars {o.Stars} pct {o.Destruction} ticks {o.Ticks} survivors {o.Survivors}");
            Assert.AreEqual(3, o.Stars);
            Assert.AreEqual(669, o.Ticks);
            Assert.AreEqual(26, o.Survivors);
        }

        const uint GoldenHash = 3753551984u;

        [Test]
        public void DetRng_IsTheSameSequenceForTheSameSeed()
        {
            var a = new DetRng(7);
            var b = new DetRng(7);
            for (int i = 0; i < 1000; i++) Assert.AreEqual(a.Next(), b.Next());
            var r = new DetRng(9);
            for (int i = 0; i < 1000; i++) Assert.That(r.Range(-3, 5), Is.InRange(-3, 5));
        }

        [Test]
        public void ISqrt_IsExact()
        {
            for (long n = 0; n < 5000; n++)
            {
                int s = RaidSim.ISqrt(n);
                Assert.LessOrEqual((long)s * s, n);
                Assert.Greater((long)(s + 1) * (s + 1), n);
            }
            var rng = new DetRng(3);
            for (int i = 0; i < 2000; i++)
            {
                long n = (long)rng.Next() * 1000;
                long s = RaidSim.ISqrt(n);
                Assert.IsTrue(s * s <= n && (s + 1) * (s + 1) > n, n.ToString());
            }
        }

        // ------------------------------------------------------------------ gameplay rules

        [Test]
        public void Raid_GatesApplyOnceInTheirLane()
        {
            var pieces = new List<BasePiece> { new BasePiece(PieceKind.Plus, 2, 0, 2), new BasePiece(PieceKind.Times, 0, 1, 2), new BasePiece(PieceKind.Minus, 2, 2, 1) };
            var sim = new RaidSim(pieces, new RaidParams { Seed = 1, Troops = 20, Dps = 3000 });
            while (sim.Z < RaidSim.RowZ(3)) sim.Step(0); // centre lane: +10 then -5; the ×2 is in lane 0
            Assert.AreEqual(25, sim.Count);
        }

        [Test]
        public void Raid_WallBlocksItsLane_UntilShotDown_AndTheCrowdCanSteerAround()
        {
            var pieces = new List<BasePiece> { new BasePiece(PieceKind.Wall, 2, 0, 3) };
            var sim = new RaidSim(pieces, new RaidParams { Seed = 1, Troops = 10, Dps = 500 });
            for (int i = 0; i < 300; i++) sim.Step(0);
            Assert.LessOrEqual(sim.Z, RaidSim.RowZ(0) - RaidSim.StopGap);
            Assert.IsTrue(sim.Halted);
            for (int i = 0; i < 200; i++) sim.Step(8);
            Assert.Greater(sim.Z, RaidSim.RowZ(0));
        }

        [Test]
        public void Raid_TurretShellsCanBeDodged()
        {
            var pieces = new List<BasePiece> { new BasePiece(PieceKind.Turret, 4, 5, 3) };
            int Survivors(Func<RaidSim, int> steer)
            {
                var sim = new RaidSim(pieces, new RaidParams { Seed = 5, Troops = 60, Dps = 500 });
                int hold = 0;
                while (sim.Z < RaidSim.RowZ(5) + 5000 && !sim.Finished) { int s = steer(sim); if (s != int.MinValue) hold = s; sim.Step(hold); }
                return sim.Count;
            }
            int still = Survivors(s => 0);
            // Watch the marks: when a shell is coming down near the crowd, run 4.5 m away from it.
            int dodging = Survivors(s =>
            {
                foreach (var sh in s.Shells)
                    if (Math.Abs(sh.X - s.X) < 3000) return RaidSim.Clamp((sh.X > 0 ? sh.X - 4500 : sh.X + 4500) / RaidSim.LaneQ, -16, 16);
                return int.MinValue;
            });
            Assert.Less(still, 60, "standing in the line of fire costs soldiers");
            Assert.Greater(dodging, still, "moving sideways dodges shells");
        }

        [Test]
        public void Raid_StarsFollowDestructionAndHq()
        {
            Assert.AreEqual(0, RaidSim.StarsFor(49, false));
            Assert.AreEqual(1, RaidSim.StarsFor(50, false));
            Assert.AreEqual(1, RaidSim.StarsFor(10, true));
            Assert.AreEqual(2, RaidSim.StarsFor(80, true));
            Assert.AreEqual(3, RaidSim.StarsFor(100, true));
        }

        [Test]
        public void Raid_StarterBase_IsBeatableBySteeringWell()
        {
            var p = RaidParams.FromLoadout(Loadout.Default, 11);
            var smart = RunLive(Starter, p, Bot, null);
            var dumb = RunLive(Starter, p, s => 0, null);
            UnityEngine.Debug.Log($"[ArenaTests] starter: bot {smart.Stars}* {smart.Destruction}% left {smart.Survivors}; straight {dumb.Stars}* {dumb.Destruction}% left {dumb.Survivors}");
            Assert.GreaterOrEqual(smart.Stars, 2, "a new player can win against the starter base");
            Assert.GreaterOrEqual(smart.Survivors, dumb.Survivors, "steering around traps keeps more soldiers");
        }

        [Test]
        public void Raid_TimeLimitEndsTheRaid()
        {
            var walls = new List<BasePiece>();
            for (int r = 0; r < BaseRules.Rows; r++) walls.Add(new BasePiece(PieceKind.Wall, 2, r, 3));
            var sim = new RaidSim(walls, new RaidParams { Seed = 1, Troops = 10, Dps = 500 });
            while (!sim.Finished) sim.Step(0);
            Assert.AreEqual(RaidSim.MaxTicks, sim.Tick);
            Assert.Greater(sim.Count, 0);
        }

        // ------------------------------------------------------------------ base validation

        [Test]
        public void Base_StarterIsValid_AndRoundTrips()
        {
            Assert.IsTrue(BaseRules.IsValid(BaseRules.Starter));
            Assert.AreEqual("1:S112P312W232G142M351T061D272W181W381T491", BaseRules.Starter, "also used by the rules tests");
            Assert.LessOrEqual(BaseRules.TotalCost(Starter), BaseRules.Budget);
            var shuffled = Starter.AsEnumerable().Reverse().ToList();
            Assert.AreEqual(BaseRules.Starter, BaseRules.Encode(shuffled), "encoding is canonical");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("2:W001")]
        [TestCase("1:W00")]
        [TestCase("1:Q001")]
        [TestCase("1:W501")]
        [TestCase("1:W0a1")]
        [TestCase("1:W000")]
        [TestCase("1:W007")]
        public void Base_MalformedStringsAreRejected(string s)
        {
            Assert.IsFalse(BaseRules.IsValid(s));
        }

        [Test]
        public void Base_RulesRejectBadLayouts()
        {
            List<BasePiece> L(params BasePiece[] p) => p.ToList();
            Assert.IsNotNull(BaseRules.Validate(L(new BasePiece(PieceKind.Wall, 0, 0, 1), new BasePiece(PieceKind.Mine, 0, 0, 1))), "overlap");
            Assert.IsNotNull(BaseRules.Validate(L(new BasePiece(PieceKind.Wall, 0, 0, 1), new BasePiece(PieceKind.Wall, 1, 0, 1),
                new BasePiece(PieceKind.Wall, 2, 0, 1), new BasePiece(PieceKind.Turret, 3, 0, 1))), "a row needs an opening");
            Assert.IsNotNull(BaseRules.Validate(Enumerable.Range(0, 5).Select(i => new BasePiece(PieceKind.Turret, i % 2, i, 1)).ToList()), "turret cap");
            Assert.IsNotNull(BaseRules.Validate(Enumerable.Range(0, 4).Select(i => new BasePiece(PieceKind.Plus, 0, i, 1)).ToList()), "lure cap");
            Assert.IsNotNull(BaseRules.Validate(Enumerable.Range(0, 7).Select(i => new BasePiece(PieceKind.Wall, 1, i, 3)).ToList()), "budget");
            Assert.IsNotNull(BaseRules.Validate(L(new BasePiece(PieceKind.Divide, 0, 0, 1))), "÷1");
            Assert.IsNotNull(BaseRules.Validate(L(new BasePiece(PieceKind.Times, 0, 0, 3))), "×3");
            Assert.IsNotNull(BaseRules.Validate(L(new BasePiece(PieceKind.Wall, 5, 0, 1))), "off grid");
            var many = new List<BasePiece>();
            for (int i = 0; i < 31; i++) many.Add(new BasePiece(PieceKind.Mine, i % 5, i / 5 % 10, 1));
            Assert.IsNotNull(BaseRules.Validate(many), "piece cap");
            Assert.IsNull(BaseRules.Validate(new List<BasePiece>()), "an empty base is allowed (just weak)");
        }

        [Test]
        public void Base_TrainingBasesAreAlwaysValid()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var b = ArenaService.TrainingBase(seed, seed * 17);
                Assert.IsTrue(BaseRules.IsValid(b.Layout), b.Layout);
                Assert.IsTrue(b.Practice);
            }
        }

        [Test]
        public void Base_EncodedLengthFitsTheDatabaseCap()
        {
            var full = new List<BasePiece>();
            for (int i = 0; i < BaseRules.MaxPieces; i++) full.Add(new BasePiece(PieceKind.Plus, i % 5, i / 5, 1));
            Assert.LessOrEqual(BaseRules.Encode(full).Length, BaseRules.MaxLength);
            Assert.AreEqual(122, BaseRules.MaxLength);
        }

        // ------------------------------------------------------------------ league maths

        [Test]
        public void League_TiersByTrophies()
        {
            Assert.AreEqual("Bronze", League.TierFor(0).Name);
            Assert.AreEqual("Bronze", League.TierFor(399).Name);
            Assert.AreEqual("Silver", League.TierFor(400).Name);
            Assert.AreEqual("Gold", League.TierFor(800).Name);
            Assert.AreEqual("Crystal", League.TierFor(1200).Name);
            Assert.AreEqual("Master", League.TierFor(1600).Name);
            Assert.AreEqual("Champion", League.TierFor(2000).Name);
            Assert.AreEqual("Legend", League.TierFor(2600).Name);
            Assert.AreEqual("Legend", League.TierFor(99999).Name);
            League.Range(1, out int min, out int max);
            Assert.AreEqual(400, min);
            Assert.AreEqual(799, max);
            for (int i = 1; i < League.Tiers.Length; i++) Assert.Greater(League.Tiers[i].RewardCoins, League.Tiers[i - 1].RewardCoins);
        }

        [Test]
        public void League_TrophyChangesStayInsideTheRulesBounds()
        {
            for (int a = 0; a <= 4000; a += 137)
                for (int d = 0; d <= 4000; d += 151)
                    for (int st = 0; st <= 3; st++)
                    {
                        int dt = League.AttackDelta(a, d, st), ddt = League.DefenseDelta(a, d, st);
                        if (st == 0)
                        {
                            Assert.That(dt, Is.InRange(-League.MaxLoss, -League.MinLoss));
                            Assert.That(ddt, Is.InRange(3, 18));
                            // the database check (integer division truncates, hence +14): -dt*15 <= 314 + a - d, or -dt <= 5
                            Assert.IsTrue(-dt * 15 <= 314 + a - d || -dt <= 5, $"a {a} d {d} dt {dt}");
                        }
                        else
                        {
                            Assert.That(dt, Is.InRange(5, League.MaxWin));
                            Assert.AreEqual(-dt, ddt);
                            // the database check (+11 for truncating division): dt*48 <= (371 + d - a)*(st+1) + 36, or dt*4 <= 10*(st+1) + 3
                            Assert.IsTrue(dt * 48 <= (371 + d - a) * (st + 1) + 36 || dt * 4 <= 10 * (st + 1) + 3, $"a {a} d {d} st {st} dt {dt}");
                        }
                        Assert.That(League.Loot(d, st), Is.InRange(0, League.MaxLoot));
                    }
            Assert.Greater(League.AttackDelta(500, 900, 3), League.AttackDelta(900, 500, 3), "beating a stronger player pays more");
            Assert.Greater(League.AttackDelta(500, 500, 3), League.AttackDelta(500, 500, 1));
            Assert.AreEqual(0, League.Loot(2000, 0));
            Assert.AreEqual(0, League.Apply(10, -30));
        }

        [Test]
        public void League_MonthlyReset_HalvesAboveTheFloor()
        {
            Assert.AreEqual(0, League.MonthlyReset(0));
            Assert.AreEqual(399, League.MonthlyReset(399));
            Assert.AreEqual(400, League.MonthlyReset(400));
            Assert.AreEqual(600, League.MonthlyReset(800));
            Assert.AreEqual(1500, League.MonthlyReset(2600));
            for (int t = 0; t < 5000; t += 7) Assert.IsTrue(League.MonthlyReset(t) <= 400 || League.MonthlyReset(t) * 2 <= t + 400, "rules: t*2 <= prev + 400");
        }

        [Test]
        public void League_RollTo_ResetsOncePerMonth_AndQueuesTheReward()
        {
            var a = new ArenaState { trophies = 1300, leagueSeason = "2026-12" };
            Assert.AreEqual("", a.RollTo("2026-12", out _));
            Assert.AreEqual("2026-12", a.RollTo("2027-01", out int ended));
            Assert.AreEqual(1300, ended);
            Assert.AreEqual(850, a.trophies);
            Assert.AreEqual("2026-12", a.rewardSeason);
            Assert.AreEqual(1300, a.rewardTrophies);
            Assert.AreEqual("", a.RollTo("2026-11", out _), "clock going back changes nothing");
            Assert.AreEqual(850, a.trophies);
            a.RollTo("2027-04", out _);
            Assert.LessOrEqual(a.trophies, 400, "a break of more than a month starts at most at the floor");
        }

        [Test]
        public void League_RewardIsPaidOnce_SkinOrCoinsIfOwned()
        {
            var p = Fresh();
            p.arena.trophies = 2100;
            p.arena.leagueSeason = "2026-12";
            p.arena.RollTo("2027-01", out _);
            Assert.AreEqual("2026-12", LeagueRewards.Pending(p, "2027-01"));
            int before = p.coins;
            var g = LeagueRewards.Claim(p, "2026-12", p.arena.rewardTrophies);
            Assert.IsTrue(g.Ok);
            Assert.AreEqual(League.Tiers[5].RewardSkin, g.Skin);
            Assert.IsTrue(p.skinsOwned[g.Skin]);
            Assert.AreEqual(before + League.Tiers[5].RewardCoins, p.coins);
            Assert.IsFalse(LeagueRewards.Claim(p, "2026-12", 2100).Ok);
            Assert.AreEqual("", LeagueRewards.Pending(p, "2027-01"));
            var g2 = LeagueRewards.Claim(p, "2027-01", 2100);
            Assert.AreEqual(-1, g2.Skin, "skin already owned");
            Assert.Greater(g2.Coins, League.Tiers[5].RewardCoins, "coins instead");
        }

        [Test]
        public void League_SeasonAndWeekIdsAreUtc()
        {
            var monday = new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc);
            long w = League.WeekId(monday);
            Assert.AreEqual(w, League.WeekId(monday.AddDays(6).AddHours(23)));
            Assert.AreEqual(w - 1, League.WeekId(monday.AddMilliseconds(-1)));
            Assert.AreEqual(monday, League.WeekStartUtc(w));
            Assert.AreEqual(DayOfWeek.Monday, League.WeekStartUtc(w + 5).DayOfWeek);
            Assert.AreEqual("2026-12", League.SeasonId(new DateTime(2026, 12, 31, 23, 59, 0, DateTimeKind.Utc)));
            Assert.AreEqual("2027-01", League.SeasonId(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.AreEqual("2026-12", League.PreviousSeasonId("2027-01"));
            long ms = League.ToMs(monday);
            Assert.IsTrue(w * League.WeekMs + League.WeekZeroMs <= ms && ms < (w + 1) * League.WeekMs + League.WeekZeroMs, "same formula as the rules");
        }

        // ------------------------------------------------------------------ city clash

        [Test]
        public void City_RankingSortsByScore_TiesShareARank()
        {
            var ranked = Cities.Rank(new Dictionary<string, long> { { "chennai", 300 }, { "mumbai", 500 }, { "delhi", 300 }, { "atlantis", 900 }, { "pune", 0 } });
            Assert.AreEqual(3, ranked.Count, "unknown cities and zero scores are dropped");
            Assert.AreEqual("mumbai", ranked[0].City);
            Assert.AreEqual(1, ranked[0].Rank);
            Assert.AreEqual(2, ranked[1].Rank);
            Assert.AreEqual(2, ranked[2].Rank);
            Assert.AreEqual("chennai", ranked[1].City, "ties list by name");
            Assert.AreEqual(2, Cities.RankOf(ranked, "delhi"));
            Assert.AreEqual(0, Cities.RankOf(ranked, "pune"));
        }

        [Test]
        public void City_ScoreIsTheSumOfMembersWeeklyWins()
        {
            Assert.AreEqual(0, Cities.ScoreGain(0, -20));
            Assert.AreEqual(25, Cities.ScoreGain(2, 25));
            var a = new ArenaState();
            a.AddWeek(100, 25);
            a.AddWeek(100, 0);
            a.AddWeek(100, 10);
            Assert.AreEqual(35, a.WeekTrophies(100));
            a.AddWeek(101, 5);
            Assert.AreEqual(5, a.WeekTrophies(101));
            Assert.AreEqual(0, a.WeekTrophies(100));
        }

        [Test]
        public void City_ListIsWellFormed()
        {
            Assert.GreaterOrEqual(Cities.All.Count(c => c.India), 30);
            Assert.GreaterOrEqual(Cities.All.Count(c => !c.India), 25);
            var ids = new HashSet<string>();
            foreach (var c in Cities.All)
            {
                Assert.IsTrue(ids.Add(c.Id), "duplicate " + c.Id);
                Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(c.Id, "^[a-z]{2,16}$"), c.Id);
            }
        }

        [Test]
        public void CallSigns_AreStableAndMatchTheRulesPattern()
        {
            Assert.AreEqual(CallSigns.For("abc"), CallSigns.For("abc"));
            for (int i = 0; i < 300; i++)
                Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(CallSigns.For("uid" + i), "^[A-Za-z]{2,10} [A-Za-z]{2,10} [0-9]{2}$"));
        }

        // ------------------------------------------------------------------ JSON

        [Test]
        public void Json_RoundTrips()
        {
            string text = "{\"a\":1,\"b\":[true,false,null,\"x\\\"y\\n\"],\"c\":{\"d\":-2.5e3},\"e\":\"\\u00e9\"}";
            var v = Json.Parse(text);
            Assert.AreEqual(1, Json.Int(v, "a"));
            Assert.AreEqual(-2500, Json.Int(Json.Get(v, "c"), "d"));
            Assert.AreEqual("é", Json.Str(v, "e"));
            Assert.AreEqual(text.Replace("-2.5e3", "-2500").Replace("\\u00e9", "é"), Json.Write(v));
            Assert.IsFalse(Json.TryParse("{\"a\":", out _));
            Assert.IsNull(Json.Parse("null"));
        }

        // ------------------------------------------------------------------ REST client (fake server)

        [Test]
        public void Service_Connect_CreatesTheMonthsRatingFromLastMonth_AndPublishesTheBase()
        {
            var srv = new FakeRtdb();
            var p = Fresh();
            var svc = srv.Service(p, "u1");
            string prev = League.PreviousSeasonId(svc.Season);
            srv.Set($"ag_rating/{prev}/u1", new Dictionary<string, object> { { "t", 1600.0 } });
            string err = "pending";
            svc.Connect(e => err = e);
            Assert.IsNull(err);
            Assert.AreEqual(League.MonthlyReset(1600), svc.Trophies);
            Assert.AreEqual(League.MonthlyReset(1600), Json.Int(srv.Get($"ag_rating/{svc.Season}/u1"), "t"));
            Assert.AreEqual(prev, Json.Str(srv.Get($"ag_rating/{svc.Season}/u1"), "p"));
            var b = srv.Get("ag_bases/u1");
            Assert.AreEqual(1, Json.Int(b, "v"));
            Assert.AreEqual(BaseRules.Starter, Json.Str(b, "l"));
            Assert.AreEqual(svc.Trophies, Json.Int(b, "t"));
            p.arena.baseLayout = "1:W001";
            svc.Publish(e => err = e);
            Assert.AreEqual(2, Json.Int(srv.Get("ag_bases/u1"), "v"), "a changed layout is the next version");
            svc.Publish(e => err = e);
            Assert.AreEqual(2, Json.Int(srv.Get("ag_bases/u1"), "v"), "republishing the same layout keeps the version");
        }

        [Test]
        public void Service_CommitRaid_WritesEverythingInOneMultiPathUpdate()
        {
            var srv = new FakeRtdb();
            var attacker = Fresh();
            attacker.arena.city = "chennai";
            var svc = srv.Service(attacker, "att");
            svc.Connect(_ => { });
            var target = new BaseInfo { Uid = "def", Name = "Iron Wolf 11", Layout = BaseRules.Starter, Version = 3, Trophies = 0 };
            var rec = new RaidInputs();
            var o = RunLive(Starter, P60, Bot, rec);
            Assert.IsTrue(o.Won, "bot should win the starter base");
            string err = "pending";
            ArenaService.CommitResult res = default;
            svc.CommitRaid(target, P60, rec, o, (e, r) => { err = e; res = r; });
            Assert.IsNull(err);
            var patch = srv.Patches.First(x => x.ContainsKey("ag_raids/att_def_3"));
            CollectionAssert.IsSupersetOf(patch.Keys, new[] { "ag_raids/att_def_3", "ag_def/def/att_def_3", "ag_rl/att", $"ag_rating/{svc.Season}/att/t", $"ag_rating/{svc.Season}/att/lr", "ag_bases/att/t" });
            var raid = RaidRecord.From("att_def_3", srv.Get("ag_raids/att_def_3"));
            Assert.IsTrue(raid.Verify(out _), "the stored raid replays to the same result");
            Assert.AreEqual(League.AttackDelta(0, 0, o.Stars), raid.Delta);
            Assert.AreEqual(res.NewTrophies, Json.Int(srv.Get($"ag_rating/{svc.Season}/att"), "t"));
            Assert.AreEqual(res.Delta, Json.Int(srv.Get($"ag_city/{svc.Week}/chennai"), "s"), "city score gets the win");
            Assert.IsTrue(attacker.arena.HasRaided("def_3"));
            Assert.AreEqual(1, Json.Int(srv.Get("ag_rl/att"), "n"));
        }

        [Test]
        public void Service_CityScore_RetriesWhenAnotherWriteWins()
        {
            var srv = new FakeRtdb();
            var p = Fresh();
            p.arena.city = "pune";
            var svc = srv.Service(p, "a1");
            svc.Connect(_ => { });
            srv.FailCityPatches = 1; // first city write is refused (stale score)
            var rec = new RaidInputs();
            var o = RunLive(Starter, P60, Bot, rec);
            svc.CommitRaid(new BaseInfo { Uid = "d1", Name = "X", Layout = BaseRules.Starter, Version = 1, Trophies = 0 }, P60, rec, o, (e, r) => { });
            Assert.AreEqual(League.AttackDelta(0, 0, o.Stars), Json.Int(srv.Get($"ag_city/{svc.Week}/pune"), "s"));
        }

        [Test]
        public void Service_SettleDefenses_ReplaysAppliesTrophiesOnce_AndRefusesBadClaims()
        {
            var srv = new FakeRtdb();
            var def = Fresh();
            var svc = srv.Service(def, "def");
            srv.Set($"ag_rating/{svc.Season}/def", new Dictionary<string, object> { { "t", 500.0 }, { "n", "A B 10" }, { "c", "" } });
            svc.Connect(_ => { });
            Assert.AreEqual(500, svc.Trophies);

            // An honest raid and a forged one (claims 3 stars it never earned).
            var pp = RaidParams.FromLoadout(Loadout.Default, 11);
            var rec = new RaidInputs();
            var o = RunLive(Starter, pp, Bot, rec);
            if (o.Stars == 3) Assert.Inconclusive("bot got 3 stars; the forged claim would be true");
            void Store(string id, int stars, int ddt)
            {
                var r = new RaidRecord
                {
                    Id = id, Attacker = id.Split('_')[0], Defender = "def", Version = 1, Season = svc.Season, Stars = stars, Pct = o.Destruction, Hq = o.HqDestroyed,
                    DefDelta = ddt, Layout = BaseRules.Starter, Inputs = rec.Encode(), EndTick = o.Ticks, Seed = pp.Seed, Troops = pp.Troops, Dps = pp.Dps, Hash = o.Hash
                };
                var j = r.ToJson();
                j["ts"] = 1000.0;
                srv.Set("ag_raids/" + id, j);
                srv.Set($"ag_def/def/{id}", new Dictionary<string, object> { { "an", "X Y 10" }, { "st", stars }, { "pct", o.Destruction }, { "dt", ddt }, { "l", 0 }, { "s", svc.Season }, { "ts", 1000.0 } });
            }
            Store("honest_def_1", o.Stars, -20);
            Store("forger_def_1", 3, -40);

            var log = new List<DefenseEntry>();
            svc.LoadDefenses((l, e) => log = l);
            Assert.AreEqual(2, log.Count);
            ArenaService.SettleResult res = default;
            svc.SettleDefenses((r, e) => res = r);
            Assert.AreEqual(2, res.Settled);
            Assert.AreEqual(1, res.Disputed);
            Assert.AreEqual(480, svc.Trophies, "only the verified raid costs trophies");
            Assert.AreEqual(true, srv.Get("ag_dapplied/def/honest_def_1"));
            Assert.AreEqual(false, srv.Get("ag_dapplied/def/forger_def_1"));
            Assert.AreEqual(2 * League.LostDefenseCoins, def.coins);
            svc.SettleDefenses((r, e) => res = r);
            Assert.AreEqual(0, res.Settled, "each raid is settled once");
            Assert.AreEqual(480, svc.Trophies);
        }

        [Test]
        public void Service_Boards_SortAndRank_AndAreCached()
        {
            var srv = new FakeRtdb();
            var svc = srv.Service(Fresh(), "me");
            svc.Connect(_ => { });
            srv.Set($"ag_rating/{svc.Season}/x", new Dictionary<string, object> { { "t", 450.0 }, { "n", "X" }, { "c", "goa" } });
            srv.Set($"ag_rating/{svc.Season}/y", new Dictionary<string, object> { { "t", 700.0 }, { "n", "Y" }, { "c", "" } });
            srv.Set($"ag_rating/{svc.Season}/z", new Dictionary<string, object> { { "t", 450.0 }, { "n", "Z" }, { "c", "" } });
            List<BoardRow> rows = null;
            svc.LoadBoard(1, (r, e) => rows = r);
            Assert.AreEqual(new[] { "y", "x", "z" }, rows.Select(r => r.Uid).ToArray());
            Assert.AreEqual(new[] { 1, 2, 2 }, rows.Select(r => r.Rank).ToArray());
            int gets = srv.Gets;
            svc.LoadBoard(1, (r, e) => rows = r);
            Assert.AreEqual(gets, srv.Gets, "boards are cached (no polling)");
        }

        static PlayerProfile Fresh()
        {
            var p = new PlayerProfile();
            p.EnsureSize(LevelCatalog.Count);
            return p;
        }

        /// <summary>In-memory Realtime Database + auth for the client tests (no rules: those are tested on the emulator in Node).</summary>
        internal sealed class FakeRtdb : IHttp
        {
            readonly Dictionary<string, object> root = new Dictionary<string, object>();
            public readonly List<Dictionary<string, object>> Patches = new List<Dictionary<string, object>>();
            public int Gets, FailCityPatches;
            string nextUid = "u";
            float clock;

            public ArenaService Service(PlayerProfile p, string uid)
            {
                nextUid = uid;
                return new ArenaService(OnlineConfig.Local("fake"), this, null, () => p, () => clock);
            }

            static string[] Split(string path) => path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);

            public object Get(string path)
            {
                object cur = root;
                foreach (var k in Split(path))
                    if (!(cur is Dictionary<string, object> d) || !d.TryGetValue(k, out cur)) return null;
                return cur;
            }

            public void Set(string path, object value)
            {
                var parts = Split(path);
                var d = root;
                for (int i = 0; i < parts.Length - 1; i++)
                {
                    if (!d.TryGetValue(parts[i], out var next) || !(next is Dictionary<string, object> nd)) { nd = new Dictionary<string, object>(); d[parts[i]] = nd; }
                    d = nd;
                }
                if (value == null) d.Remove(parts[parts.Length - 1]);
                else d[parts[parts.Length - 1]] = Normalize(value);
            }

            static object Normalize(object v)
            {
                switch (v)
                {
                    case int i: return (double)i;
                    case long l: return (double)l;
                    case Dictionary<string, object> d when d.ContainsKey(".sv"): return 1.7e12;
                    case Dictionary<string, object> d:
                        var o = new Dictionary<string, object>();
                        foreach (var kv in d) o[kv.Key] = Normalize(kv.Value);
                        return o;
                    default: return v;
                }
            }

            public void Send(string method, string url, string body, Action<HttpResult> done)
            {
                if (url.Contains("accounts:signUp"))
                {
                    done(new HttpResult { Status = 200, Text = Json.Write(new Dictionary<string, object> { { "localId", nextUid }, { "idToken", "tok" }, { "refreshToken", "ref" }, { "expiresIn", "3600" } }) });
                    return;
                }
                var u = new Uri(url);
                string path = u.AbsolutePath.Substring(0, u.AbsolutePath.Length - ".json".Length).Trim('/');
                var q = u.Query.TrimStart('?').Split('&').Where(s => s.Contains("=")).ToDictionary(s => s.Split('=')[0], s => Uri.UnescapeDataString(s.Split('=')[1]));
                switch (method)
                {
                    case "GET":
                    {
                        Gets++;
                        var v = Get(path);
                        if (q.ContainsKey("orderBy") && v is Dictionary<string, object> d)
                        {
                            string key = (string)Json.Parse(q["orderBy"]);
                            double lo = q.ContainsKey("startAt") ? double.Parse(q["startAt"], CultureInfo.InvariantCulture) : double.MinValue;
                            double hi = q.ContainsKey("endAt") ? double.Parse(q["endAt"], CultureInfo.InvariantCulture) : double.MaxValue;
                            var f = new Dictionary<string, object>();
                            foreach (var kv in d)
                            {
                                double x = Json.Get(kv.Value, key) is double dd ? dd : double.MinValue;
                                if (x >= lo && x <= hi) f[kv.Key] = kv.Value;
                            }
                            v = f;
                        }
                        done(new HttpResult { Status = 200, Text = Json.Write(v) });
                        return;
                    }
                    case "PUT":
                        Set(path, Json.Parse(body));
                        done(new HttpResult { Status = 200, Text = body });
                        return;
                    case "PATCH":
                    {
                        var upd = (Dictionary<string, object>)Json.Parse(body);
                        if (FailCityPatches > 0 && upd.Keys.Any(k => k.StartsWith("ag_city/")))
                        {
                            FailCityPatches--;
                            done(new HttpResult { Status = 401, Text = "{\"error\":\"Permission denied\"}" });
                            return;
                        }
                        Patches.Add(upd);
                        foreach (var kv in upd) Set((path.Length > 0 ? path + "/" : "") + kv.Key, kv.Value);
                        done(new HttpResult { Status = 200, Text = body });
                        return;
                    }
                }
                done(new HttpResult { Status = 400 });
            }
        }
    }
}

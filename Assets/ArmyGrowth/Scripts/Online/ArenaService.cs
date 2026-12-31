using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>A base someone published (or a local training base when offline).</summary>
    public sealed class BaseInfo
    {
        public string Uid = "", Name = "", City = "", Layout = "", Season = "";
        public int Version, Trophies;
        public bool Practice;
        public string Key => Uid + "_" + Version;
    }

    public sealed class DefenseEntry
    {
        public string RaidId = "", AttackerName = "", Season = "";
        public int Stars, Pct, Delta, Loot;
        public long Ts;
    }

    public sealed class BoardRow
    {
        public string Uid = "", Name = "", City = "";
        public int Trophies, Rank;
    }

    /// <summary>One raid as stored at ag_raids/{attacker}_{defender}_{baseVersion}: enough to replay it anywhere.</summary>
    public sealed class RaidRecord
    {
        public string Id = "", Attacker = "", Defender = "", Season = "", City = "", AttackerName = "", DefenderName = "", Layout = "", Inputs = "";
        public int Version, Stars, Pct, Delta, DefDelta, AttackerTrophies, DefenderTrophies, Loot, EndTick, Seed, Troops, Dps;
        public bool Hq;
        public long Week, Ts;
        public uint Hash;

        public RaidParams Params => new RaidParams { Seed = Seed, Troops = Troops, Dps = Dps };

        public Dictionary<string, object> ToJson() => new Dictionary<string, object>
        {
            { "a", Attacker }, { "d", Defender }, { "v", Version }, { "s", Season }, { "w", Week }, { "c", City },
            { "an", AttackerName }, { "dn", DefenderName }, { "st", Stars }, { "pct", Pct }, { "hq", Hq },
            { "dt", Delta }, { "ddt", DefDelta }, { "atr", AttackerTrophies }, { "dtr", DefenderTrophies }, { "l", Loot },
            { "b", Layout }, { "r", Inputs }, { "e", EndTick }, { "sd", Seed }, { "tr", Troops }, { "dps", Dps },
            { "h", (long)Hash }, { "ts", Rtdb.ServerTime }
        };

        public static RaidRecord From(string id, object o)
        {
            if (Json.Obj(o) == null) return null;
            return new RaidRecord
            {
                Id = id, Attacker = Json.Str(o, "a"), Defender = Json.Str(o, "d"), Version = Json.Int(o, "v"), Season = Json.Str(o, "s"),
                Week = Json.Long(o, "w"), City = Json.Str(o, "c"), AttackerName = Json.Str(o, "an"), DefenderName = Json.Str(o, "dn"),
                Stars = Json.Int(o, "st"), Pct = Json.Int(o, "pct"), Hq = Json.Bool(o, "hq"), Delta = Json.Int(o, "dt"), DefDelta = Json.Int(o, "ddt"),
                AttackerTrophies = Json.Int(o, "atr"), DefenderTrophies = Json.Int(o, "dtr"), Loot = Json.Int(o, "l"), Layout = Json.Str(o, "b"),
                Inputs = Json.Str(o, "r"), EndTick = Json.Int(o, "e"), Seed = Json.Int(o, "sd"), Troops = Json.Int(o, "tr"), Dps = Json.Int(o, "dps"),
                Hash = (uint)Json.Long(o, "h"), Ts = Json.Long(o, "ts")
            };
        }

        /// <summary>Re-runs the raid from its inputs and checks the stored stars, destruction, HQ and state hash.</summary>
        public bool Verify(out RaidOutcome outcome)
        {
            outcome = default;
            if (!BaseRules.TryDecode(Layout, out var pieces) || BaseRules.Validate(pieces) != null) return false;
            if (!RaidInputs.TryDecode(Inputs, out var inputs)) return false;
            outcome = RaidSim.Run(pieces, Params, inputs, EndTick);
            return outcome.Stars == Stars && outcome.Destruction == Pct && outcome.HqDestroyed == Hq && outcome.Hash == Hash;
        }
    }

    /// <summary>
    /// Everything online for the Arena, over REST (no SDK, no server code): guest sign-in, the player's
    /// rating for the month, publishing the base, finding opponents, committing raids (one multi-path
    /// write the database rules check as a whole), settling defenses after replaying them, the league
    /// boards and the city ranking. Reads happen only when a screen asks (no polling) and boards are
    /// cached for a few minutes.
    /// </summary>
    public sealed class ArenaService
    {
        public enum Status { Offline, Connecting, Ready, Error }

        const float BoardCacheSeconds = 300f;

        readonly FirebaseGuest guest;
        readonly Rtdb db;
        readonly Func<PlayerProfile> profile;
        readonly Func<float> clock;

        public Status State { get; private set; } = Status.Offline;
        public string LastError { get; private set; } = "";
        public string Uid => guest.Uid;
        public string Name => CallSigns.For(guest.Uid);
        public int Trophies { get; private set; }
        public bool HasBase { get; private set; }
        public string BaseSeason { get; private set; } = "";
        public int BaseVersion { get; private set; }
        public Rtdb Db => db;
        /// <summary>Raised whenever trophies, the base or the connection state change (menu chip, screens).</summary>
        public event Action Changed;

        readonly Dictionary<int, (float at, List<BoardRow> rows)> boards = new Dictionary<int, (float, List<BoardRow>)>();
        (float at, long week, List<Cities.Entry> rows) cityBoard = (-1e9f, -1, null);
        string serverLayout;

        public ArenaService(OnlineConfig cfg, IHttp http, string guestFile, Func<PlayerProfile> profile, Func<float> clock = null)
        {
            this.profile = profile;
            this.clock = clock ?? (() => Time.realtimeSinceStartup);
            guest = new FirebaseGuest(cfg, http, guestFile);
            db = new Rtdb(cfg, http, guest);
        }

        PlayerProfile P => profile();
        public DateTime UtcNow => db.UtcNow;
        public string Season => League.SeasonId(UtcNow);
        public long Week => League.WeekId(UtcNow);
        public bool Ready => State == Status.Ready;

        void Fail(string what, HttpResult r, Action<string> done)
        {
            LastError = r.Status == 0 ? "You're offline" : $"{what} failed ({r.Status})";
            if (r.Status == 0) State = Status.Offline;
            Debug.LogWarning($"[Arena] {what}: {r.Status} {r.Error} {r.Text}");
            Changed?.Invoke();
            done?.Invoke(LastError);
        }

        // ------------------------------------------------------------------ connect

        /// <summary>Signs in, makes sure this month's rating and the published base exist. Callback: null or an error.</summary>
        public void Connect(Action<string> done)
        {
            State = Status.Connecting;
            Debug.Log("[Arena] connecting");
            Changed?.Invoke();
            Debug.Log("[Arena] ensure guest");
            guest.Ensure(err =>
            {
                Debug.Log("[Arena] guest: " + (err ?? "ok " + guest.Uid));
                if (err != null)
                {
                    Debug.LogWarning("[Arena] sign-in: " + err);
                    State = Status.Offline;
                    LastError = "You're offline";
                    Changed?.Invoke();
                    done?.Invoke(err);
                    return;
                }
                EnsureRating(e1 =>
                {
                    if (e1 != null) { State = Status.Error; done?.Invoke(e1); return; }
                    EnsureBase(e2 =>
                    {
                        if (e2 != null) { State = Status.Error; done?.Invoke(e2); return; }
                        State = Status.Ready;
                        LastError = "";
                        Changed?.Invoke();
                        done?.Invoke(null);
                    });
                });
            });
        }

        string RatingPath(string season, string uid) => $"ag_rating/{season}/{uid}";

        void EnsureRating(Action<string> done)
        {
            string s = Season;
            var a = P.arena;
            a.RollTo(s, out _);
            db.Get(RatingPath(s, Uid), null, (r, v) =>
            {
                if (!r.Ok) { Fail("Rating", r, done); return; }
                if (v != null) { SetTrophies(Json.Int(v, "t")); done(null); return; }
                // First visit this month: carry last month over (halved above 400), as the rules allow.
                string prev = League.PreviousSeasonId(s);
                db.Get(RatingPath(prev, Uid) + "/t", null, (r2, pv) =>
                {
                    if (!r2.Ok) { Fail("Rating", r2, done); return; }
                    int start = pv is double d ? League.MonthlyReset((int)d) : Math.Min(League.ResetFloor, a.trophies);
                    var rec = new Dictionary<string, object> { { "t", start }, { "n", Name }, { "c", a.city ?? "" } };
                    if (pv is double) rec["p"] = prev;
                    db.Put(RatingPath(s, Uid), rec, (r3, _) =>
                    {
                        if (!r3.Ok) { Fail("New season rating", r3, done); return; }
                        SetTrophies(start);
                        done(null);
                    });
                });
            });
        }

        void SetTrophies(int t)
        {
            Trophies = Math.Max(0, t);
            var a = P.arena;
            a.trophies = Trophies;
            a.leagueSeason = Season;
            a.bestTrophies = Math.Max(a.bestTrophies, Trophies);
            Changed?.Invoke();
        }

        void EnsureBase(Action<string> done)
        {
            db.Get("ag_bases/" + Uid, null, (r, v) =>
            {
                if (!r.Ok) { Fail("Base", r, done); return; }
                HasBase = v != null;
                BaseVersion = Json.Int(v, "v");
                BaseSeason = Json.Str(v, "s");
                serverLayout = v != null ? Json.Str(v, "l") : null;
                var a = P.arena;
                bool stale = v == null || serverLayout != a.baseLayout || Json.Int(v, "t") != Trophies || BaseSeason != Season || Json.Str(v, "c") != (a.city ?? "");
                if (!stale) { a.baseVersion = BaseVersion; a.publishedLayout = a.baseLayout; done(null); return; }
                Publish(done);
            });
        }

        /// <summary>Publishes the profile's base layout. A changed layout is a new version (each version can be raided once per raider).</summary>
        public void Publish(Action<string> done)
        {
            var a = P.arena;
            if (!BaseRules.IsValid(a.baseLayout)) { done?.Invoke("Base layout is not valid"); return; }
            int v = !HasBase ? 1 : serverLayout != a.baseLayout ? BaseVersion + 1 : BaseVersion;
            var rec = new Dictionary<string, object>
            {
                { "v", v }, { "l", a.baseLayout }, { "t", Trophies }, { "s", Season }, { "n", Name }, { "c", a.city ?? "" }, { "ts", Rtdb.ServerTime }
            };
            db.Put("ag_bases/" + Uid, rec, (r, _) =>
            {
                if (!r.Ok) { Fail("Publishing your base", r, done); return; }
                HasBase = true;
                BaseVersion = v;
                BaseSeason = Season;
                serverLayout = a.baseLayout;
                a.baseVersion = v;
                a.publishedLayout = a.baseLayout;
                Changed?.Invoke();
                done?.Invoke(null);
            });
        }

        // ------------------------------------------------------------------ opponents

        /// <summary>Real players' bases near your trophies (closest first, valid layouts only, never your own or one you already raided).</summary>
        public void FindOpponents(Action<List<BaseInfo>, string> done)
        {
            Search(League.MatchWindow, list =>
            {
                if (list == null) { done(null, LastError); return; }
                if (list.Count >= 3) { done(list, null); return; }
                Search(League.MatchWindow * 4, wide => done(wide ?? list, wide == null ? LastError : null));
            });
        }

        void Search(int window, Action<List<BaseInfo>> done)
        {
            int t = Trophies;
            db.Get("ag_bases", Rtdb.Query("t", Math.Max(0, t - window), t + window, limitFirst: 40), (r, v) =>
            {
                if (!r.Ok) { Fail("Finding opponents", r, null); done(null); return; }
                var list = new List<BaseInfo>();
                if (Json.Obj(v) != null)
                    foreach (var kv in Json.Obj(v))
                    {
                        var b = new BaseInfo
                        {
                            Uid = kv.Key, Name = Json.Str(kv.Value, "n"), City = Json.Str(kv.Value, "c"), Layout = Json.Str(kv.Value, "l"),
                            Season = Json.Str(kv.Value, "s"), Version = Json.Int(kv.Value, "v"), Trophies = Json.Int(kv.Value, "t")
                        };
                        if (b.Uid == Uid || b.Version < 1 || !BaseRules.IsValid(b.Layout) || P.arena.HasRaided(b.Key)) continue;
                        list.Add(b);
                    }
                list.Sort((x, y) =>
                {
                    int c = Math.Abs(x.Trophies - t).CompareTo(Math.Abs(y.Trophies - t));
                    return c != 0 ? c : string.CompareOrdinal(x.Uid, y.Uid);
                });
                done(list);
            });
        }

        /// <summary>A local base to practise on when offline or when nobody is in range (no trophies, no loot).</summary>
        public static BaseInfo TrainingBase(int seed, int trophies)
        {
            var rng = new DetRng(seed);
            int budget = Math.Min(BaseRules.Budget, 18 + 3 * League.TierIndex(trophies));
            var pieces = new List<BasePiece>();
            var kinds = new[] { PieceKind.Wall, PieceKind.Turret, PieceKind.Mine, PieceKind.Garrison, PieceKind.Minus, PieceKind.Divide, PieceKind.Plus, PieceKind.Times };
            for (int attempt = 0; attempt < 200 && pieces.Count < 16; attempt++)
            {
                var k = kinds[rng.Range(0, kinds.Length - 1)];
                var p = new BasePiece(k, rng.Range(0, BaseRules.Cols - 1), rng.Range(0, BaseRules.Rows - 1),
                    rng.Range(BaseRules.MinValue(k), BaseRules.MaxValue(k)));
                pieces.Add(p);
                if (BaseRules.Validate(pieces) != null || BaseRules.TotalCost(pieces) > budget) pieces.RemoveAt(pieces.Count - 1);
            }
            return new BaseInfo { Uid = "training", Name = "Training Camp", Layout = BaseRules.Encode(pieces), Version = 1, Trophies = trophies, Practice = true };
        }

        // ------------------------------------------------------------------ raids

        public struct CommitResult
        {
            public int Delta, Loot, NewTrophies, CityGain;
            public string RaidId;
        }

        public static string RaidId(string attacker, string defender, int version) => $"{attacker}_{defender}_{version}";

        /// <summary>
        /// Saves a finished raid in one multi-path write: the raid record (with its replay), the defender's
        /// log entry, the rate-limit stamp, your new trophies and your base's trophy mirror. Then adds the
        /// trophies to your city's weekly score (retried if another player's write got there first).
        /// If the defender's trophies changed while you raided, the trophy maths is redone once with the new value.
        /// </summary>
        public void CommitRaid(BaseInfo target, RaidParams p, RaidInputs inputs, RaidOutcome o, Action<string, CommitResult> done) =>
            CommitRaid(target, p, inputs, o, done, true);

        void CommitRaid(BaseInfo target, RaidParams p, RaidInputs inputs, RaidOutcome o, Action<string, CommitResult> done, bool mayRetry)
        {
            var a = P.arena;
            string s = Season, id = RaidId(Uid, target.Uid, target.Version);
            int dt = League.AttackDelta(Trophies, target.Trophies, o.Stars);
            int ddt = League.DefenseDelta(Trophies, target.Trophies, o.Stars);
            int loot = League.Loot(target.Trophies, o.Stars);
            int newT = League.Apply(Trophies, dt);
            long nowMs = League.ToMs(UtcNow);
            long day = League.DayId(nowMs), week = League.WeekId(nowMs);
            var rec = new RaidRecord
            {
                Id = id, Attacker = Uid, Defender = target.Uid, Version = target.Version, Season = s, Week = week, City = a.city ?? "",
                AttackerName = Name, DefenderName = target.Name, Stars = o.Stars, Pct = o.Destruction, Hq = o.HqDestroyed,
                Delta = dt, DefDelta = ddt, AttackerTrophies = Trophies, DefenderTrophies = target.Trophies, Loot = loot,
                Layout = target.Layout, Inputs = inputs.Encode(), EndTick = o.Ticks, Seed = p.Seed, Troops = p.Troops, Dps = p.Dps, Hash = o.Hash
            };
            db.Get("ag_rl/" + Uid, null, (r0, rl) =>
            {
                if (!r0.Ok) { Fail("Saving the raid", r0, e => done(e, default)); return; }
                int n = Json.Long(rl, "d", -1) == day ? Json.Int(rl, "n") + 1 : 1;
                var upd = new Dictionary<string, object>
                {
                    { "ag_raids/" + id, rec.ToJson() },
                    { $"ag_def/{target.Uid}/{id}", new Dictionary<string, object> { { "an", Name }, { "st", o.Stars }, { "pct", o.Destruction }, { "dt", ddt }, { "l", loot }, { "s", s }, { "ts", Rtdb.ServerTime } } },
                    { "ag_rl/" + Uid, new Dictionary<string, object> { { "t", Rtdb.ServerTime }, { "d", day }, { "n", n } } },
                    { RatingPath(s, Uid) + "/t", newT },
                    { RatingPath(s, Uid) + "/lr", id },
                };
                if (HasBase) { upd["ag_bases/" + Uid + "/t"] = newT; upd["ag_bases/" + Uid + "/s"] = s; }
                db.Patch("", upd, (r, _) =>
                {
                    if (!r.Ok)
                    {
                        if (mayRetry && r.Status != 0)
                        {
                            // Maybe the defender's trophies moved meanwhile: same base version → redo the maths.
                            db.Get("ag_bases/" + target.Uid, null, (rb, bv) =>
                            {
                                if (rb.Ok && Json.Int(bv, "v") == target.Version && Json.Str(bv, "l") == target.Layout && Json.Int(bv, "t") != target.Trophies)
                                {
                                    target.Trophies = Json.Int(bv, "t");
                                    CommitRaid(target, p, inputs, o, done, false);
                                }
                                else Fail("Saving the raid", r, e => done(e, default));
                            });
                            return;
                        }
                        Fail("Saving the raid", r, e => done(e, default));
                        return;
                    }
                    a.MarkRaided(target.Key);
                    SetTrophies(newT);
                    BaseSeason = s;
                    int gain = Cities.ScoreGain(o.Stars, dt);
                    a.AddWeek(week, gain);
                    var res = new CommitResult { Delta = dt, Loot = loot, NewTrophies = newT, RaidId = id, CityGain = gain };
                    boards.Clear();
                    if (gain > 0 && Cities.IsValid(a.city)) AddCityScore(week, a.city, id, gain, 4, err => { cityBoard.at = -1e9f; done(null, res); });
                    else done(null, res);
                });
            });
        }

        void AddCityScore(long week, string city, string raidId, int gain, int tries, Action<string> done)
        {
            string path = $"ag_city/{week}/{city}";
            db.Get(path + "/s", null, (r, v) =>
            {
                if (!r.Ok) { done("city"); return; }
                long old = v is double d ? (long)d : 0;
                var upd = new Dictionary<string, object>
                {
                    { path, new Dictionary<string, object> { { "s", old + gain }, { "lr", raidId } } },
                    { "ag_cityc/" + raidId, true }
                };
                db.Patch("", upd, (r2, _) =>
                {
                    if (r2.Ok) { done(null); return; }
                    if (tries > 1 && r2.Status != 0) AddCityScore(week, city, raidId, gain, tries - 1, done);
                    else done("city");
                });
            });
        }

        public void LoadRaid(string raidId, Action<RaidRecord, string> done)
        {
            db.Get("ag_raids/" + raidId, null, (r, v) =>
            {
                if (!r.Ok) { Fail("Loading the replay", r, e => done(null, e)); return; }
                var rec = RaidRecord.From(raidId, v);
                done(rec, rec == null ? "Replay not found" : null);
            });
        }

        // ------------------------------------------------------------------ defense log

        public List<DefenseEntry> Defenses { get; private set; } = new List<DefenseEntry>();

        public void LoadDefenses(Action<List<DefenseEntry>, string> done)
        {
            db.Get("ag_def/" + Uid, Rtdb.Query("ts", limitLast: 30), (r, v) =>
            {
                if (!r.Ok) { Fail("Defense log", r, e => done(null, e)); return; }
                var list = new List<DefenseEntry>();
                if (Json.Obj(v) != null)
                    foreach (var kv in Json.Obj(v))
                        list.Add(new DefenseEntry
                        {
                            RaidId = kv.Key, AttackerName = Json.Str(kv.Value, "an"), Season = Json.Str(kv.Value, "s"), Stars = Json.Int(kv.Value, "st"),
                            Pct = Json.Int(kv.Value, "pct"), Delta = Json.Int(kv.Value, "dt"), Loot = Json.Int(kv.Value, "l"), Ts = Json.Long(kv.Value, "ts")
                        });
                list.Sort((x, y) => y.Ts.CompareTo(x.Ts));
                Defenses = list;
                Changed?.Invoke();
                done(list, null);
            });
        }

        public struct SettleResult { public int Settled, Coins, TrophyChange, Disputed; }

        /// <summary>
        /// For each new defense: replays it to check the raider's claim, applies the trophy change to your
        /// rating (this month's raids only; a replay that doesn't reproduce the result is marked disputed
        /// and costs nothing) and pays the consolation coins. Each raid is settled once.
        /// </summary>
        public void SettleDefenses(Action<SettleResult, string> done)
        {
            var todo = new List<DefenseEntry>();
            foreach (var d in Defenses) if (!P.arena.IsSettled(d.RaidId)) todo.Add(d);
            todo.Sort((x, y) => x.Ts.CompareTo(y.Ts));
            var res = new SettleResult();
            if (todo.Count == 0) { done(res, null); return; }
            db.Get("ag_dapplied/" + Uid, null, (r, applied) =>
            {
                if (!r.Ok) { Fail("Defense log", r, e => done(res, e)); return; }
                SettleNext(todo, 0, Json.Obj(applied) ?? new Dictionary<string, object>(), res, done);
            });
        }

        void SettleNext(List<DefenseEntry> todo, int i, Dictionary<string, object> applied, SettleResult res, Action<SettleResult, string> done)
        {
            if (i >= todo.Count) { Changed?.Invoke(); done(res, null); return; }
            var d = todo[i];
            var a = P.arena;
            void Paid(bool held)
            {
                int coins = held ? League.HeldDefenseCoins : League.LostDefenseCoins;
                P.coins += coins;
                P.coinsEarned += coins;
                if (held) a.defensesHeld++; else a.defensesLost++;
                a.MarkSettled(d.RaidId);
                res.Settled++;
                res.Coins += coins;
                SettleNext(todo, i + 1, applied, res, done);
            }
            if (applied.ContainsKey(d.RaidId) || d.Season != Season) { Paid(d.Stars == 0); return; }
            LoadRaid(d.RaidId, (rec, err) =>
            {
                if (rec == null) { done(res, err); return; }
                bool ok = rec.Defender == Uid && rec.Verify(out _);
                var upd = new Dictionary<string, object> { { $"ag_dapplied/{Uid}/{d.RaidId}", ok } };
                int newT = Trophies;
                if (ok)
                {
                    newT = League.Apply(Trophies, rec.DefDelta);
                    upd[RatingPath(Season, Uid) + "/t"] = newT;
                    upd[RatingPath(Season, Uid) + "/lr"] = d.RaidId;
                    if (HasBase) { upd["ag_bases/" + Uid + "/t"] = newT; upd["ag_bases/" + Uid + "/s"] = Season; }
                }
                else res.Disputed++;
                db.Patch("", upd, (r, _) =>
                {
                    if (!r.Ok) { Fail("Settling a defense", r, e => done(res, e)); return; }
                    if (ok) { res.TrophyChange += newT - Trophies; SetTrophies(newT); }
                    Paid(rec.Stars == 0);
                });
            });
        }

        // ------------------------------------------------------------------ boards

        /// <summary>Top 100 of a league this month (highest first). Cached for 5 minutes.</summary>
        public void LoadBoard(int tier, Action<List<BoardRow>, string> done, bool force = false)
        {
            if (!force && boards.TryGetValue(tier, out var c) && clock() - c.at < BoardCacheSeconds) { done(c.rows, null); return; }
            League.Range(tier, out int min, out int max);
            db.Get("ag_rating/" + Season, Rtdb.Query("t", min, max, limitLast: 100), (r, v) =>
            {
                if (!r.Ok) { Fail("League board", r, e => done(null, e)); return; }
                var rows = new List<BoardRow>();
                if (Json.Obj(v) != null)
                    foreach (var kv in Json.Obj(v))
                        rows.Add(new BoardRow { Uid = kv.Key, Name = Json.Str(kv.Value, "n"), City = Json.Str(kv.Value, "c"), Trophies = Json.Int(kv.Value, "t") });
                rows.Sort((x, y) => x.Trophies != y.Trophies ? y.Trophies.CompareTo(x.Trophies) : string.CompareOrdinal(x.Uid, y.Uid));
                for (int i = 0; i < rows.Count; i++) rows[i].Rank = i > 0 && rows[i - 1].Trophies == rows[i].Trophies ? rows[i - 1].Rank : i + 1;
                boards[tier] = (clock(), rows);
                done(rows, null);
            });
        }

        /// <summary>This week's city ranking. Cached for 5 minutes.</summary>
        public void LoadCityBoard(Action<List<Cities.Entry>, string> done, bool force = false)
        {
            long w = Week;
            if (!force && cityBoard.rows != null && cityBoard.week == w && clock() - cityBoard.at < BoardCacheSeconds) { done(cityBoard.rows, null); return; }
            db.Get("ag_city/" + w, null, (r, v) =>
            {
                if (!r.Ok) { Fail("City ranking", r, e => done(null, e)); return; }
                var scores = new Dictionary<string, long>();
                if (Json.Obj(v) != null) foreach (var kv in Json.Obj(v)) scores[kv.Key] = Json.Long(kv.Value, "s");
                var ranked = Cities.Rank(scores);
                cityBoard = (clock(), w, ranked);
                done(ranked, null);
            });
        }

        /// <summary>Joins a city (once per week). Updates the player record, this month's rating and the base.</summary>
        public void SetCity(string city, Action<string> done)
        {
            if (!Cities.IsValid(city)) { done("Unknown city"); return; }
            var a = P.arena;
            long w = Week;
            if (!string.IsNullOrEmpty(a.city) && a.city != city && a.cityWeek == w) { done("You can change city once a week"); return; }
            var upd = new Dictionary<string, object>
            {
                { "ag_players/" + Uid, new Dictionary<string, object> { { "n", Name }, { "c", city }, { "w", w } } },
                { RatingPath(Season, Uid) + "/c", city },
            };
            if (HasBase) upd["ag_bases/" + Uid + "/c"] = city;
            db.Patch("", upd, (r, _) =>
            {
                if (!r.Ok) { Fail("Joining the city", r, done); return; }
                if (a.city != city) a.cityWeek = w;
                a.city = city;
                cityBoard.at = -1e9f;
                Changed?.Invoke();
                done(null);
            });
        }
    }
}

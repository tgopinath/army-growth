using System;
using System.Collections.Generic;
using System.Text;

namespace ArmyGrowth
{
    // =====================================================================================
    // Base layout: what a defender places on the 5 x 10 grid in front of their HQ.
    // =====================================================================================

    /// <summary>Kinds of base pieces. Letters are the layout-string codes (also checked by the database rules).</summary>
    public enum PieceKind
    {
        Wall = 0,      // 'W' blocks its cell, levels 1-3 (hit points)
        Turret = 1,    // 'T' blocks its cell and lobs shells at the crowd, levels 1-3
        Mine = 2,      // 'M' explodes when the crowd runs over it
        Garrison = 3,  // 'G' a squad of defenders that charges the crowd, size 1-5
        Minus = 4,     // 'S' red gate: -5 .. -40 soldiers, value 1-6
        Divide = 5,    // 'D' red gate: ÷2 or ÷3
        Plus = 6,      // 'P' lure gate: +5 .. +30, value 1-4 (free, max 3 lures)
        Times = 7      // 'X' lure gate: ×2 (free, max 3 lures)
    }

    public struct BasePiece
    {
        public PieceKind Kind;
        public int Col;   // 0..4 (left to right)
        public int Row;   // 0..9 (first row met to last)
        public int Value; // level / size / gate value code

        public BasePiece(PieceKind kind, int col, int row, int value) { Kind = kind; Col = col; Row = row; Value = value; }

        public bool Blocks => Kind == PieceKind.Wall || Kind == PieceKind.Turret;
        public bool IsGate => Kind >= PieceKind.Minus;
        public bool IsLure => Kind == PieceKind.Plus || Kind == PieceKind.Times;
    }

    /// <summary>
    /// Pure rules for base layouts: the compact string format stored online, the points budget, and
    /// validation (run before publishing and again by every raider before playing a downloaded base).
    /// Format: "1:" then 4 characters per piece: kind letter, column 0-4, row 0-9, value 1-6.
    /// </summary>
    public static class BaseRules
    {
        public const int Cols = 5;
        public const int Rows = 10;
        public const int Budget = 40;
        public const int MaxPieces = 30;
        public const int MaxTurrets = 4;
        public const int MaxLures = 3;
        public const int MaxBlockingPerRow = 3;
        public const string Prefix = "1:";
        public const int MaxLength = 2 + MaxPieces * 4; // 122, same cap as the database rules
        const string Codes = "WTMGSDPX";

        public static char Code(PieceKind k) => Codes[(int)k];

        public static int MaxValue(PieceKind k)
        {
            switch (k)
            {
                case PieceKind.Wall: case PieceKind.Turret: return 3;
                case PieceKind.Mine: return 1;
                case PieceKind.Garrison: return 5;
                case PieceKind.Minus: return 6;
                case PieceKind.Divide: return 3;
                case PieceKind.Plus: return 4;
                default: return 2; // Times: ×2 only
            }
        }

        public static int MinValue(PieceKind k) => k == PieceKind.Divide || k == PieceKind.Times ? 2 : 1;

        /// <summary>Points a piece costs from the <see cref="Budget"/>. Lure gates are free (they help the raider).</summary>
        public static int Cost(BasePiece p)
        {
            switch (p.Kind)
            {
                case PieceKind.Wall: return 2 * p.Value;
                case PieceKind.Turret: return 3 + 2 * p.Value;
                case PieceKind.Mine: return 2;
                case PieceKind.Garrison: return 2 + p.Value;
                case PieceKind.Minus: return 1 + (p.Value + 1) / 2;
                case PieceKind.Divide: return p.Value == 2 ? 4 : 6;
                default: return 0;
            }
        }

        public static int TotalCost(IList<BasePiece> pieces)
        {
            int c = 0;
            for (int i = 0; i < pieces.Count; i++) c += Cost(pieces[i]);
            return c;
        }

        // Gameplay values for a piece (shared by the simulation and the editor labels).
        public static int GateAmount(BasePiece p)
        {
            switch (p.Kind)
            {
                case PieceKind.Minus: return new[] { 5, 10, 15, 20, 30, 40 }[Clamp(p.Value, 1, 6) - 1];
                case PieceKind.Plus: return new[] { 5, 10, 20, 30 }[Clamp(p.Value, 1, 4) - 1];
                default: return p.Value;
            }
        }

        public static int GarrisonSize(int value) => 2 + 4 * Clamp(value, 1, 5);           // 6 .. 22
        public static int WallHp(int level) => new[] { 150, 260, 400 }[Clamp(level, 1, 3) - 1];
        public static int TurretHp(int level) => new[] { 220, 320, 450 }[Clamp(level, 1, 3) - 1];
        public static int TurretKills(int level) => new[] { 3, 5, 8 }[Clamp(level, 1, 3) - 1];
        public const int HqHp = 900;

        public static string Label(BasePiece p)
        {
            switch (p.Kind)
            {
                case PieceKind.Wall: return "WALL " + p.Value;
                case PieceKind.Turret: return "TURRET " + p.Value;
                case PieceKind.Mine: return "MINE";
                case PieceKind.Garrison: return GarrisonSize(p.Value) + " GUARDS";
                case PieceKind.Minus: return "-" + GateAmount(p);
                case PieceKind.Divide: return "÷" + p.Value;
                case PieceKind.Plus: return "+" + GateAmount(p);
                default: return "×" + p.Value;
            }
        }

        public static string Short(BasePiece p)
        {
            switch (p.Kind)
            {
                case PieceKind.Wall: return "W" + p.Value;
                case PieceKind.Turret: return "T" + p.Value;
                case PieceKind.Mine: return "M";
                case PieceKind.Garrison: return "G" + GarrisonSize(p.Value);
                default: return Label(p);
            }
        }

        static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;

        // ------------------------------------------------------------------ format

        public static string Encode(IList<BasePiece> pieces)
        {
            // Canonical order (row, then column) so equal layouts give equal strings and hashes.
            var sorted = new List<BasePiece>(pieces);
            sorted.Sort((a, b) => a.Row != b.Row ? a.Row.CompareTo(b.Row) : a.Col.CompareTo(b.Col));
            var sb = new StringBuilder(Prefix);
            foreach (var p in sorted)
                sb.Append(Code(p.Kind)).Append((char)('0' + p.Col)).Append((char)('0' + p.Row)).Append((char)('0' + p.Value));
            return sb.ToString();
        }

        /// <summary>Parses a layout string. Fails on any malformed piece (never throws).</summary>
        public static bool TryDecode(string s, out List<BasePiece> pieces)
        {
            pieces = new List<BasePiece>();
            if (s == null || !s.StartsWith(Prefix, StringComparison.Ordinal) || s.Length > MaxLength || (s.Length - Prefix.Length) % 4 != 0) return false;
            for (int i = Prefix.Length; i < s.Length; i += 4)
            {
                int k = Codes.IndexOf(s[i]);
                int c = s[i + 1] - '0', r = s[i + 2] - '0', v = s[i + 3] - '0';
                if (k < 0 || c < 0 || c >= Cols || r < 0 || r >= Rows || v < 1 || v > 6) return false;
                pieces.Add(new BasePiece((PieceKind)k, c, r, v));
            }
            return true;
        }

        /// <summary>Checks every rule. Returns null when the layout is valid, otherwise a player-facing reason.</summary>
        public static string Validate(IList<BasePiece> pieces)
        {
            if (pieces == null) return "No layout";
            if (pieces.Count > MaxPieces) return $"At most {MaxPieces} pieces";
            var used = new bool[Cols * Rows];
            var blocking = new int[Rows];
            int turrets = 0, lures = 0;
            foreach (var p in pieces)
            {
                if (p.Col < 0 || p.Col >= Cols || p.Row < 0 || p.Row >= Rows) return "A piece is off the grid";
                if (p.Value < MinValue(p.Kind) || p.Value > MaxValue(p.Kind)) return "A piece has an invalid level";
                int cell = p.Row * Cols + p.Col;
                if (used[cell]) return "Two pieces share a cell";
                used[cell] = true;
                if (p.Blocks) blocking[p.Row]++;
                if (p.Kind == PieceKind.Turret) turrets++;
                if (p.IsLure) lures++;
            }
            for (int r = 0; r < Rows; r++)
                if (blocking[r] > MaxBlockingPerRow) return $"Row {r + 1}: at most {MaxBlockingPerRow} walls or turrets (raiders need a way through)";
            if (turrets > MaxTurrets) return $"At most {MaxTurrets} turrets";
            if (lures > MaxLures) return $"At most {MaxLures} lure gates";
            int cost = TotalCost(pieces);
            if (cost > Budget) return $"Over budget: {cost} / {Budget} points";
            return null;
        }

        public static bool IsValid(string layout) => TryDecode(layout, out var p) && Validate(p) == null;

        /// <summary>The base every new player starts with (valid, 30 of 40 points).</summary>
        public static string Starter => Encode(new List<BasePiece>
        {
            new BasePiece(PieceKind.Minus, 1, 1, 2),
            new BasePiece(PieceKind.Plus, 3, 1, 2),
            new BasePiece(PieceKind.Wall, 2, 3, 2),
            new BasePiece(PieceKind.Garrison, 1, 4, 2),
            new BasePiece(PieceKind.Mine, 3, 5, 1),
            new BasePiece(PieceKind.Turret, 0, 6, 1),
            new BasePiece(PieceKind.Divide, 2, 7, 2),
            new BasePiece(PieceKind.Wall, 1, 8, 1),
            new BasePiece(PieceKind.Wall, 3, 8, 1),
            new BasePiece(PieceKind.Turret, 4, 9, 1),
        });
    }

    // =====================================================================================
    // Deterministic raid simulation
    // =====================================================================================

    /// <summary>xorshift32: same sequence on every device, runtime and CPU.</summary>
    public struct DetRng
    {
        uint s;
        public DetRng(int seed) { s = (uint)seed * 2654435761u ^ 0x9E3779B9u; if (s == 0) s = 1; }

        public uint Next()
        {
            s ^= s << 13;
            s ^= s >> 17;
            s ^= s << 5;
            return s;
        }

        /// <summary>Integer in [a, b] inclusive.</summary>
        public int Range(int a, int b) => b <= a ? a : a + (int)(Next() % (uint)(b - a + 1));
    }

    /// <summary>Everything the raider brings, fixed when the raid starts and stored with the replay.</summary>
    public struct RaidParams
    {
        public int Seed;
        /// <summary>Soldiers at the start (from the raider's upgrades).</summary>
        public int Troops;
        /// <summary>Damage per soldier per second in thousandths of a hit point.</summary>
        public int Dps;

        /// <summary>Converted once on the raider's device; only the resulting integers enter the simulation.</summary>
        public static RaidParams FromLoadout(Loadout l, int seed)
        {
            var w = GameConfig.Weapon(l.Weapon);
            double dps = w.Damage * w.FireRate * GameConfig.WeaponLevelMultiplier(l.WeaponLevel) * l.DamageMultiplier * l.FireRateMultiplier * 1.9;
            return new RaidParams
            {
                Seed = seed,
                Troops = Math.Max(10, Math.Min(RaidSim.MaxTroops, 20 + 4 * l.StartSoldiers)),
                Dps = (int)Math.Max(RaidSim.MinDps, Math.Min(RaidSim.MaxDps, Math.Round(dps * 1000.0)))
            };
        }
    }

    public enum RaidEventKind { Gate, Mine, ShellFired, ShellLanded, Destroyed, Clash }

    /// <summary>Something that happened this tick, for the view (sound, particles, pop-ups). Never feeds back into the sim.</summary>
    public struct RaidEvent
    {
        public RaidEventKind Kind;
        public int X, Z;      // millimetres
        public int Amount;    // soldiers gained/lost, or the target index
        public int Index;     // structure / piece index
    }

    public struct RaidOutcome
    {
        public int Stars;            // 0..3
        public int Destruction;      // 0..100 %
        public bool HqDestroyed;
        public int Survivors;
        public int Ticks;
        public uint Hash;
        public bool Won => Stars > 0;
    }

    /// <summary>
    /// The raid: a crowd runs up the road through a defender's base and attacks the HQ at the end.
    /// Integer-only (millimetres, ticks, thousandths of hit points), fixed 30 Hz step and a seeded
    /// xorshift RNG, so the same base + params + inputs give the same result bit for bit on every
    /// device. That is what lets the defender replay a raid and check its claimed result.
    /// </summary>
    public sealed class RaidSim
    {
        public const int TickHz = 30;
        public const int MaxTicks = 90 * TickHz;           // 90 s limit
        public const int MaxTroops = 400;
        public const int MinDps = 500, MaxDps = 40000;
        public const int RoadHalf = 4200;                   // crowd centre stays within ±4.2 m
        public const int LaneQ = 250;                       // steering input unit (mm)
        public const int MaxInput = 16;                     // ±16 x 250 mm = ±4 m
        public const int Speed = 210;                       // forward mm per tick (6.3 m/s)
        public const int SideSpeed = 330;                   // sideways mm per tick
        public const int StopGap = 1500;                    // halts this far in front of a blocking cell
        public const int HqLine = 114000;
        public const int HqZ = 120000;
        public const int Range = 16000;
        public const int ShellFlight = 30;
        public const int ShellRadius = 2200;
        public const int TurretCooldown = 54;
        public const int GuardHp = 5000;                    // mHP per garrison defender
        public const int TriggerDistance = 14000;

        public static int ColX(int col) => -4000 + 2000 * col;
        public static int RowZ(int row) => 24000 + 9000 * row;
        public static int LaneOf(int x) => Clamp((x + 5000) / 2000, 0, BaseRules.Cols - 1);

        public sealed class Structure
        {
            public int Index;      // piece index (-1 for the HQ)
            public PieceKind Kind;
            public int Col, Row, X, Z, Level;
            public int Hp, MaxHp;  // mHP
            public int Cooldown;
            public bool Alive => Hp > 0;
            public bool IsHq => Index < 0;
        }

        public sealed class Guard
        {
            public int Index, X, Z, Count, Start, Damage;
            public bool Triggered;
            public bool Alive => Count > 0;
        }

        public struct Shell
        {
            public int FromX, FromZ, X, Z, Land, Kills;
        }

        public readonly List<BasePiece> Pieces;
        public readonly RaidParams Params;
        public readonly List<Structure> Structures = new List<Structure>();
        public readonly List<Guard> Guards = new List<Guard>();
        public readonly List<Shell> Shells = new List<Shell>();
        public readonly List<RaidEvent> Events = new List<RaidEvent>();
        readonly bool[] pieceUsed;
        readonly int totalHp;
        DetRng rng;

        public int Tick { get; private set; }
        public int Count { get; private set; }
        public int Peak { get; private set; }
        public int X { get; private set; }
        public int Z { get; private set; }
        public int TargetIndex { get; private set; } = -1; // structure being shot (-2 - guard index for guards)
        public bool Halted { get; private set; }
        public bool Finished { get; private set; }
        public Structure Hq { get; }
        int damageAcc;
        int lastInput;

        public RaidSim(IList<BasePiece> pieces, RaidParams p)
        {
            Pieces = new List<BasePiece>(pieces);
            Params = p;
            Params.Troops = Clamp(p.Troops, 1, MaxTroops);
            Params.Dps = Clamp(p.Dps, MinDps, MaxDps);
            rng = new DetRng(p.Seed);
            pieceUsed = new bool[Pieces.Count];
            Count = Peak = Params.Troops;
            for (int i = 0; i < Pieces.Count; i++)
            {
                var bp = Pieces[i];
                if (bp.Blocks)
                {
                    int hp = (bp.Kind == PieceKind.Wall ? BaseRules.WallHp(bp.Value) : BaseRules.TurretHp(bp.Value)) * 1000;
                    Structures.Add(new Structure
                    {
                        Index = i, Kind = bp.Kind, Col = bp.Col, Row = bp.Row, X = ColX(bp.Col), Z = RowZ(bp.Row), Level = bp.Value,
                        Hp = hp, MaxHp = hp, Cooldown = bp.Kind == PieceKind.Turret ? 20 + rng.Range(0, 24) : 0
                    });
                }
                else if (bp.Kind == PieceKind.Garrison)
                {
                    int n = BaseRules.GarrisonSize(bp.Value);
                    Guards.Add(new Guard { Index = i, X = ColX(bp.Col), Z = RowZ(bp.Row), Count = n, Start = n });
                }
            }
            Hq = new Structure { Index = -1, Kind = PieceKind.Wall, Col = 2, Row = BaseRules.Rows, X = 0, Z = HqZ, Level = 1, Hp = BaseRules.HqHp * 1000, MaxHp = BaseRules.HqHp * 1000 };
            Structures.Add(Hq);
            foreach (var s in Structures) totalHp += s.MaxHp / 1000;
        }

        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;

        public static int ISqrt(long n)
        {
            if (n <= 0) return 0;
            long x = (long)Math.Sqrt(n); // only a starting guess: corrected below with integer maths
            while (x * x > n) x--;
            while ((x + 1) * (x + 1) <= n) x++;
            return (int)x;
        }

        public int Radius => Count <= 0 ? 0 : Math.Min(3500, 450 + 160 * ISqrt(Count));

        /// <summary>Advances one 1/30 s step. <paramref name="input"/> is the steering target in 250 mm units (-16..16).</summary>
        public void Step(int input)
        {
            Events.Clear();
            if (Finished) return;
            lastInput = Clamp(input, -MaxInput, MaxInput);
            Tick++;

            MoveCrowd();
            TriggerPieces();
            TickGuards();
            Shoot();
            TickTurrets();

            if (Count <= 0 || !Hq.Alive || Tick >= MaxTicks) Finished = true;
        }

        // ------------------------------------------------------------------ movement

        bool BlockedAt(int lane, int z)
        {
            foreach (var s in Structures)
            {
                if (!s.Alive || s.IsHq || s.Col != lane) continue;
                if (z >= s.Z - StopGap - 1 && z <= s.Z + 1000) return true;
            }
            return false;
        }

        void MoveCrowd()
        {
            // Sideways toward the steering target, never sliding into a blocked cell beside the crowd.
            int target = Clamp(lastInput * LaneQ, -RoadHalf, RoadHalf);
            int dx = Clamp(target - X, -SideSpeed, SideSpeed);
            int nx = X + dx;
            int lane = LaneOf(X), nlane = LaneOf(nx);
            if (nlane != lane && BlockedAt(nlane, Z))
                nx = nlane > lane ? ColX(lane) + 999 : ColX(lane) - 1000;
            X = Clamp(nx, -RoadHalf, RoadHalf);

            // Forward until the next blocking structure in this lane, or the HQ line.
            lane = LaneOf(X);
            int stop = Hq.Alive ? HqLine : int.MaxValue;
            foreach (var s in Structures)
            {
                if (!s.Alive || s.IsHq || s.Col != lane) continue;
                int line = s.Z - StopGap;
                if (line >= Z && line < stop) stop = line;
            }
            int nz = Math.Min(Z + Speed, stop);
            Halted = nz <= Z;
            int oldZ = Z;
            Z = Math.Max(Z, nz);

            // Gates in the crowd's lane whose row was crossed this step.
            for (int i = 0; i < Pieces.Count; i++)
            {
                var p = Pieces[i];
                if (!p.IsGate || pieceUsed[i] || p.Col != lane) continue;
                int rz = RowZ(p.Row);
                if (oldZ < rz && Z >= rz)
                {
                    pieceUsed[i] = true;
                    int before = Count;
                    Count = Clamp(ApplyGate(p, Count), 0, MaxTroops * 4);
                    Peak = Math.Max(Peak, Count);
                    Events.Add(new RaidEvent { Kind = RaidEventKind.Gate, X = ColX(p.Col), Z = rz, Amount = Count - before, Index = i });
                }
            }
        }

        public static int ApplyGate(BasePiece p, int count)
        {
            switch (p.Kind)
            {
                case PieceKind.Minus: return count - BaseRules.GateAmount(p);
                case PieceKind.Plus: return count + BaseRules.GateAmount(p);
                case PieceKind.Divide: return count / p.Value;
                case PieceKind.Times: return count * p.Value;
                default: return count;
            }
        }

        void TriggerPieces()
        {
            int r = Radius;
            for (int i = 0; i < Pieces.Count; i++)
            {
                var p = Pieces[i];
                if (p.Kind != PieceKind.Mine || pieceUsed[i]) continue;
                int mx = ColX(p.Col), mz = RowZ(p.Row);
                long reach = 1600 + r / 2;
                long ddx = X - mx, ddz = Z - mz;
                if (ddx * ddx + ddz * ddz > reach * reach) continue;
                pieceUsed[i] = true;
                int kills = Math.Min(Count, Math.Max(4, Count / 6));
                Count -= kills;
                Events.Add(new RaidEvent { Kind = RaidEventKind.Mine, X = mx, Z = mz, Amount = -kills, Index = i });
            }
        }

        // ------------------------------------------------------------------ garrisons

        void TickGuards()
        {
            int r = Radius;
            foreach (var g in Guards)
            {
                if (!g.Alive || Count <= 0) continue;
                if (!g.Triggered && Z >= g.Z - TriggerDistance) g.Triggered = true;
                if (!g.Triggered) continue;
                long ddx = X - g.X, ddz = Z - g.Z;
                int dist = ISqrt(ddx * ddx + ddz * ddz);
                int reach = r + 600 + 120 * ISqrt(g.Count);
                if (dist > reach)
                {
                    const int step = 240;
                    if (dist > 0)
                    {
                        g.X += (int)(ddx * step / dist);
                        g.Z += (int)(ddz * step / dist);
                    }
                    continue;
                }
                // Contact: soldiers and guards fall one for one.
                int trade = Math.Min(Math.Min(g.Count, Count), 1 + (g.Count + Count) / 40);
                g.Count -= trade;
                Count -= trade;
                Events.Add(new RaidEvent { Kind = RaidEventKind.Clash, X = g.X, Z = g.Z, Amount = -trade, Index = g.Index });
            }
        }

        // ------------------------------------------------------------------ shooting

        /// <summary>Picks a target (guards, the wall in the way, turrets, walls, HQ) and applies this tick's damage.</summary>
        void Shoot()
        {
            if (Count <= 0) { TargetIndex = -1; return; }
            damageAcc += Count * Params.Dps;
            int dmg = damageAcc / TickHz;
            damageAcc -= dmg * TickHz;

            // 1. The nearest charging guard squad in range.
            Guard bestGuard = null;
            long bestD = long.MaxValue;
            foreach (var g in Guards)
            {
                if (!g.Alive || !g.Triggered) continue;
                long d = Dist2(g.X, g.Z);
                if (d <= (long)Range * Range && d < bestD) { bestD = d; bestGuard = g; }
            }
            if (bestGuard != null)
            {
                TargetIndex = -2 - Guards.IndexOf(bestGuard);
                bestGuard.Damage += dmg;
                int killed = Math.Min(bestGuard.Count, bestGuard.Damage / GuardHp);
                if (killed > 0)
                {
                    bestGuard.Count -= killed;
                    bestGuard.Damage -= killed * GuardHp;
                    if (!bestGuard.Alive) bestGuard.Damage = 0;
                }
                return;
            }

            // 2-5. Structures: the one blocking this lane first, then turrets, walls and the HQ.
            int lane = LaneOf(X);
            Structure best = null;
            int bestRank = int.MaxValue;
            long bestDist = long.MaxValue;
            foreach (var s in Structures)
            {
                if (!s.Alive) continue;
                int dz = s.Z - Z;
                if (dz < -2000 || dz > Range) continue;
                int rank = s.IsHq ? 4 : (s.Col == lane && dz <= 8000) ? 1 : s.Kind == PieceKind.Turret ? 2 : 3;
                long d = Dist2(s.X, s.Z);
                if (rank < bestRank || (rank == bestRank && d < bestDist)) { best = s; bestRank = rank; bestDist = d; }
            }
            if (best == null) { TargetIndex = -1; return; }
            TargetIndex = Structures.IndexOf(best);
            best.Hp -= dmg;
            if (best.Hp <= 0)
            {
                best.Hp = 0;
                Events.Add(new RaidEvent { Kind = RaidEventKind.Destroyed, X = best.X, Z = best.Z, Index = best.Index, Amount = TargetIndex });
            }
        }

        long Dist2(int x, int z)
        {
            long dx = x - X, dz = z - Z;
            return dx * dx + dz * dz;
        }

        // ------------------------------------------------------------------ turrets

        void TickTurrets()
        {
            // Shells in flight land first (they were aimed earlier, so the crowd can dodge sideways).
            int r = Radius;
            for (int i = Shells.Count - 1; i >= 0; i--)
            {
                var sh = Shells[i];
                if (sh.Land > Tick) continue;
                Shells.RemoveAt(i);
                long reach = ShellRadius + r / 3;
                long dx = X - sh.X, dz = Z - sh.Z;
                int kills = 0;
                if (Count > 0 && dx * dx + dz * dz <= reach * reach)
                {
                    kills = Math.Min(Count, sh.Kills + Count / 15);
                    Count -= kills;
                }
                Events.Add(new RaidEvent { Kind = RaidEventKind.ShellLanded, X = sh.X, Z = sh.Z, Amount = -kills });
            }

            if (Count <= 0) return;
            foreach (var s in Structures)
            {
                if (!s.Alive || s.Kind != PieceKind.Turret || s.IsHq) continue;
                int dz = s.Z - Z;
                if (dz < -4000 || dz > 20000) continue;
                if (--s.Cooldown > 0) continue;
                s.Cooldown = TurretCooldown;
                // Lead the crowd if it is running; small seeded scatter.
                int lead = Halted ? 0 : Speed * ShellFlight;
                var shell = new Shell
                {
                    FromX = s.X, FromZ = s.Z,
                    X = Clamp(X + rng.Range(-600, 600), -RoadHalf, RoadHalf),
                    Z = Math.Min(Z + lead + rng.Range(-600, 600), s.Z - 500),
                    Land = Tick + ShellFlight,
                    Kills = BaseRules.TurretKills(s.Level)
                };
                Shells.Add(shell);
                Events.Add(new RaidEvent { Kind = RaidEventKind.ShellFired, X = s.X, Z = s.Z, Index = s.Index });
            }
        }

        // ------------------------------------------------------------------ result

        public int Destruction
        {
            get
            {
                int destroyed = 0;
                foreach (var s in Structures) destroyed += (s.MaxHp - Math.Max(0, s.Hp)) / 1000;
                return totalHp <= 0 ? 0 : Clamp(destroyed * 100 / totalHp, 0, 100);
            }
        }

        public static int StarsFor(int destruction, bool hq) =>
            (destruction >= 50 ? 1 : 0) + (hq ? 1 : 0) + (destruction >= 100 ? 1 : 0);

        public RaidOutcome Outcome()
        {
            int d = Destruction;
            return new RaidOutcome
            {
                Stars = StarsFor(d, !Hq.Alive),
                Destruction = d,
                HqDestroyed = !Hq.Alive,
                Survivors = Count,
                Ticks = Tick,
                Hash = StateHash()
            };
        }

        /// <summary>FNV-1a over the whole simulation state (crowd, structures, guards, shells, RNG).</summary>
        public uint StateHash()
        {
            uint h = 2166136261u;
            void Mix(int v) { unchecked { for (int i = 0; i < 4; i++) { h ^= (byte)(v >> (8 * i)); h *= 16777619u; } } }
            Mix(Tick); Mix(Count); Mix(X); Mix(Z); Mix(damageAcc); Mix(Peak);
            foreach (var s in Structures) { Mix(s.Hp); Mix(s.Cooldown); }
            foreach (var g in Guards) { Mix(g.X); Mix(g.Z); Mix(g.Count); Mix(g.Damage); }
            foreach (var sh in Shells) { Mix(sh.X); Mix(sh.Z); Mix(sh.Land); }
            for (int i = 0; i < pieceUsed.Length; i++) Mix(pieceUsed[i] ? i + 1 : 0);
            var copy = rng;
            Mix((int)copy.Next());
            return h;
        }

        /// <summary>The raider retreats: the raid ends now and counts as it stands.</summary>
        public void Retreat()
        {
            Events.Clear();
            Finished = true;
        }

        /// <summary>
        /// Runs a whole raid from recorded inputs (replays and verification). <paramref name="endTick"/> is
        /// the tick the raid ended on (a retreat ends it early); 0 runs to the natural end.
        /// </summary>
        public static RaidOutcome Run(IList<BasePiece> pieces, RaidParams p, RaidInputs inputs, int endTick = 0)
        {
            var sim = new RaidSim(pieces, p);
            while (!sim.Finished && (endTick <= 0 || sim.Tick < endTick)) sim.Step(inputs.At(sim.Tick));
            return sim.Outcome();
        }
    }

    // =====================================================================================
    // Replay inputs
    // =====================================================================================

    /// <summary>
    /// The raider's steering, one value per tick, stored as changes only. Text form (stored online):
    /// per change, one character for the value (-16..16) and one or two for the ticks since the last change.
    /// </summary>
    public sealed class RaidInputs
    {
        const string Alphabet = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ-_";
        public const int MaxLength = 3000;

        readonly List<int> ticks = new List<int>();   // step number where the value starts
        readonly List<int> values = new List<int>();

        public int Changes => ticks.Count;

        /// <summary>Records the input used for step number <paramref name="tick"/> (call in tick order).</summary>
        public void Record(int tick, int value)
        {
            value = RaidSim.Clamp(value, -RaidSim.MaxInput, RaidSim.MaxInput);
            if (values.Count > 0 && values[values.Count - 1] == value) return;
            ticks.Add(tick);
            values.Add(value);
        }

        /// <summary>The input for step number <paramref name="tick"/> (the value of the last change at or before it).</summary>
        public int At(int tick)
        {
            int lo = 0, hi = ticks.Count - 1, found = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (ticks[mid] <= tick) { found = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return found < 0 ? 0 : values[found];
        }

        public string Encode()
        {
            var sb = new StringBuilder();
            int last = 0;
            for (int i = 0; i < ticks.Count; i++)
            {
                int delta = ticks[i] - last;
                // Gaps longer than the two-character limit get a repeat of the previous value in between.
                while (delta > 2047)
                {
                    int prev = i > 0 ? values[i - 1] : 0;
                    sb.Append(Alphabet[prev + 16]);
                    Delta(sb, 2047);
                    delta -= 2047;
                }
                sb.Append(Alphabet[values[i] + 16]);
                Delta(sb, delta);
                last = ticks[i];
            }
            return sb.ToString();
        }

        static void Delta(StringBuilder sb, int d)
        {
            if (d < 32) sb.Append(Alphabet[d]);
            else sb.Append(Alphabet[32 + (d >> 6)]).Append(Alphabet[d & 63]);
        }

        public static bool TryDecode(string s, out RaidInputs inputs)
        {
            inputs = new RaidInputs();
            if (s == null || s.Length > MaxLength) return false;
            int tick = 0, i = 0;
            while (i < s.Length)
            {
                int v = Alphabet.IndexOf(s[i++]);
                if (v < 0 || v > 32 || i >= s.Length) return false;
                int a = Alphabet.IndexOf(s[i++]);
                if (a < 0) return false;
                int delta = a;
                if (a >= 32)
                {
                    if (i >= s.Length) return false;
                    int b = Alphabet.IndexOf(s[i++]);
                    if (b < 0) return false;
                    delta = ((a - 32) << 6) | b;
                }
                tick += delta;
                if (tick > RaidSim.MaxTicks) return false;
                inputs.ticks.Add(tick);
                inputs.values.Add(v - 16);
            }
            return true;
        }
    }
}

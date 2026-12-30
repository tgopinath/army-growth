using System;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>What a boss needs from the level (implemented by LevelRunner).</summary>
    public interface IBossHost
    {
        Army Army { get; }
        Telegraphs Telegraphs { get; }
        int MinionsAlive { get; }
        void BossSummon(EnemyType type, int count, Vector3 around);
        void BossProjectile(Vector3 from, Vector3 to, float duration, float arc, float radius);
        void BossBlast(Vector3 at, float radius);
        void BossRectBlast(float xMin, float xMax, float zMin, float zMax);
        void BossShake(float amount);
        void BossDefeated(Boss boss);
        /// <summary>Cosmetic explosion while the boss collapses (no damage).</summary>
        void BossDeathBlast(Vector3 at);
    }

    /// <summary>
    /// Boss brain: a movement behaviour per type plus a cycling attack pattern. Every damaging
    /// attack is telegraphed on the ground first. Below 40% health the boss enrages (faster,
    /// shorter warnings). The Warlord also raises an invulnerable shield at 50% until its
    /// summoned guards are dead.
    /// </summary>
    public sealed class Boss
    {
        public enum Attack { Slam, Throw, Summon, Sweep, Barrage, Charge, Shield }
        enum State { Waiting, Idle, WindUp, Recover, Dying, Dead }

        const float EnrageAt = 0.4f;
        const float ShieldAt = 0.5f;
        const float XLimit = 3.2f;

        public readonly BossType Type;
        public readonly string Name;
        public readonly float MaxHp;
        public float Hp { get; private set; }
        public Vector3 Pos;
        public bool Invulnerable { get; private set; }
        public bool Enraged { get; private set; }
        public float HitRadius => rig.HitRadius;
        public float Height => rig.Height;
        public float HpFraction => Mathf.Clamp01(Hp / MaxHp);
        public bool Alive => state != State.Dying && state != State.Dead;
        public bool Active => state != State.Waiting;
        public bool Defeated => state == State.Dead;
        public Vector3 AimPoint => Pos + Vector3.up * (rig.Height * 0.55f);

        /// <summary>Raised when an attack starts (for audio/UI).</summary>
        public event Action<Attack> AttackStarted;

        readonly IBossHost host;
        readonly System.Random rng;
        readonly BossRig rig;
        readonly Attack[] pattern;
        readonly float homeZ;

        State state = State.Waiting;
        Attack current;
        float stateTime, windup, cooldown, time, flash, lunge, moveTimer, targetX, walk;
        int patternIndex;
        bool shieldUsed;

        public static Attack[] Pattern(BossType t)
        {
            switch (t)
            {
                case BossType.MechWalker: return new[] { Attack.Sweep, Attack.Barrage, Attack.Sweep, Attack.Summon };
                case BossType.SiegeTank: return new[] { Attack.Barrage, Attack.Charge, Attack.Summon, Attack.Charge };
                case BossType.Warlord: return new[] { Attack.Slam, Attack.Sweep, Attack.Barrage, Attack.Summon, Attack.Charge, Attack.Throw };
                default: return new[] { Attack.Slam, Attack.Throw, Attack.Slam, Attack.Summon };
            }
        }

        public Boss(BossDef def, float homeZ, Transform parent, IBossHost host, int seed)
        {
            Type = def.Type;
            Name = string.IsNullOrEmpty(def.Name) ? GameConfig.BossName(def.Type) : def.Name;
            MaxHp = Mathf.Max(1f, def.Hp);
            Hp = MaxHp;
            this.homeZ = homeZ;
            this.host = host;
            rng = new System.Random(seed);
            pattern = Pattern(def.Type);
            rig = BossRig.Build(def.Type, parent);
            Pos = new Vector3(0f, 0f, homeZ);
            rig.Root.localPosition = Pos;
        }

        /// <summary>Starts the fight (called when the army reaches the arena).</summary>
        public void Activate()
        {
            if (state != State.Waiting) return;
            state = State.Idle;
            stateTime = 0f;
            cooldown = 1.2f;
        }

        public void Damage(float damage, float armourPierce)
        {
            if (!Alive || !Active || Invulnerable) return;
            Hp -= GameConfig.ArmouredDamage(damage, GameConfig.BossArmour(Type), armourPierce);
            flash = 1f;
            if (!Enraged && HpFraction <= EnrageAt) Enraged = true;
            if (Hp > 0f) return;
            Hp = 0f;
            state = State.Dying;
            stateTime = 0f;
            rig.Shield.SetActive(false);
        }

        // ------------------------------------------------------------------ update

        public void Tick(float dt)
        {
            time += dt;
            stateTime += dt;
            if (flash > 0f) flash = Mathf.Max(0f, flash - dt * 6f);
            if (lunge > 0f) lunge = Mathf.Max(0f, lunge - dt * 1.6f);
            var army = host.Army;

            switch (state)
            {
                case State.Waiting:
                    break;

                case State.Idle:
                    Move(dt, army);
                    if (Invulnerable && host.MinionsAlive == 0)
                    {
                        Invulnerable = false;
                        rig.Shield.SetActive(false);
                    }
                    cooldown -= dt;
                    if (Type == BossType.Warlord && !shieldUsed && HpFraction <= ShieldAt) StartAttack(Attack.Shield, army);
                    else if (cooldown <= 0f && army.Count > 0)
                    {
                        StartAttack(pattern[patternIndex % pattern.Length], army);
                        patternIndex++;
                    }
                    break;

                case State.WindUp:
                    Move(dt * 0.3f, army);
                    if (stateTime >= windup) Execute();
                    break;

                case State.Recover:
                    Move(dt, army);
                    if (stateTime >= 0.6f)
                    {
                        state = State.Idle;
                        stateTime = 0f;
                        cooldown = Enraged ? 1.5f : 2.3f;
                    }
                    break;

                case State.Dying:
                    if (Mathf.Repeat(stateTime, 0.35f) < dt)
                    {
                        host.BossShake(0.35f);
                        host.BossDeathBlast(Pos + new Vector3(Range(-1.5f, 1.5f), Range(1f, rig.Height), Range(-1f, 1f)));
                    }
                    if (stateTime >= 1.8f)
                    {
                        state = State.Dead;
                        rig.Root.gameObject.SetActive(false);
                        host.BossDefeated(this);
                    }
                    break;
            }
            Animate(army);
        }

        void Move(float dt, Army army)
        {
            float startX = Pos.x;
            switch (Type)
            {
                case BossType.MechWalker:
                    Pos.x = XLimit * Mathf.Sin(time * 0.6f);
                    break;
                case BossType.SiegeTank:
                    Pos.x = Mathf.MoveTowards(Pos.x, Mathf.Clamp(army.Center.x, -XLimit, XLimit), 2.2f * dt);
                    Pos.z = homeZ + Mathf.Sin(time * 0.4f) * 2f;
                    break;
                case BossType.Warlord:
                    moveTimer -= dt;
                    if (moveTimer <= 0f)
                    {
                        targetX = Range(-XLimit, XLimit);
                        moveTimer = 2.5f;
                    }
                    Pos.x = Mathf.MoveTowards(Pos.x, targetX, 6f * dt);
                    break;
                default:
                    Pos.x = Mathf.MoveTowards(Pos.x, Mathf.Clamp(army.Center.x, -XLimit, XLimit), 1.4f * dt);
                    break;
            }
            walk += Mathf.Abs(Pos.x - startX) * 2f + dt * 0.5f;
        }

        // ------------------------------------------------------------------ attacks

        void StartAttack(Attack a, Army army)
        {
            current = a;
            state = State.WindUp;
            stateTime = 0f;
            float warn = Enraged ? 0.85f : 1.15f;
            var tele = host.Telegraphs;

            switch (a)
            {
                case Attack.Slam:
                {
                    windup = warn;
                    var at = army.Center;
                    float r = Enraged ? 3.3f : 2.7f;
                    tele.Circle(at, r, warn, () =>
                    {
                        if (!Alive) return;
                        host.BossBlast(at, r);
                        host.BossShake(0.7f);
                    });
                    break;
                }
                case Attack.Throw:
                {
                    windup = 0.6f;
                    for (int k = 0; k < 3; k++)
                    {
                        var to = army.RandomSoldierPosition(rng) + new Vector3(Range(-1f, 1f), 0f, Range(-1f, 1f));
                        float dur = warn + k * 0.25f;
                        tele.Circle(to, 1.4f, dur, null);
                        host.BossProjectile(rig.HandPosition, to, dur, 6f, 1.4f);
                    }
                    break;
                }
                case Attack.Barrage:
                {
                    windup = 0.6f;
                    int n = Enraged ? 8 : 6;
                    for (int k = 0; k < n; k++)
                    {
                        var to = new Vector3(Range(-GameConfig.RoadHalfWidth + 0.7f, GameConfig.RoadHalfWidth - 0.7f), 0f,
                            army.Center.z + Range(-2.5f, 3f));
                        float dur = 1f + k * 0.15f;
                        tele.Circle(to, 1.3f, dur, null);
                        host.BossProjectile(rig.HandPosition, to, dur, 9f, 1.3f);
                    }
                    break;
                }
                case Attack.Sweep:
                {
                    windup = warn;
                    float side = army.Center.x < 0f ? -1f : 1f;
                    float xMin = side < 0f ? -GameConfig.RoadHalfWidth : 0f, xMax = xMin + GameConfig.RoadHalfWidth;
                    float z = army.Center.z;
                    tele.Rect(new Vector3(side * GameConfig.RoadHalfWidth * 0.5f, 0f, z), new Vector2(GameConfig.RoadHalfWidth + 0.2f, 5.5f), warn, () =>
                    {
                        if (!Alive) return;
                        host.BossRectBlast(xMin - 0.2f, xMax + 0.2f, z - 2.75f, z + 2.75f);
                        host.BossShake(0.4f);
                    });
                    break;
                }
                case Attack.Charge:
                {
                    windup = warn;
                    float x = Mathf.Clamp(Pos.x, -XLimit, XLimit);
                    float zMin = army.Center.z - 3f, zMax = Pos.z;
                    tele.Rect(new Vector3(x, 0f, (zMin + zMax) * 0.5f), new Vector2(3.4f, zMax - zMin), warn, () =>
                    {
                        if (!Alive) return;
                        host.BossRectBlast(x - 1.7f, x + 1.7f, zMin, zMax);
                        lunge = 1f;
                        host.BossShake(0.8f);
                    });
                    break;
                }
                case Attack.Summon:
                    windup = 0.8f;
                    break;
                case Attack.Shield:
                    windup = 0.8f;
                    shieldUsed = true;
                    Invulnerable = true;
                    rig.Shield.SetActive(true);
                    break;
            }
            AttackStarted?.Invoke(a);
        }

        void Execute()
        {
            var front = Pos + new Vector3(0f, 0f, -3.5f);
            if (current == Attack.Summon)
            {
                int extra = Enraged ? 3 : 0;
                switch (Type)
                {
                    case BossType.MechWalker: host.BossSummon(EnemyType.Fast, 6 + extra, front); break;
                    case BossType.SiegeTank: host.BossSummon(EnemyType.Armoured, 4 + extra, front); break;
                    case BossType.Warlord: host.BossSummon(EnemyType.Basic, 8 + extra, front); break;
                    default: host.BossSummon(EnemyType.Basic, 6 + extra, front); break;
                }
            }
            else if (current == Attack.Shield)
            {
                host.BossSummon(EnemyType.Armoured, 10, front);
            }
            state = State.Recover;
            stateTime = 0f;
        }

        // ------------------------------------------------------------------ animation

        void Animate(Army army)
        {
            rig.SetFlash(flash);
            var root = rig.Root;
            root.localPosition = Pos + new Vector3(0f, 0f, -lunge * 5f);

            if (state == State.Dying)
            {
                root.localRotation = Quaternion.Euler(stateTime * 25f, 0f, stateTime * 12f);
                root.localPosition += Vector3.down * (stateTime * 1.2f);
                return;
            }

            float step = Mathf.Sin(walk * 2.2f);
            if (rig.LegL != null)
            {
                rig.LegL.localRotation = Quaternion.Euler(step * 14f, 0f, 0f);
                rig.LegR.localRotation = Quaternion.Euler(-step * 14f, 0f, 0f);
            }
            rig.Body.localPosition = new Vector3(0f, Mathf.Abs(step) * 0.12f + Mathf.Sin(time * 2f) * 0.05f, 0f);

            float raise = state == State.WindUp ? Mathf.Clamp01(stateTime / Mathf.Max(0.01f, windup)) : 0f;
            if (rig.ArmL != null)
            {
                bool humanoid = Type == BossType.Brute || Type == BossType.Warlord;
                if (humanoid)
                {
                    float both = current == Attack.Slam || current == Attack.Summon || current == Attack.Shield ? raise : 0f;
                    float right = current == Attack.Throw ? raise : both;
                    float swing = Mathf.Sin(time * 2f) * 6f;
                    rig.ArmL.localRotation = Quaternion.Euler(-160f * both + swing, 0f, -6f);
                    rig.ArmR.localRotation = Quaternion.Euler(-160f * right - swing, 0f, 6f);
                }
                else
                {
                    // Mech cannons track the army.
                    var d = army.Center - rig.ArmL.position;
                    float pitch = Mathf.Clamp(Mathf.Atan2(rig.ArmL.position.y, Mathf.Abs(d.z) + 0.1f) * Mathf.Rad2Deg, 0f, 35f);
                    rig.ArmL.localRotation = Quaternion.Euler(-pitch + raise * 10f, 0f, 0f);
                    rig.ArmR.localRotation = Quaternion.Euler(-pitch + raise * 10f, 0f, 0f);
                }
            }

            if (rig.Turret != null)
            {
                var d = army.Center - Pos;
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg - 180f;
                rig.Turret.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }

        float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    }
}

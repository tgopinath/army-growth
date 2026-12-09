using UnityEngine;

namespace ArmyGrowth
{
    public enum TargetKind : byte { None = 0, Enemy = 1, Boss = 2, Obstacle = 3, Gate = 4 }

    /// <summary>Lightweight handle to anything bullets can hit. Serial detects a reused enemy slot.</summary>
    public struct TargetRef
    {
        public TargetKind Kind;
        public int Id;
        public int Serial;

        public static readonly TargetRef None = default;
        public bool IsValid => Kind != TargetKind.None;

        public TargetRef(TargetKind kind, int id, int serial = 0)
        {
            Kind = kind;
            Id = id;
            Serial = serial;
        }
    }

    /// <summary>What the army and its bullets need from the level. Implemented by LevelRunner.</summary>
    public interface ICombatWorld
    {
        bool TryGetTarget(in TargetRef t, out Vector3 pos, out float radius);
        void Damage(in TargetRef t, float damage, float armourPierce, Vector3 at);
        void Splash(Vector3 at, float radius, float damage, float armourPierce);
        void DamageLine(Vector3 from, Vector3 to, float damage, int pierce, float armourPierce);
        /// <summary>An enemy or boss projectile landed: kill up to <paramref name="kills"/> soldiers in the radius.</summary>
        void HostileImpact(Vector3 at, float radius, int kills);
    }

    /// <summary>
    /// The nearest targets to the army, rebuilt once per frame. Shooters pick from it with a bias
    /// toward the closest, which spreads fire naturally without per-soldier searches.
    /// </summary>
    public sealed class TargetList
    {
        public const int Capacity = 24;

        public readonly TargetRef[] Refs = new TargetRef[Capacity];
        public readonly Vector3[] Positions = new Vector3[Capacity];
        readonly float[] distances = new float[Capacity];

        public int Count { get; private set; }

        public void Clear() => Count = 0;

        /// <summary>Inserts keeping the list sorted by distance; drops the farthest when full.</summary>
        public void Offer(TargetRef r, Vector3 pos, float distance)
        {
            if (Count == Capacity && distance >= distances[Count - 1]) return;
            int i = Count < Capacity ? Count++ : Capacity - 1;
            while (i > 0 && distances[i - 1] > distance)
            {
                Refs[i] = Refs[i - 1];
                Positions[i] = Positions[i - 1];
                distances[i] = distances[i - 1];
                i--;
            }
            Refs[i] = r;
            Positions[i] = pos;
            distances[i] = distance;
        }

        public float DistanceAt(int i) => distances[i];

        /// <summary>Random pick, squared bias toward the nearest few.</summary>
        public bool Pick(System.Random rng, out TargetRef r, out Vector3 pos)
        {
            if (Count == 0) { r = TargetRef.None; pos = default; return false; }
            double u = rng.NextDouble();
            int i = (int)(u * u * Mathf.Min(Count, 8));
            r = Refs[i];
            pos = Positions[i];
            return true;
        }
    }
}

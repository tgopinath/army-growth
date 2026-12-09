using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>Pure gate rules: arithmetic, labels and good/bad classification. Unit tested.</summary>
    public static class GateMath
    {
        public static int ApplyCount(int count, GateOp op, float value)
        {
            double r;
            switch (op)
            {
                case GateOp.Add: r = count + Mathf.Round(value); break;
                case GateOp.Subtract: r = count - Mathf.Round(value); break;
                case GateOp.Multiply: r = count * (double)value; break;
                case GateOp.Divide: r = value > 0f ? count / (double)value : count; break;
                default: return count;
            }
            return (int)System.Math.Max(0, System.Math.Min(GameConfig.MaxArmy, System.Math.Floor(r + 1e-6)));
        }

        public static bool ChangesCount(GateOp op) =>
            op == GateOp.Add || op == GateOp.Subtract || op == GateOp.Multiply || op == GateOp.Divide;

        public static bool IsBeneficial(GateOp op, float value)
        {
            switch (op)
            {
                case GateOp.Add: return value >= 0f;
                case GateOp.Subtract: return value <= 0f;
                case GateOp.Multiply: return value >= 1f;
                case GateOp.Divide: return value <= 1f;
                default: return true;
            }
        }

        /// <summary>Power-up gates (weapon, speed, shield...) are drawn gold rather than blue.</summary>
        public static bool IsPowerUp(GateOp op) => !ChangesCount(op);

        public static string Label(GateOp op, float value, WeaponType weapon)
        {
            int v = Mathf.RoundToInt(value);
            switch (op)
            {
                case GateOp.Add: return v >= 0 ? "+" + v : "-" + (-v);
                case GateOp.Subtract: return "-" + v;
                case GateOp.Multiply: return "×" + value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                case GateOp.Divide: return "÷" + value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                case GateOp.Firepower: return "+" + v + "%\nPOWER";
                case GateOp.Weapon: return GameConfig.Weapon(weapon).Name.ToUpperInvariant().Replace(" ", "\n");
                case GateOp.WeaponLevel: return "WEAPON\n+" + v;
                case GateOp.Speed: return "SPEED\nBOOST";
                case GateOp.Health: return "+SHIELD";
                default: return "?";
            }
        }
    }
}

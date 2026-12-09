using UnityEngine;

namespace ArmyGrowth
{
    public enum QualityTier { Low = 0, Medium = 1, High = 2 }

    /// <summary>
    /// Picks a quality tier from the device (or the player's Graphics setting) and exposes the
    /// budgets the game reads: drawn-soldier cap, particle density, scenery distance, anti-aliasing
    /// and render resolution. Gameplay is identical on every tier; only presentation scales.
    /// </summary>
    public static class DeviceQuality
    {
        /// <summary>Settings value: 0 = Auto, 1 = Low, 2 = Medium, 3 = High.</summary>
        public const int Auto = 0;

        public static QualityTier Current { get; private set; } = QualityTier.High;
        public static QualityTier Detected { get; private set; } = QualityTier.High;

        public static int SoldierCap => Current == QualityTier.Low ? 160 : Current == QualityTier.Medium ? 240 : GameConfig.MaxRenderedSoldiers;
        public static float FxDensity => Current == QualityTier.Low ? 0.45f : Current == QualityTier.Medium ? 0.75f : 1f;
        public static float SceneryDistance => Current == QualityTier.Low ? 120f : Current == QualityTier.Medium ? 155f : 190f;
        public static float RenderScale => Current == QualityTier.Low ? 0.7f : Current == QualityTier.Medium ? 0.85f : 1f;

        /// <summary>Pure device classification (unit tested).</summary>
        public static QualityTier Classify(int memoryMB, int cores, int graphicsMemoryMB, bool mobile)
        {
            if (!mobile) return QualityTier.High;
            if (memoryMB > 0 && memoryMB < 3500) return QualityTier.Low;
            if (cores > 0 && cores <= 4) return QualityTier.Low;
            if (graphicsMemoryMB > 0 && graphicsMemoryMB < 1024) return QualityTier.Low;
            if (memoryMB >= 7000 && cores >= 8) return QualityTier.High;
            return QualityTier.Medium;
        }

        public static string Label(int setting)
        {
            switch (setting)
            {
                case 1: return "LOW";
                case 2: return "MEDIUM";
                case 3: return "HIGH";
                default: return $"AUTO ({Detected.ToString().ToUpperInvariant()})";
            }
        }

        /// <summary>Sets the tier without touching engine settings (tests, tools).</summary>
        public static void Override(QualityTier tier) => Current = tier;

        /// <summary>Applies a Graphics setting (Auto/Low/Medium/High). Takes full effect from the next level load.</summary>
        public static void Apply(int setting)
        {
            Detected = Classify(SystemInfo.systemMemorySize, SystemInfo.processorCount, SystemInfo.graphicsMemorySize, Application.isMobilePlatform);
            Current = setting >= 1 && setting <= 3 ? (QualityTier)(setting - 1) : Detected;

            QualitySettings.antiAliasing = Current == QualityTier.Low ? 0 : 2;
            QualitySettings.shadows = ShadowQuality.Disable;

            // Render below native resolution on weaker phones (UI stays sharp: the canvas scales with the screen).
            if (Application.isMobilePlatform)
            {
                var d = Display.main;
                int w = Mathf.RoundToInt(d.systemWidth * RenderScale), h = Mathf.RoundToInt(d.systemHeight * RenderScale);
                if (w > 0 && h > 0 && (Screen.width != w || Screen.height != h)) Screen.SetResolution(w, h, true);
            }
        }

        /// <summary>Full frame rate while playing; half on menus and result screens to save battery and heat.</summary>
        public static void SetFrameRate(bool playing) => Application.targetFrameRate = playing ? 60 : 30;
    }
}

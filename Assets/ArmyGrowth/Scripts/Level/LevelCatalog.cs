namespace ArmyGrowth
{
    /// <summary>
    /// The playable level list the UI and GameManager use: the 50 generated campaign levels.
    /// (The hand-built TestTracks remain for automated tests.)
    /// </summary>
    public static class LevelCatalog
    {
        static LevelDef[] cache;

        public static int Count => LevelLibrary.Count;

        /// <summary>A fresh, mutable definition for level <paramref name="number"/> (1-based).</summary>
        public static LevelDef Create(int number)
        {
            int n = UnityEngine.Mathf.Clamp(number, 1, Count);
            return LevelLibrary.Generate(n);
        }

        /// <summary>Cached read-only info for menus (name, biome, boss).</summary>
        public static LevelDef Info(int number)
        {
            if (cache == null) cache = new LevelDef[Count];
            int n = UnityEngine.Mathf.Clamp(number, 1, Count);
            return cache[n - 1] ?? (cache[n - 1] = Create(n));
        }

        public static string BiomeName(Biome b)
        {
            switch (b)
            {
                case Biome.Desert: return "Desert";
                case Biome.City: return "City";
                case Biome.Snow: return "Snowfield";
                case Biome.Jungle: return "Jungle";
                case Biome.Industrial: return "Industrial";
                default: return "Military Base";
            }
        }
    }
}

using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Creates the game from code after the first scene loads, so the project needs no
    /// hand-authored scene content. Pressing Play in any scene starts the full game.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (GameManager.I != null) return;
            var go = new GameObject("ArmyGrowth");
            go.AddComponent<GameManager>();
        }
    }
}

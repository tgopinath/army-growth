using System;

namespace ArmyGrowth
{
    public enum GameState
    {
        Boot = 0,     // services starting
        Splash = 1,   // branded splash screen
        Menu = 2,     // main menu over a live preview of the next level
        Playing = 3,  // level running
        Paused = 4,
        Result = 5    // victory or defeat screen
    }

    /// <summary>Tiny explicit state machine. Every transition goes through here so it can be logged and tested.</summary>
    public sealed class GameStateMachine
    {
        public GameState Current { get; private set; } = GameState.Boot;
        public float TimeInState { get; private set; }

        /// <summary>Raised after a transition with (from, to).</summary>
        public event Action<GameState, GameState> Changed;

        public static bool IsAllowed(GameState from, GameState to)
        {
            switch (from)
            {
                case GameState.Boot: return to == GameState.Splash || to == GameState.Menu;
                case GameState.Splash: return to == GameState.Menu;
                case GameState.Menu: return to == GameState.Playing;
                case GameState.Playing: return to == GameState.Paused || to == GameState.Result || to == GameState.Menu;
                case GameState.Paused: return to == GameState.Playing || to == GameState.Menu;
                case GameState.Result: return to == GameState.Menu || to == GameState.Playing;
                default: return false;
            }
        }

        public bool TrySet(GameState next)
        {
            if (next == Current || !IsAllowed(Current, next)) return false;
            var prev = Current;
            Current = next;
            TimeInState = 0f;
            Changed?.Invoke(prev, next);
            return true;
        }

        public void Tick(float dt) => TimeInState += dt;
    }
}

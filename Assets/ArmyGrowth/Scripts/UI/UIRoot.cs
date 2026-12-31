using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArmyGrowth
{
    /// <summary>
    /// Builds the canvas and every screen, maps game states to screens, and routes the Android
    /// back button to whichever screen is on top.
    /// </summary>
    public sealed class UIRoot
    {
        public readonly GameManager Gm;
        public readonly RectTransform CanvasRect;

        public readonly HudScreen Hud;
        public readonly TutorialOverlay Tutorial;
        public readonly MenuScreen Menu;
        public readonly LevelSelectScreen Levels;
        public readonly ShopScreen Shop;
        public readonly DailyScreen Daily;
        public readonly SeasonScreen Season;
        public readonly ArenaScreen Arena;
        public readonly BaseEditorScreen BaseEditor;
        public readonly RaidHud RaidHud;
        public readonly AchievementsScreen Awards;
        public readonly SettingsScreen Settings;
        public readonly PauseScreen Pause;
        public readonly ResultScreen Result;
        public readonly SplashScreen Splash;
        public readonly DialogScreen Dialog;
        public readonly AdOverlay Ads;
        public readonly Toast Toast;

        readonly UIScreen[] all;

        public UIRoot(GameManager gm)
        {
            Gm = gm;
            Theme.Init();

            var go = new GameObject("UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Object.DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            canvas.pixelPerfect = false;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.35f;
            CanvasRect = (RectTransform)go.transform;

            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                Object.DontDestroyOnLoad(es);
            }

            // Creation order = draw order (later is on top).
            Hud = new HudScreen(this, CanvasRect);
            Tutorial = new TutorialOverlay(this, CanvasRect);
            Menu = new MenuScreen(this, CanvasRect);
            Levels = new LevelSelectScreen(this, CanvasRect);
            Shop = new ShopScreen(this, CanvasRect);
            Daily = new DailyScreen(this, CanvasRect);
            Season = new SeasonScreen(this, CanvasRect);
            Arena = new ArenaScreen(this, CanvasRect);
            BaseEditor = new BaseEditorScreen(this, CanvasRect);
            Awards = new AchievementsScreen(this, CanvasRect);
            Settings = new SettingsScreen(this, CanvasRect);
            Pause = new PauseScreen(this, CanvasRect);
            Result = new ResultScreen(this, CanvasRect);
            RaidHud = new RaidHud(this, CanvasRect);
            Splash = new SplashScreen(this, CanvasRect);
            Dialog = new DialogScreen(this, CanvasRect);
            Ads = new AdOverlay(this, CanvasRect);
            Toast = new Toast(CanvasRect);
            all = new UIScreen[] { Hud, Tutorial, Menu, Levels, Shop, Daily, Season, Arena, BaseEditor, Awards, Settings, Pause, Result, RaidHud, Splash, Dialog, Ads };
        }

        public void OnStateChanged(GameState from, GameState to)
        {
            switch (to)
            {
                case GameState.Splash:
                    Splash.Show();
                    break;
                case GameState.Menu:
                    Splash.Hide(); Hud.Hide(); Pause.Hide(); Result.Hide(); Tutorial.Hide();
                    Menu.Show();
                    break;
                case GameState.Playing:
                    Menu.Hide(); Levels.Hide(); Shop.Hide(); Daily.Hide(); Season.Hide(); Arena.Hide(); BaseEditor.Hide(); Awards.Hide(); Settings.Hide(); Pause.Hide(); Result.Hide();
                    Hud.Show();
                    break;
                case GameState.Paused:
                    Pause.Show();
                    break;
                case GameState.Result:
                    Hud.Hide(); Tutorial.Hide();
                    Result.Show(Gm.LastResult);
                    break;
            }
        }

        public void Tick(float dt)
        {
            foreach (var s in all) s.Tick(dt);
            Toast.Tick(dt);
        }

        /// <summary>Gives the top-most visible screen the back press. Returns true if it was consumed.</summary>
        public bool Back()
        {
            if (Ads.Visible) return Ads.OnBack();
            if (Dialog.Visible) return Dialog.OnBack();
            if (RaidHud.Visible) return RaidHud.OnBack();
            UIScreen[] order = { Settings, BaseEditor, Shop, Daily, Season, Arena, Awards, Levels, Result, Pause, Menu };
            foreach (var s in order)
                if (s.Visible && s.OnBack()) return true;
            return false;
        }

        /// <summary>A raid takes the whole screen: every menu page goes away (the raid HUD is shown by the caller).</summary>
        public void HideForRaid()
        {
            Menu.Hide(); Levels.Hide(); Shop.Hide(); Daily.Hide(); Season.Hide(); Arena.Hide(); BaseEditor.Hide(); Awards.Hide(); Settings.Hide();
        }

        public void ConfirmQuit()
        {
            Dialog.Open("Leave the battlefield?", "Your progress is kept. Come back soon, commander!",
                "QUIT", Theme.Danger, Gm.QuitApp, "STAY");
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;

namespace ArmyGrowth
{
    /// <summary>Shared building blocks for the brand look (emblem + wordmark).</summary>
    static class Brand
    {
        /// <summary>Gold star inside a ring: the game emblem.</summary>
        public static RectTransform Emblem(Transform parent, float size)
        {
            var disc = UIKit.Image(parent, Theme.Circle, Theme.PrimaryDeep, "Emblem");
            disc.rectTransform.sizeDelta = new Vector2(size, size);
            var ring = UIKit.Image(disc.transform, Theme.Ring, Theme.Gold, "Ring");
            ring.rectTransform.Stretch();
            var star = UIKit.Image(disc.transform, Theme.Star, Theme.Gold, "Star");
            star.rectTransform.Stretch(size * 0.16f, size * 0.14f, size * 0.16f, size * 0.18f);
            return disc.rectTransform;
        }

        public static Text Wordmark(Transform parent, int size)
        {
            var t = UIKit.Text(parent, "ARMY\nGROWTH", size, Color.white, TextAnchor.MiddleCenter, true, "Wordmark");
            if (t is Baniantree.LangText name) name.Fixed = "en";   // the game title stays as it is
            t.lineSpacing = 0.82f;
            var outline = t.gameObject.AddComponent<Outline>();
            outline.effectColor = Theme.PrimaryDeep;
            outline.effectDistance = new Vector2(5f, -5f);
            return t;
        }
    }

    // ======================================================================
    public sealed class SplashScreen : UIScreen
    {
        readonly ProgressBar bar;
        readonly RectTransform emblem;
        float t;

        protected override float FadeSpeed => 3.5f;
        protected override bool ScaleIn => false;

        public SplashScreen(UIRoot ui, Transform parent) : base(ui, parent, "Splash")
        {
            var bg = UIKit.Image(Root, Theme.Gradient(new Color(0.16f, 0.5f, 0.95f), new Color(0.03f, 0.07f, 0.18f)), Color.white, "Background", true);
            bg.rectTransform.Stretch();
            var safe = UIKit.Rect("Safe", Root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();

            UIKit.Text(safe, "BANIANTREEE GAMES", Theme.Small, new Color(1f, 1f, 1f, 0.75f)).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(900f, 60f));
            emblem = Brand.Emblem(safe, 300f);
            emblem.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(300f, 300f));
            Brand.Wordmark(safe, Theme.Display).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1000f, 320f));
            UIKit.Text(safe, "CROWD SHOOTER  ·  BATTLE RUNNER", Theme.Caption, Theme.Gold).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -220f), new Vector2(1000f, 60f));

            bar = UIKit.Bar(safe, new Color(1f, 1f, 1f, 0.15f), Theme.Gold);
            bar.Root.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(560f, 26f));
        }

        protected override void OnShow() => t = 0f;

        protected override void OnTick(float dt)
        {
            t += dt;
            bar.Set(Mathf.SmoothStep(0f, 1f, t / GameManager.SplashSeconds));
            float pop = t < 0.5f ? Mathf.SmoothStep(0.6f, 1.08f, t / 0.5f) : Mathf.Lerp(1.08f, 1f, Mathf.Clamp01((t - 0.5f) * 4f));
            emblem.localScale = Vector3.one * pop;
            emblem.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.6f) * 4f);
        }
    }

    // ======================================================================
    public sealed class MenuScreen : UIScreen
    {
        readonly Text coins, stars, levelLabel, hint;
        readonly Image[] dots = new Image[4];
        readonly Button seasonButton, seasonBanner, arenaBanner;
        readonly Text seasonText, arenaText;
        readonly Image arenaDot;
        readonly Button play;
        readonly RectTransform emblem;
        float t;

        public MenuScreen(UIRoot ui, Transform parent) : base(ui, parent, "Menu")
        {
            var top = UIKit.Image(Root, Theme.Gradient(new Color(0.02f, 0.05f, 0.14f, 0.72f), new Color(0.02f, 0.05f, 0.14f, 0f)), Color.white, "TopScrim");
            top.rectTransform.anchorMin = new Vector2(0f, 0.55f);
            top.rectTransform.anchorMax = Vector2.one;
            top.rectTransform.offsetMin = top.rectTransform.offsetMax = Vector2.zero;
            var bottom = UIKit.Image(Root, Theme.Gradient(new Color(0.02f, 0.05f, 0.14f, 0f), new Color(0.02f, 0.05f, 0.14f, 0.8f)), Color.white, "BottomScrim");
            bottom.rectTransform.anchorMin = Vector2.zero;
            bottom.rectTransform.anchorMax = new Vector2(1f, 0.4f);
            bottom.rectTransform.offsetMin = bottom.rectTransform.offsetMax = Vector2.zero;

            var safe = UIKit.Rect("Safe", Root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();

            coins = UIKit.Pill(safe, null, Color.clear, "0", out var coinPill);
            coinPill.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -36f), new Vector2(300f, 92f));
            UIKit.Coin(coinPill.Find("Icon"), 64f).Stretch();

            stars = UIKit.Pill(safe, Theme.Star, Theme.Gold, "0", out var starPill);
            starPill.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(160f, -36f), new Vector2(220f, 92f));

            var settings = UIKit.Button(safe, "", Theme.PanelSoft, () => Ui.Settings.Show(), name: "Settings");
            settings.GetComponent<RectTransform>().Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -32f), new Vector2(106f, 100f));
            for (int i = -1; i <= 1; i++)
            {
                var bar = UIKit.Image(settings.transform, Theme.Rounded, Color.white, "Bar");
                bar.pixelsPerUnitMultiplier = 8f;
                bar.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, i * 18f), new Vector2(50f, 10f));
            }

            emblem = Brand.Emblem(safe, 190f);
            emblem.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -290f), new Vector2(190f, 190f));
            Brand.Wordmark(safe, Theme.H1 + 10).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -400f), new Vector2(1000f, 240f));

            play = UIKit.Button(safe, "PLAY", Theme.Success, () => Ui.Gm.Play(), Theme.H1);
            play.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 430f), new Vector2(680f, 190f));
            levelLabel = UIKit.Text(safe, "", Theme.Caption, Color.white, TextAnchor.MiddleCenter, true);
            levelLabel.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 290f), new Vector2(1000f, 60f));

            // Secondary actions: one row of square buttons with notification dots (five fit a 360 px phone).
            string[] names = { "SHOP", "DAILY", "SEASON", "AWARDS", "LEVELS" };
            Action[] actions = { () => Ui.Shop.Show(), () => Ui.Daily.Show(), () => Ui.Season.Show(), () => Ui.Awards.Show(), () => Ui.Levels.Show() };
            for (int i = 0; i < names.Length; i++)
            {
                var b = UIKit.Button(safe, names[i], i == 4 ? Theme.Primary : Theme.Card, actions[i], Theme.Caption - 6);
                b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2((i - 2f) * 194f, 160f), new Vector2(182f, 150f));
                if (i == 2) seasonButton = b;
                if (i < 4)
                {
                    dots[i] = UIKit.Image(b.transform, Theme.Circle, Theme.Danger, "Dot");
                    dots[i].rectTransform.Place(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-14f, -14f), new Vector2(40f, 40f));
                }
            }

            // Season chip under the wordmark: theme, tier and time left; opens the season screen.
            seasonBanner = UIKit.Button(safe, "", Theme.PanelSoft, () => Ui.Season.Show(), Theme.Small - 4, name: "SeasonBanner");
            seasonBanner.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -650f), new Vector2(820f, 92f));
            seasonText = seasonBanner.Label();

            // Arena chip: league, trophies and city; opens raids, defense log, leagues and the city ranking.
            arenaBanner = UIKit.Button(safe, "", new Color(0.45f, 0.1f, 0.12f, 0.88f), () => Ui.Arena.Show(ArenaScreen.Tab.Raid), Theme.Small - 4, name: "ArenaBanner");
            arenaBanner.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -756f), new Vector2(820f, 92f));
            arenaText = arenaBanner.Label();
            arenaText.resizeTextForBestFit = true;
            arenaText.resizeTextMinSize = 18;
            arenaText.resizeTextMaxSize = Theme.Small - 4;
            arenaDot = UIKit.Image(arenaBanner.transform, Theme.Circle, Theme.Danger, "Dot");
            arenaDot.rectTransform.Place(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-14f, -10f), new Vector2(34f, 34f));

            hint = UIKit.Text(safe, "Drag to steer · your soldiers fire on their own", Theme.Small, new Color(1f, 1f, 1f, 0.8f));
            hint.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 540f), new Vector2(1000f, 50f));
        }

        protected override void OnShow() => Refresh();

        /// <summary>Re-reads coins, stars and the selected level.</summary>
        public void Refresh()
        {
            var p = Ui.Gm.Profile;
            coins.text = UIKit.FormatNumber(p.coins);
            stars.text = p.TotalStars.ToString();
            var info = LevelCatalog.Info(Ui.Gm.Runner != null ? Ui.Gm.Runner.Def.Number : p.currentLevel);
            levelLabel.text = $"LEVEL {info.Number}  ·  {info.Name.ToUpperInvariant()}  ·  {LevelCatalog.BiomeName(info.Biome).ToUpperInvariant()}";
            hint.gameObject.SetActive(!p.TutorialDone);
            dots[0].gameObject.SetActive(Progression.AnythingAffordable(p));
            dots[1].gameObject.SetActive(DailyRewards.CanClaim(p, DateTime.Now));
            var now = Seasons.Clock();
            var season = Seasons.Current(p, now);
            var theme = Seasons.ThemeFor(season.id);
            dots[2].gameObject.SetActive(Seasons.ClaimableCount(p, now) > 0);
            dots[3].gameObject.SetActive(Achievements.ClaimableCount(p) > 0);
            seasonButton.GetComponent<Image>().color = theme.Accent;
            seasonBanner.GetComponent<Image>().color = new Color(theme.Accent.r * 0.45f, theme.Accent.g * 0.45f, theme.Accent.b * 0.45f, 0.85f);
            var left = Seasons.UntilSeasonEnd(now, season.id);
            string time = left.TotalDays >= 1 ? $"{(int)left.TotalDays}D LEFT" : $"{Mathf.Max(1, (int)Math.Ceiling(left.TotalHours))}H LEFT";
            seasonText.text = $"{theme.Name.ToUpperInvariant()} SEASON  ·  TIER {Seasons.Tier(season)}  ·  {time}";

            var arena = Ui.Gm.Arena;
            int trophies = arena != null && arena.Ready ? arena.Trophies : p.arena.trophies;
            string city = string.IsNullOrEmpty(p.arena.city) ? "PICK A CITY" : Cities.Name(p.arena.city).ToUpperInvariant();
            arenaText.text = $"ARENA  ·  {League.TierFor(trophies).Name.ToUpperInvariant()}  ·  {UIKit.FormatNumber(trophies)} TROPHIES  ·  {city}";
            bool unsettled = false;
            if (arena != null) foreach (var d in arena.Defenses) if (!p.arena.IsSettled(d.RaidId)) { unsettled = true; break; }
            arenaDot.gameObject.SetActive(unsettled || !string.IsNullOrEmpty(LeagueRewards.Pending(p, League.SeasonId(DateTime.UtcNow))));
        }

        protected override void OnTick(float dt)
        {
            t += dt;
            float s = 1f + 0.035f * Mathf.Sin(t * 3.2f);
            play.transform.localScale = new Vector3(s, s, 1f);
            emblem.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.2f) * 5f);
        }

        public override bool OnBack()
        {
            Ui.ConfirmQuit();
            return true;
        }
    }

    // ======================================================================
    public sealed class LevelSelectScreen : UIScreen
    {
        readonly RectTransform grid;
        readonly ScrollRect scroll;

        public LevelSelectScreen(UIRoot ui, Transform parent) : base(ui, parent, "LevelSelect")
        {
            UIKit.Image(Root, Theme.Gradient(new Color(0.08f, 0.16f, 0.36f), Theme.Ink), Color.white, "Background", true).rectTransform.Stretch();
            var safe = UIKit.Rect("Safe", Root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();

            UIKit.Text(safe, "SELECT LEVEL", Theme.H2, Color.white, TextAnchor.MiddleCenter, true).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(800f, 100f));
            var back = UIKit.Button(safe, "‹ BACK", Theme.Card, () => Hide(), Theme.Caption);
            back.GetComponent<RectTransform>().Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -50f), new Vector2(220f, 110f));

            var scrollRt = UIKit.Rect("Scroll", safe).Stretch(40f, 200f, 40f, 40f);
            scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            var viewport = UIKit.Rect("Viewport", scrollRt).Stretch();
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);

            grid = UIKit.Rect("Grid", viewport);
            grid.anchorMin = new Vector2(0f, 1f);
            grid.anchorMax = new Vector2(1f, 1f);
            grid.pivot = new Vector2(0.5f, 1f);
            grid.anchoredPosition = Vector2.zero;
            grid.sizeDelta = Vector2.zero;
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(300f, 340f);
            layout.spacing = new Vector2(30f, 34f);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.padding = new RectOffset(0, 0, 10, 60);
            grid.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = grid;
        }

        protected override void OnShow()
        {
            for (int i = grid.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(grid.GetChild(i).gameObject);
            var p = Ui.Gm.Profile;
            for (int n = 1; n <= LevelCatalog.Count; n++) BuildCell(n, p);
            scroll.verticalNormalizedPosition = 1f;
        }

        void BuildCell(int n, PlayerProfile p)
        {
            var info = LevelCatalog.Info(n);
            bool unlocked = p.IsUnlocked(n);
            bool current = n == p.currentLevel;
            int level = n;
            var color = !unlocked ? Theme.Locked : current ? Theme.Primary : Theme.Card;
            var cell = UIKit.Button(grid, "", color, () => OnCellClicked(level), name: $"Level_{n}");

            var num = UIKit.Text(cell.transform, unlocked ? n.ToString() : "", Theme.H1, Color.white, TextAnchor.MiddleCenter, true);
            num.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(280f, 120f));
            if (!unlocked)
            {
                var ring = UIKit.Image(cell.transform, Theme.Ring, Theme.Muted, "LockShackle");
                ring.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(70f, 70f));
                var body = UIKit.Image(cell.transform, Theme.Rounded, Theme.Muted, "LockBody");
                body.pixelsPerUnitMultiplier = 4f;
                body.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -95f), new Vector2(96f, 72f));
            }

            UIKit.Text(cell.transform, info.Name, Theme.Small - 4, unlocked ? Color.white : Theme.Muted).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(270f, 80f));

            int s = p.Stars(n);
            for (int k = 0; k < 3; k++)
            {
                var star = UIKit.Image(cell.transform, Theme.Star, k < s ? Theme.Gold : new Color(1f, 1f, 1f, 0.18f), "Star");
                star.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2((k - 1) * 70f, 24f), new Vector2(62f, 62f));
            }

            if (info.HasBoss)
            {
                var tag = UIKit.Panel(cell.transform, Theme.Danger, "BossTag", 3f);
                tag.raycastTarget = false;
                tag.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(8f, 12f), new Vector2(120f, 52f));
                UIKit.Text(tag.transform, "BOSS", Theme.Small - 6, Color.white).rectTransform.Stretch();
            }
        }

        void OnCellClicked(int n)
        {
            var p = Ui.Gm.Profile;
            if (!p.IsUnlocked(n))
            {
                Ui.Toast.Show($"Win level {n - 1} to unlock");
                return;
            }
            Ui.Gm.SelectLevel(n);
            Hide();
            Ui.Menu.Refresh();
        }

        public override bool OnBack()
        {
            Hide();
            return true;
        }
    }

    // ======================================================================
    public sealed class DialogScreen : UIScreen
    {
        readonly Text title, message;
        readonly Button confirm, cancel;
        Action onConfirm, onCancel;

        public DialogScreen(UIRoot ui, Transform parent) : base(ui, parent, "Dialog")
        {
            var scrim = UIKit.Image(Root, Theme.White, Theme.Scrim, "Scrim", true);
            scrim.rectTransform.Stretch();
            var panel = UIKit.Panel(Root, Theme.Panel, "Panel");
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880f, 600f));
            title = UIKit.Text(panel.transform, "", Theme.H2, Color.white, TextAnchor.MiddleCenter, true);
            title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(800f, 100f));
            message = UIKit.Text(panel.transform, "", Theme.Body - 4, Theme.Muted);
            message.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(760f, 180f));
            confirm = UIKit.Button(panel.transform, "OK", Theme.Primary, () => Close(true), Theme.H3);
            confirm.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(-15f, 50f), new Vector2(360f, 140f));
            cancel = UIKit.Button(panel.transform, "CANCEL", Theme.Card, () => Close(false), Theme.H3);
            cancel.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(15f, 50f), new Vector2(360f, 140f));
        }

        public void Open(string heading, string body, string confirmLabel, Color confirmColor, Action confirmed, string cancelLabel, Action cancelled = null)
        {
            title.text = heading;
            message.text = body;
            confirm.Label().text = confirmLabel;
            confirm.GetComponent<Image>().color = confirmColor;
            cancel.Label().text = cancelLabel;
            onConfirm = confirmed;
            onCancel = cancelled;
            Show();
        }

        void Close(bool ok)
        {
            Hide();
            var cb = ok ? onConfirm : onCancel;
            onConfirm = onCancel = null;
            cb?.Invoke();
        }

        public override bool OnBack()
        {
            Close(false);
            return true;
        }
    }

    // ======================================================================
    /// <summary>Short message at the bottom of the screen that fades after a couple of seconds.</summary>
    public sealed class Toast
    {
        readonly RectTransform root;
        readonly CanvasGroup group;
        readonly Text text;
        float life;

        public Toast(Transform parent)
        {
            var bg = UIKit.Panel(parent, new Color(0.05f, 0.07f, 0.14f, 0.92f), "Toast", 1.6f);
            bg.raycastTarget = false;
            root = bg.rectTransform;
            root.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(860f, 120f));
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.alpha = 0f;
            text = UIKit.Text(root, "", Theme.Body - 4, Color.white);
            text.rectTransform.Stretch(24f, 0f, 24f, 0f);
            root.gameObject.SetActive(false);
        }

        public void Show(string message, float seconds = 2.2f)
        {
            text.text = message;
            life = seconds;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
        }

        public void Tick(float dt)
        {
            if (!root.gameObject.activeSelf) return;
            life -= dt;
            group.alpha = Mathf.Clamp01(life * 4f) * Mathf.Clamp01((2.4f - life) * 8f + 0.2f);
            if (life <= 0f) root.gameObject.SetActive(false);
        }
    }
}

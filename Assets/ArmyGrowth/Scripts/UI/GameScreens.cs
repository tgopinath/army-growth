using UnityEngine;
using UnityEngine.UI;

namespace ArmyGrowth
{
    // ======================================================================
    /// <summary>
    /// In-run HUD: pause, level progress, coins, boss health, weapon card, shield and speed badges,
    /// and the army-size bubble that follows the crowd. Only the pause button takes touches, so
    /// drags anywhere else steer the army.
    /// </summary>
    public sealed class HudScreen : UIScreen
    {
        readonly Text levelText, coinText, bossName, bossState, weaponName, weaponLevel, armyText, shieldText, speedText;
        readonly ProgressBar progress, bossBar, speedBar;
        readonly RectTransform bossPanel, weaponCard, armyBubble, shieldBadge, speedBadge;
        readonly Image[] pips = new Image[GameConfig.WeaponMaxLevel];
        WeaponType lastWeapon;
        int lastWeaponLevel, lastCount = -1;
        // Last values written to labels: text is only rebuilt when a value changes (no per-frame garbage).
        int shownLevel = -1, shownCoins = -1, shownBossPct = -1, shownBossMode = -1, shownShield = -1;
        string shownBossName;
        float weaponPop, armyPop;

        protected override bool ScaleIn => false;
        protected override float FadeSpeed => 10f;

        public HudScreen(UIRoot ui, Transform parent) : base(ui, parent, "HUD")
        {
            // Army bubble lives on the full-screen root so it can follow the army anywhere.
            var bubble = UIKit.Panel(Root, Theme.Primary, "ArmyBubble", 1.5f);
            bubble.raycastTarget = false;
            armyBubble = bubble.rectTransform;
            armyBubble.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(150f, 86f));
            armyText = UIKit.Text(armyBubble, "0", Theme.H3 - 6, Color.white, TextAnchor.MiddleCenter, true);
            armyText.rectTransform.Stretch(10f, 0f, 10f, 4f);
            var tail = UIKit.Image(armyBubble, Theme.Rounded, Theme.Primary, "Tail");
            tail.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(30f, 30f));
            tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tail.transform.SetAsFirstSibling();

            var safe = UIKit.Rect("Safe", Root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();

            var pause = UIKit.Button(safe, "", Theme.PanelSoft, () => Ui.Gm.PauseGame(), name: "Pause");
            pause.GetComponent<RectTransform>().Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -32f), new Vector2(118f, 118f));
            for (int i = -1; i <= 1; i += 2)
            {
                var b = UIKit.Image(pause.transform, Theme.Rounded, Color.white, "Bar");
                b.pixelsPerUnitMultiplier = 6f;
                b.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(i * 16f, 0f), new Vector2(18f, 52f));
            }

            levelText = UIKit.Text(safe, "", Theme.Caption, Color.white, TextAnchor.MiddleCenter, true);
            levelText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(560f, 56f));
            progress = UIKit.Bar(safe, new Color(0f, 0f, 0f, 0.35f), Theme.Success);
            progress.Root.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(500f, 34f));

            coinText = UIKit.Pill(safe, null, Color.clear, "0", out var coinPill);
            coinPill.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -40f), new Vector2(250f, 92f));
            UIKit.Coin(coinPill.Find("Icon"), 64f).Stretch();

            // Boss panel
            var bp = UIKit.Panel(safe, Theme.PanelSoft, "BossPanel", 1.4f);
            bp.raycastTarget = false;
            bossPanel = bp.rectTransform;
            bossPanel.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(900f, 150f));
            bossName = UIKit.Text(bossPanel, "", Theme.Body, Color.white, TextAnchor.MiddleLeft, true);
            bossName.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -14f), new Vector2(560f, 60f));
            bossState = UIKit.Text(bossPanel, "", Theme.Small, Theme.Warning, TextAnchor.MiddleRight, true);
            bossState.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -14f), new Vector2(300f, 60f));
            bossBar = UIKit.Bar(bossPanel, new Color(0f, 0f, 0f, 0.45f), Theme.Danger);
            bossBar.Root.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(836f, 46f));
            bossPanel.gameObject.SetActive(false);

            // Weapon card
            var wc = UIKit.Panel(safe, Theme.PanelSoft, "WeaponCard", 1.4f);
            wc.raycastTarget = false;
            weaponCard = wc.rectTransform;
            weaponCard.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(32f, 40f), new Vector2(440f, 150f));
            weaponName = UIKit.Text(weaponCard, "", Theme.Caption, Color.white, TextAnchor.MiddleLeft, true);
            weaponName.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -12f), new Vector2(300f, 56f));
            weaponLevel = UIKit.Text(weaponCard, "", Theme.Caption, Theme.Gold, TextAnchor.MiddleRight, true);
            weaponLevel.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -12f), new Vector2(120f, 56f));
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i] = UIKit.Image(weaponCard, Theme.Rounded, Color.white, "Pip");
                pips[i].pixelsPerUnitMultiplier = 8f;
                pips[i].rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(26f + i * 39f, 26f), new Vector2(31f, 30f));
            }

            shieldText = Badge(safe, Theme.Cyan, out shieldBadge, 210f);
            speedText = Badge(safe, Theme.Warning, out speedBadge, 320f);
            speedText.text = "SPEED BOOST";
            speedBar = UIKit.Bar(speedBadge, new Color(0f, 0f, 0f, 0.3f), Color.white);
            speedBar.Root.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(240f, 12f));
        }

        static Text Badge(Transform parent, Color color, out RectTransform root, float y)
        {
            var bg = UIKit.Panel(parent, color, "Badge", 2f);
            bg.raycastTarget = false;
            root = bg.rectTransform;
            root.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(32f, y), new Vector2(300f, 86f));
            var t = UIKit.Text(root, "", Theme.Caption - 2, Theme.Ink);
            t.rectTransform.Stretch(12f, 0f, 12f, 8f);
            root.gameObject.SetActive(false);
            return t;
        }

        protected override void OnShow()
        {
            lastCount = -1;
            lastWeaponLevel = -1;
            shownLevel = shownCoins = shownBossPct = shownBossMode = shownShield = -1;
            shownBossName = null;
        }

        protected override void OnTick(float dt)
        {
            var gm = Ui.Gm;
            var r = gm.Runner;
            if (r == null) return;
            var army = r.Army;

            int levelKey = r.Def.IsSeason ? 1000 + r.Def.SeasonLevel : r.Def.Number;
            if (shownLevel != levelKey) { shownLevel = levelKey; levelText.text = r.Def.Title; }
            progress.Set(r.Progress);
            int coins = gm.Profile.coins + Mathf.FloorToInt(r.KillCoins);
            if (coins != shownCoins) { shownCoins = coins; coinText.text = UIKit.FormatNumber(coins); }

            // Boss
            bool boss = r.Boss != null && r.Boss.Active && r.Boss.Alive;
            if (bossPanel.gameObject.activeSelf != boss) bossPanel.gameObject.SetActive(boss);
            if (boss)
            {
                if (!ReferenceEquals(shownBossName, r.Boss.Name)) { shownBossName = r.Boss.Name; bossName.text = r.Boss.Name.ToUpperInvariant(); }
                bossBar.Set(r.Boss.HpFraction);
                int mode = r.Boss.Invulnerable ? 2 : r.Boss.Enraged ? 1 : 0;
                int pct = Mathf.CeilToInt(r.Boss.HpFraction * 100f);
                if (mode != shownBossMode || (mode == 0 && pct != shownBossPct))
                {
                    shownBossMode = mode;
                    shownBossPct = pct;
                    bossBar.Fill.color = mode == 2 ? Theme.Cyan : mode == 1 ? Theme.Warning : Theme.Danger;
                    bossState.text = mode == 2 ? "SHIELDED" : mode == 1 ? "ENRAGED" : pct + "%";
                }
            }

            // Weapon
            if (army.Weapon != lastWeapon || army.WeaponLevel != lastWeaponLevel)
            {
                if (lastWeaponLevel >= 0) weaponPop = 1f;
                lastWeapon = army.Weapon;
                lastWeaponLevel = army.WeaponLevel;
                weaponName.text = GameConfig.Weapon(army.Weapon).Name.ToUpperInvariant();
                weaponLevel.text = "LV " + army.WeaponLevel;
                var wc = GameConfig.Weapon(army.Weapon).Color;
                for (int i = 0; i < pips.Length; i++) pips[i].color = i < army.WeaponLevel ? wc : new Color(1f, 1f, 1f, 0.15f);
            }
            weaponPop = Mathf.Max(0f, weaponPop - dt * 3f);
            float ws = 1f + 0.12f * Mathf.Sin(weaponPop * Mathf.PI);
            weaponCard.localScale = new Vector3(ws, ws, 1f);

            // Badges
            bool shield = army.Shield > 0;
            if (shieldBadge.gameObject.activeSelf != shield) shieldBadge.gameObject.SetActive(shield);
            if (shield && army.Shield != shownShield) { shownShield = army.Shield; shieldText.text = "SHIELD +" + army.Shield; }
            bool speed = army.SpeedBoostTime > 0f;
            if (speedBadge.gameObject.activeSelf != speed) speedBadge.gameObject.SetActive(speed);
            if (speed)
            {
                speedBar.Set(army.SpeedBoostTime / 5f);
            }

            // Army bubble
            bool showArmy = army.Count > 0;
            if (armyBubble.gameObject.activeSelf != showArmy) armyBubble.gameObject.SetActive(showArmy);
            if (showArmy) PlaceArmyBubble(gm.Cam, army, dt);
        }

        void PlaceArmyBubble(Camera cam, Army army, float dt)
        {
            if (army.Count != lastCount)
            {
                if (lastCount >= 0) armyPop = 1f;
                lastCount = army.Count;
                armyText.text = UIKit.FormatNumber(army.Count);
                float w = Mathf.Max(130f, 70f + armyText.preferredWidth);
                armyBubble.sizeDelta = new Vector2(w, 86f);
            }
            armyPop = Mathf.Max(0f, armyPop - dt * 4f);
            float s = 1f + 0.2f * Mathf.Sin(armyPop * Mathf.PI);
            armyBubble.localScale = new Vector3(s, s, 1f);

            var world = army.Center + new Vector3(0f, 1.9f + army.Radius * 0.15f, army.Radius * 0.35f);
            var screen = cam.WorldToScreenPoint(world);
            if (screen.z < 0f) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screen, null, out var local))
                armyBubble.anchoredPosition = local + new Vector2(0f, 20f);
        }

        public override bool OnBack() => false; // GameManager pauses
    }

    // ======================================================================
    public sealed class PauseScreen : UIScreen
    {
        readonly Text subtitle;

        public PauseScreen(UIRoot ui, Transform parent) : base(ui, parent, "Pause")
        {
            UIKit.Image(Root, Theme.White, Theme.Scrim, "Scrim", true).rectTransform.Stretch();
            var panel = UIKit.Panel(Root, Theme.Panel, "Panel");
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 900f));
            UIKit.Text(panel.transform, "PAUSED", Theme.H1, Color.white, TextAnchor.MiddleCenter, true).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(700f, 120f));
            subtitle = UIKit.Text(panel.transform, "", Theme.Caption, Theme.Muted);
            subtitle.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(700f, 60f));

            var resume = UIKit.Button(panel.transform, "RESUME", Theme.Success, () => Ui.Gm.ResumeGame(), Theme.H2);
            resume.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(620f, 170f));
            var restart = UIKit.Button(panel.transform, "RESTART", Theme.Primary, () => Ui.Gm.Restart(), Theme.H3);
            restart.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -140f), new Vector2(620f, 140f));
            var menu = UIKit.Button(panel.transform, "MAIN MENU", Theme.Card, () => Ui.Gm.ReturnToMenu(), Theme.H3);
            menu.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -310f), new Vector2(620f, 140f));
        }

        protected override void OnShow()
        {
            var r = Ui.Gm.Runner;
            subtitle.text = r != null ? $"{r.Def.Title}  ·  {Mathf.RoundToInt(r.Progress * 100f)}% COMPLETE" : "";
        }

        public override bool OnBack()
        {
            Ui.Gm.ResumeGame();
            return true;
        }
    }

    // ======================================================================
    public sealed class ResultScreen : UIScreen
    {
        static readonly string[] Tips =
        {
            "Multiply early: ×2 on a small army is worth less than ×2 later.",
            "Shoot red gates before you reach them to turn them positive.",
            "Rockets shred armoured enemies; rifles barely scratch them.",
            "Watch the red circles: step out before the boss strikes.",
            "Barrels hurt both sides. Blow them up early!",
            "Walls eat one soldier per point. Shoot them down or go around."
        };

        readonly Text title, subtitle, coinText, stats, tip;
        readonly Image[] stars = new Image[3];
        readonly Image banner;
        readonly Button primary, secondary, bonus;
        readonly RectTransform coinRow;
        LevelResult result;
        float t, coinShown;
        int bonusCoins, coinShownInt = -1;

        public ResultScreen(UIRoot ui, Transform parent) : base(ui, parent, "Result")
        {
            UIKit.Image(Root, Theme.White, Theme.Scrim, "Scrim", true).rectTransform.Stretch();
            var panel = UIKit.Panel(Root, Theme.Panel, "Panel");
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(900f, 1400f));

            banner = UIKit.Panel(panel.transform, Theme.Success, "Banner", 1.2f);
            banner.raycastTarget = false;
            banner.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(720f, 170f));
            title = UIKit.Text(banner.transform, "", Theme.H1, Color.white, TextAnchor.MiddleCenter, true);
            title.rectTransform.Stretch(0f, 0f, 0f, 8f);

            subtitle = UIKit.Text(panel.transform, "", Theme.Caption, Theme.Muted);
            subtitle.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(820f, 60f));

            for (int i = 0; i < 3; i++)
            {
                stars[i] = UIKit.Image(panel.transform, Theme.Star, Theme.Gold, "Star");
                float size = i == 1 ? 210f : 170f;
                stars[i].rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 220f, i == 1 ? -300f : -280f), new Vector2(size, size));
            }

            var row = UIKit.Panel(panel.transform, Theme.Card, "CoinRow", 1.6f);
            row.raycastTarget = false;
            coinRow = row.rectTransform;
            coinRow.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -450f), new Vector2(520f, 120f));
            UIKit.Coin(coinRow, 80f).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(80f, 80f));
            coinText = UIKit.Text(coinRow, "", Theme.H2, Theme.Gold, TextAnchor.MiddleCenter, true);
            coinText.rectTransform.Stretch(110f, 0f, 20f, 6f);

            stats = UIKit.Text(panel.transform, "", Theme.Caption, Color.white);
            stats.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -770f), new Vector2(820f, 120f));
            tip = UIKit.Text(panel.transform, "", Theme.Small, Theme.Muted);
            tip.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -890f), new Vector2(780f, 110f));

            // Optional rewarded-video action: x3 coins on victory, revive on defeat.
            bonus = UIKit.Button(panel.transform, "", Theme.Warning, OnBonus, Theme.H3, Theme.Ink);
            bonus.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -600f), new Vector2(640f, 140f));

            primary = UIKit.Button(panel.transform, "", Theme.Success, OnPrimary, Theme.H2);
            primary.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 200f), new Vector2(640f, 170f));
            secondary = UIKit.Button(panel.transform, "", Theme.Card, OnSecondary, Theme.H3);
            secondary.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(640f, 130f));
        }

        public void Show(LevelResult r)
        {
            result = r;
            t = 0f;
            coinShown = 0f;
            coinShownInt = -1;
            bonusCoins = 0;
            bool season = r.SeasonLevel > 0;
            bool last = season ? r.SeasonLevel >= Seasons.OpCount : r.Level >= LevelCatalog.Count;

            banner.color = r.Won ? Theme.Success : Theme.Danger;
            title.text = r.Won ? (r.BossLevel ? "BOSS DEFEATED!" : "VICTORY!") : "DEFEATED";
            subtitle.text = r.Won
                ? (r.NewBest ? $"{r.Label} · NEW BEST!" : $"{r.Label} COMPLETE") + (r.Multiplier > 1 ? $"  ·  ×{r.Multiplier} BONUS" : "")
                : $"{r.Label} · REACHED {Mathf.RoundToInt(r.Progress * 100f)}%";
            stats.text = r.Won
                ? $"Soldiers left {r.ArmyLeft}   ·   Peak {r.PeakArmy}\nEnemies defeated {r.Kills}   ·   {Mathf.RoundToInt(r.Seconds)}s"
                : $"Peak army {r.PeakArmy}   ·   Enemies defeated {r.Kills}";
            // Wins are recorded at once, so the season XP they earned can be shown (defeats bank it on leaving).
            if (r.Won && Ui.Gm.LastSeasonGain.Xp > 0)
                stats.text += $"\n+{Ui.Gm.LastSeasonGain.Xp} SEASON XP  ·  TIER {Ui.Gm.LastSeasonGain.TierAfter}";
            tip.text = r.Won ? (r.Stars < 3 ? "Keep 75% of your peak army for 3 stars." : "Perfect command!") : "TIP: " + Tips[(r.Level + r.Kills) % Tips.Length];
            foreach (var s in stars) s.gameObject.SetActive(r.Won);
            coinRow.gameObject.SetActive(r.Coins > 0);

            primary.Label().text = r.Won ? (last ? (season ? "SEASON" : "PLAY AGAIN") : "NEXT LEVEL") : "RETRY";
            primary.GetComponent<Image>().color = r.Won ? Theme.Success : Theme.Primary;
            secondary.Label().text = r.Won ? "REPLAY" : "MAIN MENU";
            RefreshBonus();
            base.Show();
            UpdateStars();
        }

        void RefreshBonus()
        {
            RefreshBonusButton();
            // Close the gap when there is no ad button (no fill, bonus claimed, revive used).
            bool shown = bonus.gameObject.activeSelf;
            stats.rectTransform.anchoredPosition = new Vector2(0f, shown ? -770f : -620f);
            tip.rectTransform.anchoredPosition = new Vector2(0f, shown ? -890f : -740f);
        }

        void RefreshBonusButton()
        {
            var gm = Ui.Gm;
            bool ready = gm.Money.RewardedReady;
            if (result.Won)
            {
                bool show = ready && !gm.BonusClaimed && result.Coins > 0;
                bonus.gameObject.SetActive(show);
                bonus.Label().text = $"\u00D73 COINS  \u00B7  WATCH AD";
            }
            else if (ready)
            {
                bonus.gameObject.SetActive(gm.CanRevive);
                bonus.Label().text = "REVIVE  \u00B7  WATCH AD";
                bonus.interactable = true;
            }
            else
            {
                // Ads off: revive is bought with coins.
                int cost = gm.ReviveCost;
                bool afford = gm.Profile.coins >= cost;
                bonus.gameObject.SetActive(gm.CanRevive);
                bonus.Label().text = afford ? $"REVIVE  \u00B7  {UIKit.FormatNumber(cost)} COINS" : $"REVIVE  \u00B7  NEED {UIKit.FormatNumber(cost)} COINS";
                bonus.interactable = afford;
            }
        }

        void OnBonus()
        {
            if (result.Won)
                Ui.Gm.TripleCoinsWithAd(extra =>
                {
                    bonusCoins = extra;
                    Ui.Toast.Show($"+{UIKit.FormatNumber(extra)} bonus coins!");
                    RefreshBonus();
                });
            else Ui.Gm.Revive();
        }

        // Moving on to another level may show a paced interstitial first (never with Remove Ads).
        void OnPrimary()
        {
            int level = result.Level;
            if (result.SeasonLevel > 0)
            {
                // Season levels never show interstitials.
                if (!result.Won) Ui.Gm.Restart();
                else if (result.SeasonLevel < Seasons.OpCount) Ui.Gm.NextLevel();
                else Ui.Gm.OpenSeasonHub();
                return;
            }
            if (result.Won && result.Level < LevelCatalog.Count) Ui.Gm.Money.BetweenLevels(level, Ui.Gm.NextLevel);
            else Ui.Gm.Money.BetweenLevels(level, Ui.Gm.Restart);
        }

        void OnSecondary()
        {
            if (result.Won && result.SeasonLevel > 0) Ui.Gm.Restart();
            else if (result.Won) Ui.Gm.Money.BetweenLevels(result.Level, Ui.Gm.Restart);
            else Ui.Gm.ReturnToMenu();
        }

        protected override void OnTick(float dt)
        {
            t += dt;
            UpdateStars();
            if (result.Coins > 0)
            {
                int total = result.Coins + bonusCoins;
                coinShown = Mathf.MoveTowards(coinShown, total, Mathf.Max(total * 1.2f, 30f) * dt);
                int shown = Mathf.RoundToInt(coinShown);
                if (shown != coinShownInt) { coinShownInt = shown; coinText.text = "+" + UIKit.FormatNumber(shown); }
            }
        }

        void UpdateStars()
        {
            if (!result.Won) return;
            for (int i = 0; i < 3; i++)
            {
                bool earned = i < result.Stars;
                float local = t - 0.35f - i * 0.28f;
                if (earned && local > 0f && local - Time.unscaledDeltaTime <= 0f) UIKit.PlaySound?.Invoke(Sfx.Star);
                float pop = earned ? (local <= 0f ? 0f : local < 0.25f ? Mathf.Lerp(0.2f, 1.25f, local / 0.25f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((local - 0.25f) * 6f))) : 1f;
                stars[i].color = earned ? Theme.Gold : new Color(1f, 1f, 1f, 0.12f);
                stars[i].rectTransform.localScale = new Vector3(pop, pop, 1f);
            }
        }

        public override bool OnBack()
        {
            Ui.Gm.ReturnToMenu();
            return true;
        }
    }

    // ======================================================================
    /// <summary>
    /// First-run onboarding: three short, contextual steps (steer, gates, combat) with gentle
    /// slow motion while a tip is up. Each step is remembered once completed. Never blocks touches.
    /// </summary>
    public sealed class TutorialOverlay : UIScreen
    {
        public enum Step { Steer = 1, Gates = 2, Combat = 4 }

        readonly RectTransform hand, steerGroup, callout;
        readonly Text calloutText;
        Step? active;
        float stepTime, dragged;

        /// <summary>Simulation speed while a tip is showing (1 = normal).</summary>
        public float TimeScale { get; private set; } = 1f;

        protected override bool ScaleIn => false;
        protected override bool BlocksInput => false;

        public TutorialOverlay(UIRoot ui, Transform parent) : base(ui, parent, "Tutorial")
        {
            steerGroup = UIKit.Rect("Steer", Root).Stretch();
            var label = UIKit.Text(steerGroup, "‹  DRAG TO STEER  ›", Theme.H2, Color.white, TextAnchor.MiddleCenter, true);
            label.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 560f), new Vector2(1000f, 100f));
            var track = UIKit.Image(steerGroup, Theme.Rounded, new Color(1f, 1f, 1f, 0.25f), "Track");
            track.pixelsPerUnitMultiplier = 4f;
            track.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 440f), new Vector2(520f, 18f));
            var h = UIKit.Image(steerGroup, Theme.Circle, new Color(1f, 1f, 1f, 0.95f), "Hand");
            hand = h.rectTransform;
            hand.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 440f), new Vector2(110f, 110f));
            UIKit.Image(hand, Theme.Ring, Theme.Primary, "Ring").rectTransform.Stretch(-14f, -14f, -14f, -14f);

            var c = UIKit.Panel(Root, new Color(0.05f, 0.08f, 0.18f, 0.9f), "Callout", 1.4f);
            c.raycastTarget = false;
            callout = c.rectTransform;
            callout.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(900f, 200f));
            calloutText = UIKit.Text(callout, "", Theme.Body, Color.white);
            calloutText.rectTransform.Stretch(30f, 10f, 30f, 14f);

            steerGroup.gameObject.SetActive(false);
            callout.gameObject.SetActive(false);
        }

        /// <summary>Called by GameManager each frame of a run.</summary>
        public void Run(float dt, LevelRunner r, float steer, PlayerProfile profile)
        {
            TimeScale = 1f;
            if (profile.TutorialDone || r.Phase != RunPhase.Running) { if (active.HasValue) Finish(profile, false); return; }

            if (!active.HasValue)
            {
                if (!profile.HasTutorialStep((int)Step.Steer)) Begin(Step.Steer);
                else if (!profile.HasTutorialStep((int)Step.Gates) && NextGateDistance(r) < 16f) Begin(Step.Gates);
                else if (!profile.HasTutorialStep((int)Step.Combat) && EnemyNear(r, 24f)) Begin(Step.Combat);
                if (!active.HasValue) return;
            }

            stepTime += dt;
            switch (active.Value)
            {
                case Step.Steer:
                    dragged += Mathf.Abs(steer);
                    hand.anchoredPosition = new Vector2(Mathf.Sin(stepTime * 2.6f) * 220f, 440f);
                    if (dragged > 3f || stepTime > 6f) Finish(profile, true);
                    break;
                case Step.Gates:
                    TimeScale = 0.4f;
                    if (r.Gates.Passed > 0 || stepTime > 3.5f) Finish(profile, true);
                    break;
                case Step.Combat:
                    TimeScale = 0.5f;
                    if (stepTime > 2.6f) Finish(profile, true);
                    break;
            }
            float pulse = 1f + 0.03f * Mathf.Sin(stepTime * 6f);
            callout.localScale = new Vector3(pulse, pulse, 1f);
        }

        void Begin(Step s)
        {
            active = s;
            stepTime = 0f;
            dragged = 0f;
            steerGroup.gameObject.SetActive(s == Step.Steer);
            callout.gameObject.SetActive(s != Step.Steer);
            calloutText.text = s == Step.Gates
                ? "Steer through BLUE gates to grow your army.\nAvoid the RED ones!"
                : "Your soldiers fire automatically.\nDon't let enemies reach them!";
            Show();
        }

        void Finish(PlayerProfile profile, bool completed)
        {
            if (completed && active.HasValue)
            {
                profile.MarkTutorialStep((int)active.Value);
                Ui.Gm.MarkDirty();
            }
            active = null;
            TimeScale = 1f;
            Hide();
        }

        static float NextGateDistance(LevelRunner r)
        {
            foreach (var row in r.Gates.Rows)
                if (!row.Done) return row.Z - r.Army.Center.z;
            return float.MaxValue;
        }

        static bool EnemyNear(LevelRunner r, float range)
        {
            var e = r.Enemies.Enemies;
            float z = r.Army.Center.z;
            for (int i = 0; i < e.Length; i++)
                if (e[i].Alive && e[i].Pos.z - z < range && e[i].Pos.z > z - 2f) return true;
            return false;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ArmyGrowth
{
    /// <summary>
    /// The monthly season: theme header with tier, XP bar and countdown to next month, then four tabs:
    /// the 30-tier free pass, daily/weekly missions, the ten season levels, and the record of past seasons.
    /// Everything stretches with the screen width, so it fits 360 px phones up to tablets.
    /// </summary>
    public sealed class SeasonScreen : PageScreen
    {
        enum Tab { Pass = 0, Missions = 1, Levels = 2, Record = 3 }

        static readonly string[] TabNames = { "PASS", "MISSIONS", "LEVELS", "RECORD" };

        readonly Image background, header, tierDisc;
        readonly Text tierNumber, themeName, monthText, countdown, xpText;
        readonly ProgressBar xpBar;
        readonly Button[] tabs = new Button[TabNames.Length];
        readonly Image[] tabDots = new Image[TabNames.Length];
        readonly ScrollList list;
        readonly List<Action> live = new List<Action>();

        Tab tab;
        string shownSeason, shownDay;
        float tick;

        public SeasonScreen(UIRoot ui, Transform parent) : base(ui, parent, "Season", "SEASON")
        {
            background = Root.Find("Background").GetComponent<Image>();

            header = UIKit.Panel(Safe, Theme.Card, "Header", 1.4f);
            header.raycastTarget = false;
            Band(header.rectTransform, 30f, 30f, 160f, 320f);

            tierDisc = UIKit.Image(header.transform, Theme.Circle, Theme.Primary, "TierDisc");
            tierDisc.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(210f, 210f));
            UIKit.Image(tierDisc.transform, Theme.Ring, new Color(1f, 1f, 1f, 0.35f), "Ring").rectTransform.Stretch();
            UIKit.Text(tierDisc.transform, "TIER", Theme.Small - 6, new Color(1f, 1f, 1f, 0.85f)).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(180f, 40f));
            tierNumber = UIKit.Text(tierDisc.transform, "0", Theme.H1, Color.white, TextAnchor.MiddleCenter, true);
            tierNumber.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(200f, 110f));

            themeName = UIKit.Text(header.transform, "", Theme.H3, Color.white, TextAnchor.MiddleLeft, true);
            Band(themeName.rectTransform, 264f, 24f, 18f, 76f);
            themeName.resizeTextForBestFit = true;
            themeName.resizeTextMinSize = Theme.Caption;
            themeName.resizeTextMaxSize = Theme.H3;
            themeName.verticalOverflow = VerticalWrapMode.Truncate;
            monthText = UIKit.Text(header.transform, "", Theme.Small - 2, Theme.Muted, TextAnchor.MiddleLeft);
            Band(monthText.rectTransform, 264f, 24f, 94f, 44f);
            countdown = UIKit.Text(header.transform, "", Theme.Caption - 2, Theme.Gold, TextAnchor.MiddleLeft, true);
            Band(countdown.rectTransform, 264f, 24f, 140f, 52f);
            countdown.resizeTextForBestFit = true;
            countdown.resizeTextMinSize = Theme.Small - 10;
            countdown.resizeTextMaxSize = Theme.Caption - 2;
            countdown.verticalOverflow = VerticalWrapMode.Truncate; // best fit shrinks to one line on narrow phones
            xpBar = UIKit.Bar(header.transform, new Color(0f, 0f, 0f, 0.35f), Theme.Gold);
            Band(xpBar.Root, 264f, 28f, 206f, 34f);
            xpText = UIKit.Text(header.transform, "", Theme.Small - 2, Theme.Muted, TextAnchor.MiddleLeft);
            Band(xpText.rectTransform, 264f, 24f, 246f, 56f);

            for (int i = 0; i < tabs.Length; i++)
            {
                var t = (Tab)i;
                tabs[i] = UIKit.Button(Safe, TabNames[i], Theme.Card, () => Select(t, true), Theme.Small - 4);
                tabs[i].GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2((i - 1.5f) * 232f, -502f), new Vector2(220f, 96f));
                tabDots[i] = UIKit.Image(tabs[i].transform, Theme.Circle, Theme.Danger, "Dot");
                tabDots[i].rectTransform.Place(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-12f, -12f), new Vector2(34f, 34f));
            }
            list = new ScrollList(Safe, 30f, 620f, 30f, 24f);
        }

        /// <summary>Fills a parent horizontally with insets, at a fixed distance from its top.</summary>
        static RectTransform Band(RectTransform rt, float left, float right, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        DateTime Now => Seasons.Clock();
        PlayerProfile P => Ui.Gm.Profile;

        public void SelectTab(int i) => Select((Tab)Mathf.Clamp(i, 0, tabs.Length - 1), true);

        protected override void OnShow() => Select(tab, true);

        void Select(Tab t, bool resetScroll)
        {
            tab = t;
            Rebuild(resetScroll);
        }

        // ------------------------------------------------------------------ header

        void RefreshHeader()
        {
            var p = P;
            var now = Now;
            var s = Seasons.Current(p, now);
            var theme = Seasons.ThemeFor(s.id);
            if (shownSeason != s.id)
            {
                background.sprite = Theme.Gradient(Color.Lerp(new Color(0.08f, 0.16f, 0.36f), theme.Accent, 0.4f), Theme.Ink);
                header.color = Color.Lerp(Theme.Card, theme.Accent, 0.28f);
                tierDisc.color = theme.Accent;
            }
            shownSeason = s.id;
            shownDay = Seasons.DayKey(now);

            int tier = Seasons.Tier(s);
            tierNumber.text = tier.ToString();
            themeName.text = theme.Name.ToUpperInvariant();
            monthText.text = $"{Seasons.MonthLabel(s.id).ToUpperInvariant()}  ·  FREE PASS";
            xpBar.Set(Seasons.TierProgress(s.xp));
            if (tier >= Seasons.Tiers) xpText.text = $"Pass complete!  {UIKit.FormatNumber(s.xp)} XP";
            else
            {
                int into = s.xp - Seasons.XpToReach(tier), need = Seasons.XpForTier(tier + 1);
                xpText.text = $"{UIKit.FormatNumber(into)} / {UIKit.FormatNumber(need)} XP to tier {tier + 1}";
            }
            UpdateCountdown();

            for (int i = 0; i < tabs.Length; i++)
                tabs[i].GetComponent<Image>().color = i == (int)tab ? theme.Accent : Theme.Card;
            tabDots[(int)Tab.Pass].gameObject.SetActive(Seasons.ClaimableCount(p, now) > 0);
            tabDots[(int)Tab.Missions].gameObject.SetActive(false);
            tabDots[(int)Tab.Levels].gameObject.SetActive(Seasons.OpsWon(s) == 0);
            tabDots[(int)Tab.Record].gameObject.SetActive(false);
        }

        void UpdateCountdown()
        {
            var t = Seasons.UntilSeasonEnd(Now, shownSeason);
            var next = Seasons.ThemeFor(Seasons.Id(Seasons.End(shownSeason)));
            countdown.text = $"ENDS IN {Seasons.FormatSpan(t)}  ·  NEXT: {next.Name.ToUpperInvariant()}";
        }

        protected override void OnTick(float dt)
        {
            tick -= dt;
            if (tick > 0f) return;
            tick = 0.5f;
            var now = Now;
            // Month or day rolled over while the screen is open: start the new season / missions at once.
            if (Seasons.Id(now) != shownSeason || Seasons.DayKey(now) != shownDay) { Rebuild(false); return; }
            UpdateCountdown();
            foreach (var a in live) a();
        }

        // ------------------------------------------------------------------ tabs

        void Rebuild(bool resetScroll)
        {
            RefreshCoins();
            RefreshHeader();
            live.Clear();
            list.Clear(resetScroll);
            switch (tab)
            {
                case Tab.Pass: BuildPass(); break;
                case Tab.Missions: BuildMissions(); break;
                case Tab.Levels: BuildLevels(); break;
                default: BuildRecord(); break;
            }
        }

        void BuildPass()
        {
            var p = P;
            var now = Now;
            Seasons.Refresh(p, now);
            var s = p.season;
            var accent = Seasons.ThemeFor(s.id).Accent;

            var prev = p.prevSeason;
            int prevWaiting = Seasons.ClaimableCount(prev);
            if (prevWaiting > 0)
            {
                var row = list.AddRow(190f, Color.Lerp(Theme.Card, Theme.Warning, 0.3f));
                var title = Label(row, $"LAST SEASON · {Seasons.ThemeFor(prev.id).Name.ToUpperInvariant()}", Theme.Body - 8, Color.white, 30f, 24f, 300f, 64f);
                var detail = Label(row, "", Theme.Small - 4, Color.white, 30f, 92f, 300f, 76f);
                string prevId = prev.id;
                Action upd = () => detail.text = $"{prevWaiting} reward{(prevWaiting == 1 ? "" : "s")} waiting · claim within {Seasons.FormatSpan(Seasons.ClaimDeadline(prevId) - Now)}";
                upd();
                live.Add(upd);
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = Theme.Small - 6;
                title.resizeTextMaxSize = Theme.Body - 8;
                RowButton(row, "CLAIM ALL", Theme.Warning, true, () => ClaimAll(true), Theme.Ink);
            }

            int waiting = Seasons.ClaimableCount(s);
            if (waiting >= 2)
            {
                var row = list.AddRow(130f, Color.Lerp(Theme.Card, accent, 0.25f));
                Label(row, $"{waiting} rewards ready", Theme.Body - 6, Color.white, 30f, 0f, 300f, 130f);
                RowButton(row, "CLAIM ALL", Theme.Warning, true, () => ClaimAll(false), Theme.Ink);
            }

            int top = Seasons.Tier(s);
            for (int t = 1; t <= Seasons.Tiers; t++)
            {
                int tier = t;
                var reward = Seasons.RewardFor(s.id, t);
                bool reached = t <= top, claimed = s.claimed[t - 1];
                bool special = reward.Kind != SeasonRewardKind.Coins;
                var row = list.AddRow(170f, claimed ? new Color(0.12f, 0.24f, 0.2f) : special ? Color.Lerp(Theme.Card, accent, 0.18f) : Theme.Card);

                var disc = UIKit.Image(row, Theme.Circle, reached ? accent : Theme.Locked, "Tier");
                disc.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(116f, 116f));
                UIKit.Text(disc.transform, t.ToString(), Theme.Body - 2, Color.white, TextAnchor.MiddleCenter, true).rectTransform.Stretch(0f, 0f, 0f, 4f);
                RewardIcon(row, reward, 154f);

                Label(row, Seasons.RewardText(reward, s.id), Theme.Body - 10, Color.white, 244f, 28f, 290f, 62f, true);
                Label(row, $"Tier {t}  ·  {UIKit.FormatNumber(Seasons.XpToReach(t))} XP", Theme.Small - 2, Theme.Muted, 244f, 92f, 290f, 48f);

                if (claimed) RowButton(row, "CLAIMED", Theme.Locked, false, null);
                else if (reached) RowButton(row, "CLAIM", Theme.Warning, true, () => ClaimOne(tier), Theme.Ink);
                else RowButton(row, "LOCKED", Theme.Locked, false, null);
            }
        }

        void BuildMissions()
        {
            var p = P;
            var now = Now;
            Seasons.Refresh(p, now);
            var m = p.missions;
            var accent = Seasons.ThemeFor(p.season.id).Accent;

            Section("DAILY MISSIONS", () => "NEW IN " + Seasons.FormatSpan(Seasons.UntilNextDay(Now)));
            var daily = Seasons.DailyMissions(now);
            for (int i = 0; i < daily.Length; i++) Mission(daily[i], m.daily[i], m.dailyDone[i], accent);

            Section("WEEKLY MISSIONS", () => "NEW IN " + Seasons.FormatSpan(Seasons.UntilNextWeek(Now)));
            var weekly = Seasons.WeeklyMissions(now);
            for (int i = 0; i < weekly.Length; i++) Mission(weekly[i], m.weekly[i], m.weeklyDone[i], accent);

            var info = list.AddRow(170f, Theme.PanelSoft);
            Label(info, "Every battle earns season XP too: +50 a win, +10 a star, +30 a boss.\nSeason levels pay +120 a win and +20 a star.",
                Theme.Small - 2, Theme.Muted, 30f, 0f, 30f, 170f);
        }

        void Section(string title, Func<string> right)
        {
            var row = list.AddRow(96f, new Color(0f, 0f, 0f, 0.18f));
            Label(row, title, Theme.Caption - 4, Color.white, 30f, 0f, 420f, 96f);
            var t = UIKit.Text(row, right(), Theme.Small - 2, Theme.Gold, TextAnchor.MiddleRight);
            t.rectTransform.Stretch(420f, 0f, 30f, 0f);
            live.Add(() => t.text = right());
        }

        void Mission(MissionDef d, int progress, bool done, Color accent)
        {
            var row = list.AddRow(170f, done ? new Color(0.12f, 0.24f, 0.2f) : Theme.Card);
            var disc = UIKit.Image(row, Theme.Circle, done ? Theme.Success : accent, "Icon");
            disc.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(100f, 100f));
            UIKit.Image(disc.transform, done ? Theme.Star : Theme.Ring, Color.white, "Glyph").rectTransform.Stretch(22f, 22f, 22f, 22f);

            Label(row, d.Text, Theme.Body - 10, Color.white, 146f, 24f, 250f, 60f, true);
            var bar = UIKit.Bar(row, new Color(0f, 0f, 0f, 0.35f), done ? Theme.Success : accent);
            Band(bar.Root, 146f, 410f, 100f, 30f);
            bar.Set(progress / (float)Mathf.Max(1, d.Target));
            var count = UIKit.Text(row, $"{UIKit.FormatNumber(progress)}/{UIKit.FormatNumber(d.Target)}", Theme.Small - 2, Theme.Muted, TextAnchor.MiddleLeft);
            count.rectTransform.Place(new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(-400f, -88f), new Vector2(160f, 54f));

            var pill = UIKit.Panel(row, done ? Theme.Success : new Color(1f, 1f, 1f, 0.1f), "Xp", 2f);
            pill.raycastTarget = false;
            pill.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(210f, 96f));
            UIKit.Text(pill.transform, done ? "DONE" : $"+{d.Xp} XP", Theme.Small - 4, done ? Color.white : Theme.Gold, TextAnchor.MiddleCenter, true)
                .rectTransform.Stretch(6f, 0f, 6f, 4f);
        }

        void BuildLevels()
        {
            var p = P;
            var s = Seasons.Current(p, Now);
            var theme = Seasons.ThemeFor(s.id);

            var rules = list.AddRow(260f, Color.Lerp(Theme.Card, theme.Accent, 0.18f));
            Label(rules, "SEASON RULES", Theme.Caption - 4, Theme.Gold, 30f, 20f, 30f, 50f);
            Label(rules, theme.Blurb, Theme.Small - 2, Color.white, 30f, 70f, 30f, 50f);
            Label(rules,
                $"• {GameConfig.Weapon(theme.Featured).Name} gates in every level\n" +
                $"• {Seasons.ModName(theme.ModA)}: {Seasons.ModText(theme.ModA)}\n" +
                $"• {Seasons.ModName(theme.ModB)}: {Seasons.ModText(theme.ModB)}",
                Theme.Small - 2, Theme.Muted, 30f, 130f, 30f, 150f).alignment = TextAnchor.UpperLeft;

            for (int op = 1; op <= Seasons.OpCount; op++)
            {
                int k = op;
                bool open = Seasons.IsOpUnlocked(s, op), boss = Seasons.OpHasBoss(op);
                int stars = s.opStars[op - 1];
                var row = list.AddRow(170f, open ? Theme.Card : new Color(0.1f, 0.13f, 0.22f));
                var disc = UIKit.Image(row, Theme.Circle, !open ? Theme.Locked : boss ? Theme.Danger : theme.Accent, "Op");
                disc.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(116f, 116f));
                UIKit.Text(disc.transform, op.ToString(), Theme.Body - 2, Color.white, TextAnchor.MiddleCenter, true).rectTransform.Stretch(0f, 0f, 0f, 4f);

                Label(row, Seasons.OpName(s.id, op), Theme.Body - 10, open ? Color.white : Theme.Muted, 164f, 22f, 290f, 60f, true);
                string detail = boss ? (op == Seasons.OpCount ? "FINAL BOSS" : "BOSS FIGHT") : $"Like campaign level {Seasons.OpBaseLevel(op)}";
                if (!open) detail = $"Win {Seasons.OpName(s.id, op - 1)} to unlock";
                var d = Label(row, detail, Theme.Small - 2, boss && open ? new Color(1f, 0.6f, 0.55f) : Theme.Muted, 164f, 84f, 290f, 40f);
                d.resizeTextForBestFit = true;
                d.resizeTextMinSize = Theme.Small - 12;
                d.resizeTextMaxSize = Theme.Small - 2;
                if (open)
                    for (int i = 0; i < 3; i++)
                        UIKit.Image(row, Theme.Star, i < stars ? Theme.Gold : new Color(1f, 1f, 1f, 0.16f), "Star").rectTransform
                            .Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(164f + i * 46f, 10f), new Vector2(40f, 40f));

                if (!open) RowButton(row, "LOCKED", Theme.Locked, false, null);
                else RowButton(row, stars > 0 ? "REPLAY" : "PLAY", stars > 0 ? Theme.Primary : Theme.Success, true, () =>
                {
                    Hide();
                    Ui.Gm.PlaySeasonLevel(k);
                });
            }
        }

        void BuildRecord()
        {
            var p = P;
            var s = Seasons.Current(p, Now);
            var theme = Seasons.ThemeFor(s.id);

            var sum = list.AddRow(130f, new Color(0f, 0f, 0f, 0.18f));
            Label(sum, $"GOLD BADGES  {Seasons.BadgeCount(p)}", Theme.Caption - 4, Theme.Gold, 30f, 0f, 30f, 130f);

            RecordRow(theme, s.id, Seasons.Tier(s), Seasons.OpsWon(s), s.claimed[Seasons.Tiers - 1], true);
            int shown = 0;
            foreach (var r in p.seasonHistory)
            {
                if (r == null || string.IsNullOrEmpty(r.id) || r.id == s.id) continue;
                RecordRow(Seasons.ThemeFor(r.id), r.id, r.tier, r.opsWon, r.badge, false);
                shown++;
            }
            if (shown == 0)
            {
                var info = list.AddRow(150f, Theme.PanelSoft);
                Label(info, "Finished seasons and their badges are kept here. A new season starts on the 1st of every month.",
                    Theme.Small - 2, Theme.Muted, 30f, 0f, 30f, 150f);
            }
        }

        void RecordRow(SeasonTheme theme, string id, int tier, int opsWon, bool badge, bool current)
        {
            var row = list.AddRow(170f, current ? Color.Lerp(Theme.Card, theme.Accent, 0.2f) : Theme.Card);
            var icon = UIKit.Image(row, badge ? Theme.Star : Theme.Ring, badge ? Theme.Gold : theme.Accent, "Badge");
            icon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(110f, 110f));
            Label(row, theme.Name.ToUpperInvariant(), Theme.Body - 10, Color.white, 164f, 22f, 260f, 60f, true);
            Label(row, $"{Seasons.MonthLabel(id)}{(current ? "  ·  in progress" : "")}\nTier {tier}/{Seasons.Tiers}  ·  {opsWon}/{Seasons.OpCount} levels won",
                Theme.Small - 4, Theme.Muted, 164f, 80f, 260f, 84f).alignment = TextAnchor.UpperLeft;
            var tag = UIKit.Panel(row, badge ? Theme.Gold : new Color(1f, 1f, 1f, 0.1f), "Tag", 2f);
            tag.raycastTarget = false;
            tag.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(230f, 96f));
            UIKit.Text(tag.transform, badge ? "GOLD BADGE" : $"TIER {tier}", Theme.Small - 8, badge ? Theme.Ink : Color.white, TextAnchor.MiddleCenter, true)
                .rectTransform.Stretch(6f, 0f, 6f, 4f);
        }

        // ------------------------------------------------------------------ row parts

        static Text Label(RectTransform row, string text, int size, Color color, float left, float top, float right, float height, bool fit = false)
        {
            var t = UIKit.Text(row, text, size, color, TextAnchor.MiddleLeft, fit);
            Band(t.rectTransform, left, right, top, height);
            if (fit)
            {
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = Mathf.Max(18, size - 14);
                t.resizeTextMaxSize = size;
                t.verticalOverflow = VerticalWrapMode.Truncate;
            }
            return t;
        }

        static Button RowButton(RectTransform row, string label, Color color, bool interactable, Action onClick, Color? text = null)
        {
            var b = UIKit.Button(row, label, color, onClick, Theme.Small - 2, text);
            b.GetComponent<RectTransform>().Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(250f, 110f));
            b.interactable = interactable;
            return b;
        }

        static void RewardIcon(RectTransform row, SeasonReward r, float x)
        {
            var holder = UIKit.Rect("Reward", row);
            holder.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(72f, 72f));
            switch (r.Kind)
            {
                case SeasonRewardKind.Badge:
                    UIKit.Image(holder, Theme.Star, Theme.Gold, "Badge").rectTransform.Stretch();
                    break;
                case SeasonRewardKind.Skin:
                case SeasonRewardKind.SeasonSkin:
                {
                    var look = Progression.Skins[r.Skin].Look;
                    UIKit.Image(holder, Theme.Circle, look.Body, "Body").rectTransform.Stretch();
                    UIKit.Image(holder, Theme.Circle, look.Helmet, "Helmet").rectTransform.Stretch(14f, 6f, 14f, 30f);
                    break;
                }
                default:
                    UIKit.Coin(holder, 64f).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
                    break;
            }
        }

        // ------------------------------------------------------------------ actions

        void ClaimOne(int tier)
        {
            var g = Seasons.Claim(P, false, tier, Now);
            Granted(g);
        }

        void ClaimAll(bool previous)
        {
            var g = Seasons.ClaimAll(P, previous, Now);
            if (g.Ok)
            {
                string skin = g.Skin >= 0 ? $" + {Progression.Skins[g.Skin].Name} skin" : "";
                g.Text = (g.Badge ? "Badge earned! " : "") + (g.Coins > 0 ? $"+{UIKit.FormatNumber(g.Coins)} coins" : "") + skin;
            }
            Granted(g);
        }

        void Granted(SeasonGrant g)
        {
            if (g.Ok)
            {
                Ui.Toast.Show(g.Text, 2.6f);
                if (g.Badge) UIKit.PlaySound?.Invoke(Sfx.Star);
                Ui.Gm.OnProfileChanged();
            }
            Rebuild(false);
        }
    }
}

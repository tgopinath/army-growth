using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ArmyGrowth
{
    /// <summary>Layout helpers shared by the Arena screens (bands that stretch with the screen width).</summary>
    static class ArenaUi
    {
        public static RectTransform Band(RectTransform rt, float left, float right, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Text Label(RectTransform row, string text, int size, Color color, float left, float top, float right, float height,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool fit = true)
        {
            var t = UIKit.Text(row, text, size, color, anchor, fit);
            Band(t.rectTransform, left, right, top, height);
            if (fit)
            {
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = Mathf.Max(18, size - 16);
                t.resizeTextMaxSize = size;
                t.verticalOverflow = VerticalWrapMode.Truncate;
            }
            return t;
        }

        public static Button RowButton(RectTransform row, string label, Color color, Action onClick, float width = 250f, Color? text = null)
        {
            var b = UIKit.Button(row, label, color, onClick, Theme.Small - 2, text);
            b.GetComponent<RectTransform>().Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(width, 110f));
            var l = b.Label();
            l.resizeTextForBestFit = true;
            l.resizeTextMinSize = 18;
            l.resizeTextMaxSize = Theme.Small - 2;
            return b;
        }

        public static void Stars(RectTransform parent, int stars, Vector2 anchor, Vector2 pos, float size)
        {
            for (int i = 0; i < 3; i++)
            {
                var s = UIKit.Image(parent, Theme.Star, i < stars ? Theme.Gold : new Color(1f, 1f, 1f, 0.18f), "Star");
                s.rectTransform.Place(anchor, new Vector2(0.5f, 0.5f), pos + new Vector2((i - 1) * size * 1.05f, 0f), new Vector2(size, size));
            }
        }

        /// <summary>Little trophy cup drawn from rounded shapes (no image assets).</summary>
        public static RectTransform Trophy(Transform parent, float size, Color color)
        {
            var holder = UIKit.Rect("Trophy", parent);
            holder.sizeDelta = new Vector2(size, size);
            var cup = UIKit.Image(holder, Theme.Circle, color, "Cup");
            cup.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size * 0.8f, size * 0.62f));
            var stem = UIKit.Image(holder, Theme.Rounded, color, "Stem");
            stem.pixelsPerUnitMultiplier = 8f;
            stem.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, size * 0.14f), new Vector2(size * 0.16f, size * 0.3f));
            var foot = UIKit.Image(holder, Theme.Rounded, color, "Foot");
            foot.pixelsPerUnitMultiplier = 6f;
            foot.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(size * 0.5f, size * 0.16f));
            return holder;
        }

        public static string Ago(long ms, DateTime nowUtc)
        {
            if (ms <= 0) return "";
            var t = nowUtc - League.FromMs(ms);
            if (t.TotalMinutes < 1) return "just now";
            if (t.TotalHours < 1) return $"{(int)t.TotalMinutes}m ago";
            if (t.TotalDays < 1) return $"{(int)t.TotalHours}h ago";
            return $"{(int)t.TotalDays}d ago";
        }

        public static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

        public static string Summary(string layout)
        {
            if (!BaseRules.TryDecode(layout, out var pieces)) return "";
            int walls = 0, turrets = 0, traps = 0, guards = 0;
            foreach (var p in pieces)
            {
                if (p.Kind == PieceKind.Wall) walls++;
                else if (p.Kind == PieceKind.Turret) turrets++;
                else if (p.Kind == PieceKind.Garrison) guards += BaseRules.GarrisonSize(p.Value);
                else if (p.Kind == PieceKind.Mine || p.Kind == PieceKind.Minus || p.Kind == PieceKind.Divide) traps++;
            }
            return $"{walls} walls · {turrets} turrets · {traps} traps · {guards} guards";
        }
    }

    // ======================================================================
    /// <summary>
    /// Arena hub: league header (trophies, league, progress, city) and four tabs: RAID (find a real
    /// player's base near your trophies, practise, edit your base), DEFENSE (who raided you, replays),
    /// LEAGUE (leagues, rewards, top 100 of each) and CITY (pick a city, weekly city ranking).
    /// </summary>
    public sealed class ArenaScreen : PageScreen
    {
        public enum Tab { Raid = 0, Defense = 1, League = 2, City = 3 }
        static readonly string[] TabNames = { "RAID", "DEFENSE", "LEAGUE", "CITY" };

        readonly Image header, tierDisc;
        readonly Text trophyText, nameText, leagueText, cityText, statusText;
        readonly ProgressBar tierBar;
        readonly Button[] tabs = new Button[TabNames.Length];
        readonly Image[] tabDots = new Image[TabNames.Length];
        readonly ScrollList list;
        Tab tab;
        int boardTier = -1;
        bool pickingCity;
        List<BaseInfo> opponents;
        bool searching, loadingDefenses, defensesLoaded;
        float refreshTimer;

        ArenaService Arena => Ui.Gm.Arena;
        PlayerProfile P => Ui.Gm.Profile;

        public ArenaScreen(UIRoot ui, Transform parent) : base(ui, parent, "Arena", "ARENA")
        {
            header = UIKit.Panel(Safe, Theme.Card, "Header", 1.4f);
            header.raycastTarget = false;
            ArenaUi.Band(header.rectTransform, 30f, 30f, 160f, 320f);
            tierDisc = UIKit.Image(header.transform, Theme.Circle, Theme.Gold, "TierDisc");
            tierDisc.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(210f, 210f));
            UIKit.Image(tierDisc.transform, Theme.Ring, new Color(1f, 1f, 1f, 0.35f), "Ring").rectTransform.Stretch();
            ArenaUi.Trophy(tierDisc.transform, 70f, Color.white).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(70f, 70f));
            trophyText = UIKit.Text(tierDisc.transform, "0", Theme.H3 - 4, Color.white, TextAnchor.MiddleCenter, true);
            trophyText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -36f), new Vector2(190f, 80f));
            trophyText.resizeTextForBestFit = true;
            trophyText.resizeTextMinSize = 24;
            trophyText.resizeTextMaxSize = Theme.H3 - 4;

            leagueText = ArenaUi.Label(header.rectTransform, "", Theme.H3, Color.white, 264f, 24f, 18f, 76f);
            nameText = ArenaUi.Label(header.rectTransform, "", Theme.Small - 2, Theme.Muted, 264f, 94f, 18f, 44f);
            cityText = ArenaUi.Label(header.rectTransform, "", Theme.Caption - 2, Theme.Gold, 264f, 140f, 18f, 52f);
            tierBar = UIKit.Bar(header.transform, new Color(0f, 0f, 0f, 0.35f), Theme.Gold);
            ArenaUi.Band(tierBar.Root, 264f, 28f, 206f, 34f);
            statusText = ArenaUi.Label(header.rectTransform, "", Theme.Small - 4, Theme.Muted, 264f, 246f, 18f, 56f);

            for (int i = 0; i < tabs.Length; i++)
            {
                var t = (Tab)i;
                tabs[i] = UIKit.Button(Safe, TabNames[i], Theme.Card, () => Select(t), Theme.Small - 4);
                tabs[i].GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2((i - 1.5f) * 232f, -502f), new Vector2(220f, 96f));
                tabDots[i] = UIKit.Image(tabs[i].transform, Theme.Circle, Theme.Danger, "Dot");
                tabDots[i].rectTransform.Place(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-12f, -12f), new Vector2(34f, 34f));
                tabDots[i].gameObject.SetActive(false);
            }
            list = new ScrollList(Safe, 30f, 620f, 30f, 24f);
        }

        public void Show(Tab t)
        {
            tab = t;
            pickingCity = false;
            Show();
            Rebuild(true);
        }

        protected override void OnShow()
        {
            Rebuild(true);
            if (!Arena.Ready && Arena.State != ArenaService.Status.Connecting) Arena.Connect(_ => { if (Visible) Rebuild(false); });
            if (!defensesLoaded) LoadDefenses();
        }

        protected override void OnTick(float dt)
        {
            refreshTimer -= dt;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.5f;
            RefreshHeader();
        }

        void Select(Tab t)
        {
            tab = t;
            pickingCity = false;
            Rebuild(true);
        }

        public void Rebuild(bool resetScroll)
        {
            RefreshCoins();
            RefreshHeader();
            list.Clear(resetScroll);
            switch (tab)
            {
                case Tab.Raid: BuildRaid(); break;
                case Tab.Defense: BuildDefense(); break;
                case Tab.League: BuildLeague(); break;
                default: BuildCity(); break;
            }
        }

        void RefreshHeader()
        {
            var a = P.arena;
            int t = Arena.Ready ? Arena.Trophies : a.trophies;
            var tier = League.TierFor(t);
            int ti = League.TierIndex(t);
            tierDisc.color = tier.Color * 0.85f + new Color(0f, 0f, 0f, 0.15f);
            trophyText.text = UIKit.FormatNumber(t);
            leagueText.text = tier.Name.ToUpperInvariant() + " LEAGUE";
            nameText.text = Arena.Ready ? Arena.Name : "Offline · practice raids work";
            cityText.text = string.IsNullOrEmpty(a.city) ? "PICK YOUR CITY IN THE CITY TAB" : $"{Cities.Name(a.city).ToUpperInvariant()} · THIS WEEK +{a.WeekTrophies(Arena.Week)}";
            tierBar.Set(League.TierProgress(t));
            var left = League.SeasonEndUtc(Arena.Season) - Arena.UtcNow;
            string next = ti + 1 < League.Tiers.Length ? $"{League.Tiers[ti + 1].Min - t} to {League.Tiers[ti + 1].Name}" : "Top league";
            statusText.text = $"{next}  ·  league resets in {Seasons.FormatSpan(left)}";
            for (int i = 0; i < tabs.Length; i++) tabs[i].GetComponent<Image>().color = i == (int)tab ? Theme.Primary : Theme.Card;
            tabDots[(int)Tab.Defense].gameObject.SetActive(UnsettledDefenses() > 0);
            tabDots[(int)Tab.League].gameObject.SetActive(!string.IsNullOrEmpty(LeagueRewards.Pending(P, Arena.Season)));
            tabDots[(int)Tab.City].gameObject.SetActive(string.IsNullOrEmpty(a.city));
        }

        int UnsettledDefenses()
        {
            int n = 0;
            foreach (var d in Arena.Defenses) if (!P.arena.IsSettled(d.RaidId)) n++;
            return n;
        }

        void StatusRow(string text, Color color)
        {
            var row = list.AddRow(130f, Color.Lerp(Theme.Card, color, 0.25f));
            ArenaUi.Label(row, text, Theme.Small, Color.white, 30f, 10f, 30f, 110f, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------ RAID

        void BuildRaid()
        {
            if (Arena.State == ArenaService.Status.Connecting) StatusRow("Connecting to the Arena…", Theme.Primary);
            else if (!Arena.Ready)
            {
                var row = list.AddRow(170f, Color.Lerp(Theme.Card, Theme.Warning, 0.25f));
                ArenaUi.Label(row, "OFFLINE", Theme.Body - 6, Color.white, 30f, 18f, 300f, 60f);
                ArenaUi.Label(row, Arena.LastError.Length > 0 ? Arena.LastError + ". Practice raids still work." : "Practice raids still work.", Theme.Small - 4, Theme.Muted, 30f, 82f, 300f, 70f);
                ArenaUi.RowButton(row, "RETRY", Theme.Primary, () => Arena.Connect(_ => Rebuild(false)));
            }
            else
            {
                var find = list.AddRow(200f, Color.Lerp(Theme.Card, Theme.Danger, 0.25f));
                ArenaUi.Label(find, "RAID A PLAYER", Theme.Body - 4, Color.white, 30f, 22f, 300f, 64f);
                ArenaUi.Label(find, $"Bases near your {UIKit.FormatNumber(Arena.Trophies)} trophies. Win coins and trophies.", Theme.Small - 4, Theme.Muted, 30f, 92f, 300f, 90f);
                var b = ArenaUi.RowButton(find, searching ? "SEARCHING…" : opponents == null ? "FIND" : "REFRESH", Theme.Danger, FindOpponents);
                b.interactable = !searching;
                if (opponents != null)
                {
                    if (opponents.Count == 0) StatusRow("Nobody near your trophies yet. Try a practice raid.", Theme.Card);
                    for (int i = 0; i < Mathf.Min(5, opponents.Count); i++) OpponentRow(opponents[i]);
                }
            }

            var practice = list.AddRow(190f, Theme.Card);
            ArenaUi.Label(practice, "PRACTICE RAID", Theme.Body - 8, Color.white, 30f, 22f, 300f, 60f);
            ArenaUi.Label(practice, "A training camp. No trophies, no coins.", Theme.Small - 4, Theme.Muted, 30f, 86f, 300f, 80f);
            ArenaUi.RowButton(practice, "PRACTICE", Theme.Primary, () => Ui.Gm.StartRaid(ArenaService.TrainingBase(Environment.TickCount, Arena.Ready ? Arena.Trophies : P.arena.trophies)));

            var own = list.AddRow(210f, Theme.Card);
            ArenaUi.Label(own, "YOUR BASE", Theme.Body - 8, Color.white, 30f, 22f, 300f, 60f);
            string pub = P.arena.baseVersion > 0 && P.arena.publishedLayout == P.arena.baseLayout ? $"Published v{P.arena.baseVersion}" : "Not published yet";
            ArenaUi.Label(own, ArenaUi.Summary(P.arena.baseLayout) + "\n" + pub, Theme.Small - 6, Theme.Muted, 30f, 84f, 300f, 110f).alignment = TextAnchor.UpperLeft;
            ArenaUi.RowButton(own, "EDIT", Theme.Warning, () => Ui.BaseEditor.Show(), 250f, Theme.Ink);
        }

        void OpponentRow(BaseInfo b)
        {
            var row = list.AddRow(230f, Theme.Card);
            var tier = League.TierFor(b.Trophies);
            var disc = UIKit.Image(row, Theme.Circle, tier.Color, "Tier");
            disc.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(120f, 120f));
            ArenaUi.Trophy(disc.transform, 54f, Color.white).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(54f, 54f));
            ArenaUi.Label(row, b.Name, Theme.Body - 10, Color.white, 160f, 18f, 300f, 56f);
            string city = string.IsNullOrEmpty(b.City) ? "" : Cities.Name(b.City) + " · ";
            ArenaUi.Label(row, $"{city}{UIKit.FormatNumber(b.Trophies)} trophies · {tier.Name}", Theme.Small - 6, Theme.Gold, 160f, 76f, 300f, 44f);
            int me = Arena.Trophies;
            ArenaUi.Label(row, $"Win +{League.AttackDelta(me, b.Trophies, 3)} · lose {League.AttackDelta(me, b.Trophies, 0)} · loot up to {League.Loot(b.Trophies, 3)}\n{ArenaUi.Summary(b.Layout)}",
                Theme.Small - 8, Theme.Muted, 160f, 122f, 300f, 92f).alignment = TextAnchor.UpperLeft;
            ArenaUi.RowButton(row, "RAID", Theme.Danger, () => Ui.Gm.StartRaid(b));
        }

        void FindOpponents()
        {
            if (searching) return;
            searching = true;
            Rebuild(false);
            Arena.FindOpponents((found, err) =>
            {
                searching = false;
                opponents = found ?? new List<BaseInfo>();
                if (err != null) Ui.Toast.Show(err);
                if (Visible) Rebuild(false);
            });
        }

        // ------------------------------------------------------------------ DEFENSE

        void LoadDefenses()
        {
            if (!Arena.Ready || loadingDefenses) return;
            loadingDefenses = true;
            Arena.LoadDefenses((l, err) =>
            {
                loadingDefenses = false;
                if (err != null) return;
                defensesLoaded = true;
                if (Visible) Rebuild(false);
            });
        }

        void BuildDefense()
        {
            if (!Arena.Ready) { StatusRow("Connect to see who raided your base.", Theme.Warning); return; }
            if (!defensesLoaded) { StatusRow("Loading the defense log…", Theme.Primary); LoadDefenses(); return; }
            var a = P.arena;
            int unsettled = UnsettledDefenses();
            var top = list.AddRow(190f, unsettled > 0 ? Color.Lerp(Theme.Card, Theme.Success, 0.3f) : Theme.Card);
            ArenaUi.Label(top, $"DEFENSES · {a.defensesHeld} held · {a.defensesLost} lost", Theme.Body - 12, Color.white, 30f, 20f, 300f, 60f);
            ArenaUi.Label(top, unsettled > 0
                    ? $"{unsettled} new: replays are checked, then trophies and +{League.LostDefenseCoins}/+{League.HeldDefenseCoins} coins are applied."
                    : "Every raid on your base is replayed and checked.", Theme.Small - 6, Theme.Muted, 30f, 84f, 300f, 90f).alignment = TextAnchor.UpperLeft;
            ArenaUi.RowButton(top, unsettled > 0 ? "COLLECT" : "REFRESH", unsettled > 0 ? Theme.Success : Theme.Primary, () =>
            {
                if (UnsettledDefenses() == 0) { defensesLoaded = false; LoadDefenses(); Rebuild(false); return; }
                Arena.SettleDefenses((res, err) =>
                {
                    if (err != null) Ui.Toast.Show(err);
                    else if (res.Settled > 0)
                    {
                        Ui.Toast.Show($"+{res.Coins} coins · trophies {ArenaUi.Signed(res.TrophyChange)}" + (res.Disputed > 0 ? $" · {res.Disputed} replay(s) didn't match: no trophies lost" : ""), 3.5f);
                        Ui.Gm.OnProfileChanged();
                    }
                    if (Visible) Rebuild(false);
                });
            });
            if (Arena.Defenses.Count == 0) { StatusRow("Nobody has raided your base yet.", Theme.Card); return; }
            foreach (var d in Arena.Defenses) DefenseRow(d);
        }

        void DefenseRow(DefenseEntry d)
        {
            bool held = d.Stars == 0;
            var row = list.AddRow(200f, Color.Lerp(Theme.Card, held ? Theme.Success : Theme.Danger, 0.16f));
            ArenaUi.Label(row, (held ? "HELD vs " : "RAIDED by ") + d.AttackerName, Theme.Body - 12, Color.white, 30f, 18f, 300f, 56f);
            ArenaUi.Stars(row, d.Stars, new Vector2(0f, 1f), new Vector2(92f, -112f), 44f);
            bool settled = P.arena.IsSettled(d.RaidId);
            ArenaUi.Label(row, $"{d.Pct}% destroyed · trophies {ArenaUi.Signed(d.Delta)}\n{ArenaUi.Ago(d.Ts, Arena.UtcNow)}{(settled ? "" : " · new")}",
                Theme.Small - 8, Theme.Muted, 170f, 80f, 300f, 100f).alignment = TextAnchor.UpperLeft;
            ArenaUi.RowButton(row, "REPLAY", Theme.Primary, () =>
            {
                Arena.LoadRaid(d.RaidId, (rec, err) =>
                {
                    if (rec == null) { Ui.Toast.Show(err ?? "Replay not found"); return; }
                    Ui.Gm.StartReplay(rec);
                });
            });
        }

        // ------------------------------------------------------------------ LEAGUE

        void BuildLeague()
        {
            string pending = LeagueRewards.Pending(P, Arena.Season);
            if (!string.IsNullOrEmpty(pending))
            {
                int endedTrophies = P.arena.rewardTrophies;
                var tier = League.TierFor(endedTrophies);
                var row = list.AddRow(190f, Color.Lerp(Theme.Card, Theme.Gold, 0.3f));
                ArenaUi.Label(row, $"{Seasons.MonthLabel(pending).ToUpperInvariant()} ENDED · {tier.Name.ToUpperInvariant()}", Theme.Body - 12, Color.white, 30f, 20f, 300f, 60f);
                string skin = tier.RewardSkin >= 0 ? $" + {Progression.Skins[tier.RewardSkin].Name} skin" : "";
                ArenaUi.Label(row, $"{UIKit.FormatNumber(tier.RewardCoins)} coins{skin}", Theme.Small - 4, Theme.Gold, 30f, 88f, 300f, 70f);
                ArenaUi.RowButton(row, "CLAIM", Theme.Warning, () =>
                {
                    var g = LeagueRewards.Claim(P, pending, endedTrophies);
                    if (g.Ok) { Ui.Toast.Show(g.Text, 3f); Ui.Gm.OnProfileChanged(); }
                    Rebuild(false);
                }, 250f, Theme.Ink);
            }

            int mine = League.TierIndex(Arena.Ready ? Arena.Trophies : P.arena.trophies);
            var info = list.AddRow(150f, Theme.Card);
            ArenaUi.Label(info, "Leagues reset at the start of every month (UTC): trophies above 400 are halved. Rewards are paid for the league you end the month in.",
                Theme.Small - 8, Theme.Muted, 30f, 14f, 30f, 122f);
            for (int i = League.Tiers.Length - 1; i >= 0; i--)
            {
                var t = League.Tiers[i];
                int idx = i;
                bool current = i == mine;
                var row = list.AddRow(170f, current ? Color.Lerp(Theme.Card, t.Color, 0.25f) : Theme.Card);
                var disc = UIKit.Image(row, Theme.Circle, t.Color, "Tier");
                disc.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(110f, 110f));
                ArenaUi.Trophy(disc.transform, 50f, Color.white).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(50f, 50f));
                ArenaUi.Label(row, t.Name.ToUpperInvariant() + (current ? "  ·  YOU" : ""), Theme.Body - 12, Color.white, 150f, 16f, 280f, 58f);
                string skin = t.RewardSkin >= 0 ? " + " + Progression.Skins[t.RewardSkin].Name : "";
                ArenaUi.Label(row, $"{UIKit.FormatNumber(t.Min)}+ trophies · reward {UIKit.FormatNumber(t.RewardCoins)} coins{skin}", Theme.Small - 8, Theme.Muted, 150f, 78f, 280f, 76f).alignment = TextAnchor.UpperLeft;
                ArenaUi.RowButton(row, boardTier == idx ? "HIDE" : "TOP 100", boardTier == idx ? Theme.Card : Theme.Primary, () =>
                {
                    boardTier = boardTier == idx ? -1 : idx;
                    Rebuild(false);
                }, 230f);
                if (boardTier == idx) BuildBoard(idx);
            }
        }

        readonly Dictionary<int, List<BoardRow>> shownBoards = new Dictionary<int, List<BoardRow>>();

        void BuildBoard(int tier)
        {
            if (!Arena.Ready) { StatusRow("Connect to see the top 100.", Theme.Warning); return; }
            if (!shownBoards.TryGetValue(tier, out var rows))
            {
                StatusRow("Loading the top 100…", Theme.Primary);
                Arena.LoadBoard(tier, (r, err) =>
                {
                    shownBoards[tier] = r ?? new List<BoardRow>();
                    if (err != null) Ui.Toast.Show(err);
                    if (Visible && tab == Tab.League) Rebuild(false);
                });
                return;
            }
            if (rows.Count == 0) { StatusRow($"Nobody in {League.Tiers[tier].Name} this month yet.", Theme.Card); return; }
            foreach (var r in rows)
            {
                bool me = r.Uid == Arena.Uid;
                var row = list.AddRow(110f, me ? Color.Lerp(Theme.Card, Theme.Primary, 0.45f) : new Color(0.1f, 0.14f, 0.26f, 1f));
                var rank = ArenaUi.Label(row, "#" + r.Rank, Theme.Caption, r.Rank <= 3 ? Theme.Gold : Color.white, 24f, 10f, 0f, 90f);
                rank.rectTransform.anchorMax = new Vector2(0f, 1f);
                rank.rectTransform.offsetMax = new Vector2(140f, -10f);
                ArenaUi.Label(row, r.Name + (me ? " (you)" : ""), Theme.Small, Color.white, 150f, 8f, 230f, 52f);
                ArenaUi.Label(row, string.IsNullOrEmpty(r.City) ? "" : Cities.Name(r.City), Theme.Small - 8, Theme.Muted, 150f, 58f, 230f, 44f);
                var score = ArenaUi.Label(row, UIKit.FormatNumber(r.Trophies), Theme.Caption, Theme.Gold, 0f, 10f, 30f, 90f, TextAnchor.MiddleRight);
                score.rectTransform.anchorMin = new Vector2(1f, 1f);
                score.rectTransform.offsetMin = new Vector2(-220f, -100f);
            }
        }

        // ------------------------------------------------------------------ CITY

        List<Cities.Entry> cityRows;
        bool loadingCities;

        void BuildCity()
        {
            var a = P.arena;
            if (pickingCity || string.IsNullOrEmpty(a.city)) { BuildCityPicker(); return; }

            int rank = cityRows != null ? Cities.RankOf(cityRows, a.city) : 0;
            var banner = list.AddRow(220f, Color.Lerp(Theme.Card, Theme.Gold, 0.28f));
            ArenaUi.Label(banner, rank > 0 ? $"YOUR CITY IS #{rank}" : "YOUR CITY ISN'T RANKED YET", Theme.H3 - 6, Color.white, 30f, 18f, 300f, 80f);
            ArenaUi.Label(banner, $"{Cities.Name(a.city)} · you added {a.WeekTrophies(Arena.Week)} trophies this week\nWeek ends in {Seasons.FormatSpan(League.WeekEndUtc(Arena.Week) - Arena.UtcNow)} (Monday, UTC)",
                Theme.Small - 6, Theme.Muted, 30f, 104f, 300f, 100f).alignment = TextAnchor.UpperLeft;
            var change = ArenaUi.RowButton(banner, "CHANGE", Theme.Card, () => { pickingCity = true; Rebuild(true); });
            change.interactable = a.cityWeek != Arena.Week;

            if (!Arena.Ready) { StatusRow("Connect to see this week's city ranking.", Theme.Warning); return; }
            if (cityRows == null)
            {
                StatusRow("Loading the city ranking…", Theme.Primary);
                LoadCities();
                return;
            }
            if (cityRows.Count == 0) { StatusRow("No city has scored this week yet. Win a raid to put yours on the board!", Theme.Card); return; }
            foreach (var e in cityRows)
            {
                bool mine = e.City == a.city;
                var row = list.AddRow(116f, mine ? Color.Lerp(Theme.Card, Theme.Gold, 0.35f) : new Color(0.1f, 0.14f, 0.26f, 1f));
                var rk = ArenaUi.Label(row, "#" + e.Rank, Theme.Caption, e.Rank <= 3 ? Theme.Gold : Color.white, 24f, 12f, 0f, 90f);
                rk.rectTransform.anchorMax = new Vector2(0f, 1f);
                rk.rectTransform.offsetMax = new Vector2(140f, -12f);
                ArenaUi.Label(row, Cities.Name(e.City) + (mine ? "  (you)" : ""), Theme.Small + 2, Color.white, 150f, 12f, 260f, 90f);
                var sc = ArenaUi.Label(row, UIKit.FormatNumber((int)Math.Min(int.MaxValue, e.Score)), Theme.Caption, Theme.Gold, 0f, 12f, 30f, 90f, TextAnchor.MiddleRight);
                sc.rectTransform.anchorMin = new Vector2(1f, 1f);
                sc.rectTransform.offsetMin = new Vector2(-240f, -102f);
            }
        }

        void LoadCities(bool force = false)
        {
            if (loadingCities) return;
            loadingCities = true;
            Arena.LoadCityBoard((rows, err) =>
            {
                loadingCities = false;
                cityRows = rows ?? new List<Cities.Entry>();
                if (err != null) Ui.Toast.Show(err);
                if (Visible && tab == Tab.City) Rebuild(false);
            }, force);
        }

        void BuildCityPicker()
        {
            var a = P.arena;
            var head = list.AddRow(170f, Theme.Card);
            ArenaUi.Label(head, "PICK YOUR CITY", Theme.Body - 6, Color.white, 30f, 18f, 30f, 60f);
            ArenaUi.Label(head, "Your raid wins add to its weekly score. You can change city once a week. No location needed.", Theme.Small - 8, Theme.Muted, 30f, 82f, 30f, 76f).alignment = TextAnchor.UpperLeft;
            if (!string.IsNullOrEmpty(a.city))
            {
                var cancel = list.AddRow(110f, Theme.Card);
                ArenaUi.Label(cancel, "Keep " + Cities.Name(a.city), Theme.Small, Color.white, 30f, 10f, 300f, 90f);
                ArenaUi.RowButton(cancel, "KEEP", Theme.Primary, () => { pickingCity = false; Rebuild(true); });
            }
            bool? section = null;
            foreach (var c in Cities.All)
            {
                if (section != c.India)
                {
                    section = c.India;
                    var sh = list.AddRow(80f, new Color(0f, 0f, 0f, 0f));
                    ArenaUi.Label(sh, c.India ? "INDIA" : "WORLD", Theme.Caption, Theme.Gold, 20f, 8f, 20f, 64f);
                }
                var row = list.AddRow(116f, c.Id == a.city ? Color.Lerp(Theme.Card, Theme.Gold, 0.35f) : Theme.Card);
                ArenaUi.Label(row, c.Name, Theme.Small + 2, Color.white, 30f, 8f, 300f, 60f);
                ArenaUi.Label(row, c.Country, Theme.Small - 10, Theme.Muted, 30f, 66f, 300f, 40f);
                string id = c.Id;
                var join = ArenaUi.RowButton(row, c.Id == a.city ? "JOINED" : "JOIN", Theme.Success, () => JoinCity(id), 220f);
                join.interactable = c.Id != a.city && Arena.Ready;
            }
        }

        void JoinCity(string id)
        {
            Arena.SetCity(id, err =>
            {
                if (err != null) { Ui.Toast.Show(err); return; }
                Ui.Toast.Show("You joined " + Cities.Name(id) + "!");
                pickingCity = false;
                Ui.Gm.MarkDirty();
                LoadCities(true);
                if (Visible) Rebuild(true);
            });
        }

        /// <summary>League tab with one league's top 100 expanded.</summary>
        public void ShowBoard(int tier)
        {
            tab = Tab.League;
            boardTier = Mathf.Clamp(tier, 0, League.Tiers.Length - 1);
            Rebuild(true);
        }

        public void Invalidate()
        {
            opponents = null;
            shownBoards.Clear();
            cityRows = null;
            defensesLoaded = false;
        }
    }

    // ======================================================================
    /// <summary>
    /// Base editor: the 5 × 10 grid in front of your HQ (row 1 at the bottom is where raiders enter). Pick a piece
    /// from the palette and tap cells to place it; tap a placed piece of the same kind to change its level; the
    /// eraser removes. The points budget, the per-row limit and the other rules are checked live (BaseRules).
    /// </summary>
    public sealed class BaseEditorScreen : PageScreen
    {
        static readonly PieceKind[] Palette =
            { PieceKind.Wall, PieceKind.Turret, PieceKind.Mine, PieceKind.Garrison, PieceKind.Minus, PieceKind.Divide, PieceKind.Plus, PieceKind.Times };

        readonly RectTransform gridArea;
        readonly Image[] cells = new Image[BaseRules.Cols * BaseRules.Rows];
        readonly Text[] cellText = new Text[BaseRules.Cols * BaseRules.Rows];
        readonly Button[] paletteButtons = new Button[Palette.Length + 1];
        readonly Text budgetText, messageText;
        readonly ProgressBar budgetBar;
        readonly Button saveButton;
        List<BasePiece> pieces = new List<BasePiece>();
        int selected; // palette index; Palette.Length = eraser
        bool dirty;

        PlayerProfile P => Ui.Gm.Profile;

        public BaseEditorScreen(UIRoot ui, Transform parent) : base(ui, parent, "BaseEditor", "MY BASE")
        {
            budgetBar = UIKit.Bar(Safe, new Color(0f, 0f, 0f, 0.35f), Theme.Gold);
            ArenaUi.Band(budgetBar.Root, 40f, 40f, 170f, 30f);
            budgetText = ArenaUi.Label(Safe, "", Theme.Small - 4, Color.white, 40f, 204f, 40f, 44f);
            messageText = ArenaUi.Label(Safe, "", Theme.Small - 6, Theme.Muted, 40f, 246f, 40f, 44f);

            var hq = UIKit.Panel(Safe, new Color(0.5f, 0.16f, 0.16f, 1f), "HQ", 1.4f);
            hq.raycastTarget = false;
            ArenaUi.Band(hq.rectTransform, 40f, 40f, 296f, 64f);
            UIKit.Text(hq.transform, "HQ  ·  raiders win by destroying it", Theme.Small - 6, Color.white).rectTransform.Stretch(10f, 4f, 10f, 4f);

            gridArea = UIKit.Rect("Grid", Safe).Stretch(40f, 372f, 40f, 480f);
            for (int r = 0; r < BaseRules.Rows; r++)
                for (int c = 0; c < BaseRules.Cols; c++)
                {
                    int col = c, row = r, i = r * BaseRules.Cols + c;
                    var img = UIKit.Image(gridArea, Theme.Rounded, Theme.Card, $"Cell_{c}_{r}", true);
                    img.pixelsPerUnitMultiplier = 2.2f;
                    var rt = img.rectTransform;
                    rt.anchorMin = new Vector2(c / (float)BaseRules.Cols, r / (float)BaseRules.Rows);
                    rt.anchorMax = new Vector2((c + 1) / (float)BaseRules.Cols, (r + 1) / (float)BaseRules.Rows);
                    rt.offsetMin = new Vector2(4f, 4f);
                    rt.offsetMax = new Vector2(-4f, -4f);
                    var b = img.gameObject.AddComponent<Button>();
                    b.targetGraphic = img;
                    b.onClick.AddListener(() => { UIKit.PlaySound?.Invoke(Sfx.Click); Tap(col, row); });
                    cells[i] = img;
                    var t = UIKit.Text(img.transform, "", Theme.Small - 6, Color.white, TextAnchor.MiddleCenter, true);
                    t.rectTransform.Stretch(4f, 2f, 4f, 2f);
                    t.resizeTextForBestFit = true;
                    t.resizeTextMinSize = 14;
                    t.resizeTextMaxSize = Theme.Small - 6;
                    cellText[i] = t;
                }
            var entry = UIKit.Text(Safe, "Row 1 (bottom): raiders enter here", Theme.Small - 8, Theme.Muted);
            entry.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 436f), new Vector2(900f, 40f));

            // Palette: two rows of five (8 pieces + eraser).
            var pal = UIKit.Rect("Palette", Safe);
            pal.anchorMin = new Vector2(0f, 0f);
            pal.anchorMax = new Vector2(1f, 0f);
            pal.pivot = new Vector2(0.5f, 0f);
            pal.offsetMin = new Vector2(40f, 170f);
            pal.offsetMax = new Vector2(-40f, 430f);
            for (int i = 0; i <= Palette.Length; i++)
            {
                int idx = i;
                string label = i < Palette.Length ? PaletteLabel(Palette[i]) : "ERASE";
                var b = UIKit.Button(pal, label, Theme.Card, () => { selected = idx; Refresh(); }, Theme.Small - 10);
                var rt = b.GetComponent<RectTransform>();
                int c = i % 5, r = i / 5;
                rt.anchorMin = new Vector2(c / 5f, r == 0 ? 0.5f : 0f);
                rt.anchorMax = new Vector2((c + 1) / 5f, r == 0 ? 1f : 0.5f);
                rt.offsetMin = new Vector2(6f, 6f);
                rt.offsetMax = new Vector2(-6f, -6f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                var l = b.Label();
                l.resizeTextForBestFit = true;
                l.resizeTextMinSize = 14;
                l.resizeTextMaxSize = Theme.Small - 10;
                paletteButtons[i] = b;
            }

            var reset = UIKit.Button(Safe, "STARTER", Theme.Card, () => { pieces = Decode(BaseRules.Starter); dirty = true; Refresh(); }, Theme.Small - 6);
            reset.GetComponent<RectTransform>().Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 36f), new Vector2(230f, 116f));
            var test = UIKit.Button(Safe, "TEST RAID", Theme.Primary, TestRaid, Theme.Small - 6);
            test.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-70f, 36f), new Vector2(270f, 116f));
            saveButton = UIKit.Button(Safe, "SAVE", Theme.Success, Save, Theme.Small - 2);
            saveButton.GetComponent<RectTransform>().Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 36f), new Vector2(320f, 116f));
            var sl = saveButton.Label();
            sl.resizeTextForBestFit = true;
            sl.resizeTextMinSize = 18;
            sl.resizeTextMaxSize = Theme.Small - 2;
        }

        static string PaletteLabel(PieceKind k)
        {
            switch (k)
            {
                case PieceKind.Wall: return "WALL";
                case PieceKind.Turret: return "TURRET";
                case PieceKind.Mine: return "MINE";
                case PieceKind.Garrison: return "GUARDS";
                case PieceKind.Minus: return "- GATE";
                case PieceKind.Divide: return "÷ GATE";
                case PieceKind.Plus: return "+ LURE";
                default: return "× LURE";
            }
        }

        static List<BasePiece> Decode(string s) => BaseRules.TryDecode(s, out var p) ? p : new List<BasePiece>();

        protected override void OnShow()
        {
            pieces = Decode(P.arena.baseLayout);
            dirty = false;
            Refresh();
        }

        int Find(int c, int r)
        {
            for (int i = 0; i < pieces.Count; i++) if (pieces[i].Col == c && pieces[i].Row == r) return i;
            return -1;
        }

        void Tap(int c, int r)
        {
            int at = Find(c, r);
            if (selected >= Palette.Length)
            {
                if (at >= 0) { pieces.RemoveAt(at); dirty = true; }
                Refresh();
                return;
            }
            var kind = Palette[selected];
            var before = new List<BasePiece>(pieces);
            if (at >= 0 && pieces[at].Kind == kind)
            {
                var p = pieces[at];
                p.Value = p.Value >= BaseRules.MaxValue(kind) ? BaseRules.MinValue(kind) : p.Value + 1;
                pieces[at] = p;
            }
            else
            {
                if (at >= 0) pieces.RemoveAt(at);
                pieces.Add(new BasePiece(kind, c, r, BaseRules.MinValue(kind)));
            }
            string why = BaseRules.Validate(pieces);
            if (why != null)
            {
                pieces = before;
                Ui.Toast.Show(why);
            }
            else dirty = true;
            Refresh();
        }

        void Refresh()
        {
            RefreshCoins();
            int cost = BaseRules.TotalCost(pieces);
            budgetBar.Set(cost / (float)BaseRules.Budget);
            budgetText.text = $"POINTS {cost} / {BaseRules.Budget}   ·   {pieces.Count} pieces";
            string why = BaseRules.Validate(pieces);
            string tip = selected < Palette.Length
                ? $"{PaletteLabel(Palette[selected])}: {BaseRules.Cost(new BasePiece(Palette[selected], 0, 0, BaseRules.MinValue(Palette[selected])))}+ points · tap again to level up"
                : "Eraser: tap a piece to remove it";
            messageText.text = why ?? tip;
            messageText.color = why != null ? Theme.Danger : Theme.Muted;
            for (int i = 0; i < cells.Length; i++) { cells[i].color = Theme.Card; cellText[i].text = ""; }
            foreach (var p in pieces)
            {
                int i = p.Row * BaseRules.Cols + p.Col;
                cells[i].color = PieceColor(p.Kind);
                cellText[i].text = BaseRules.Short(p);
            }
            for (int i = 0; i < paletteButtons.Length; i++)
            {
                var col = i < Palette.Length ? PieceColor(Palette[i]) : Theme.Card;
                paletteButtons[i].GetComponent<Image>().color = i == selected ? Color.Lerp(col, Color.white, 0.35f) : col * 0.8f + new Color(0f, 0f, 0f, 0.2f);
            }
            saveButton.Label().text = dirty || P.arena.publishedLayout != P.arena.baseLayout ? "SAVE & PUBLISH" : "SAVED";
        }

        public static Color PieceColor(PieceKind k)
        {
            switch (k)
            {
                case PieceKind.Wall: return new Color(0.5f, 0.45f, 0.4f);
                case PieceKind.Turret: return new Color(0.62f, 0.2f, 0.24f);
                case PieceKind.Mine: return new Color(0.3f, 0.3f, 0.26f);
                case PieceKind.Garrison: return new Color(0.82f, 0.32f, 0.2f);
                case PieceKind.Minus: case PieceKind.Divide: return new Color(0.85f, 0.25f, 0.3f);
                default: return new Color(0.15f, 0.5f, 0.95f);
            }
        }

        void Save()
        {
            string why = BaseRules.Validate(pieces);
            if (why != null) { Ui.Toast.Show(why); return; }
            P.arena.baseLayout = BaseRules.Encode(pieces);
            dirty = false;
            Ui.Gm.MarkDirty();
            var arena = Ui.Gm.Arena;
            if (!arena.Ready) { Ui.Toast.Show("Saved. It will be published when you're online."); Refresh(); return; }
            saveButton.Label().text = "PUBLISHING…";
            arena.Publish(err =>
            {
                Ui.Toast.Show(err ?? $"Base published (v{arena.BaseVersion}). Raiders will meet it from now on.");
                Refresh();
            });
        }

        void TestRaid()
        {
            if (BaseRules.Validate(pieces) != null) return;
            var b = new BaseInfo { Uid = "test", Name = "Your base (test)", Layout = BaseRules.Encode(pieces), Version = 1, Practice = true, Trophies = P.arena.trophies };
            Hide();
            Ui.Gm.StartRaid(b);
        }

        public override bool OnBack()
        {
            if (dirty && BaseRules.Validate(pieces) == null)
            {
                Ui.Dialog.Open("Save your base?", "Your changes aren't saved yet.", "SAVE", Theme.Success, () => { Save(); Hide(); }, "DISCARD", () => Hide());
                return true;
            }
            Hide();
            return true;
        }
    }

    // ======================================================================
    /// <summary>
    /// In-raid HUD (live raid or replay): retreat/exit, target name, destruction bar and stars, timer, army
    /// bubble over the crowd, and the result card with trophies and loot. Touches pass through to steering.
    /// </summary>
    public sealed class RaidHud : UIScreen
    {
        readonly Text title, subtitle, timer, pctText, armyText, hint, resultTitle, resultLine, resultLine2;
        readonly ProgressBar pctBar;
        readonly Image[] stars = new Image[3];
        readonly RectTransform armyBubble, resultCard;
        readonly Button exitButton, speedButton, continueButton, retryButton;
        readonly Image[] resultStars = new Image[3];
        RaidRunner raid;
        int shownCount = -1;
        float resultTimer = -1f;

        protected override bool ScaleIn => false;

        public RaidHud(UIRoot ui, Transform parent) : base(ui, parent, "RaidHud")
        {
            var bubble = UIKit.Panel(Root, Theme.Primary, "ArmyBubble", 1.5f);
            bubble.raycastTarget = false;
            armyBubble = bubble.rectTransform;
            armyBubble.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(150f, 86f));
            armyText = UIKit.Text(armyBubble, "0", Theme.H3 - 6, Color.white, TextAnchor.MiddleCenter, true);
            armyText.rectTransform.Stretch(10f, 0f, 10f, 4f);

            var safe = UIKit.Rect("Safe", Root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();
            var top = UIKit.Panel(safe, Theme.PanelSoft, "Top", 1.4f);
            top.raycastTarget = false;
            ArenaUi.Band(top.rectTransform, 24f, 24f, 24f, 250f);
            exitButton = UIKit.Button(top.transform, "RETREAT", Theme.Danger, OnExit, Theme.Small - 6);
            exitButton.GetComponent<RectTransform>().Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -16f), new Vector2(220f, 96f));
            title = ArenaUi.Label(top.rectTransform, "", Theme.Body - 6, Color.white, 250f, 14f, 200f, 56f, TextAnchor.MiddleCenter);
            subtitle = ArenaUi.Label(top.rectTransform, "", Theme.Small - 8, Theme.Gold, 250f, 70f, 200f, 40f, TextAnchor.MiddleCenter);
            timer = ArenaUi.Label(top.rectTransform, "", Theme.Caption, Color.white, 0f, 20f, 24f, 70f, TextAnchor.MiddleRight);
            timer.rectTransform.anchorMin = new Vector2(1f, 1f);
            timer.rectTransform.offsetMin = new Vector2(-180f, timer.rectTransform.offsetMin.y);
            speedButton = UIKit.Button(top.transform, "2×", Theme.Card, ToggleSpeed, Theme.Small - 4);
            speedButton.GetComponent<RectTransform>().Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -16f), new Vector2(150f, 96f));
            pctBar = UIKit.Bar(top.transform, new Color(0f, 0f, 0f, 0.4f), Theme.Danger);
            ArenaUi.Band(pctBar.Root, 30f, 270f, 140f, 44f);
            pctText = ArenaUi.Label(top.rectTransform, "0%", Theme.Small - 4, Color.white, 30f, 186f, 270f, 50f, TextAnchor.MiddleLeft);
            for (int i = 0; i < 3; i++)
            {
                stars[i] = UIKit.Image(top.transform, Theme.Star, new Color(1f, 1f, 1f, 0.18f), "Star");
                stars[i].rectTransform.Place(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-200f + i * 76f, -168f), new Vector2(68f, 68f));
            }
            hint = UIKit.Text(safe, "Drag to steer · dodge the red circles · destroy the HQ", Theme.Small - 4, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter, true);
            hint.rectTransform.anchorMin = new Vector2(0f, 0f);
            hint.rectTransform.anchorMax = new Vector2(1f, 0f);
            hint.rectTransform.pivot = new Vector2(0.5f, 0f);
            hint.rectTransform.offsetMin = new Vector2(30f, 40f);
            hint.rectTransform.offsetMax = new Vector2(-30f, 100f);
            hint.resizeTextForBestFit = true;
            hint.resizeTextMinSize = 18;
            hint.resizeTextMaxSize = Theme.Small - 4;

            var card = UIKit.Panel(safe, Theme.Panel, "Result", 1.4f);
            resultCard = card.rectTransform;
            resultCard.anchorMin = new Vector2(0f, 0.5f);
            resultCard.anchorMax = new Vector2(1f, 0.5f);
            resultCard.pivot = new Vector2(0.5f, 0.5f);
            resultCard.offsetMin = new Vector2(50f, -390f);
            resultCard.offsetMax = new Vector2(-50f, 390f);
            resultTitle = ArenaUi.Label(resultCard, "", Theme.H1, Color.white, 30f, 40f, 30f, 120f, TextAnchor.MiddleCenter);
            for (int i = 0; i < 3; i++)
            {
                resultStars[i] = UIKit.Image(resultCard, Theme.Star, Theme.Gold, "Star");
                resultStars[i].rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 150f, -250f), new Vector2(130f, 130f));
            }
            resultLine = ArenaUi.Label(resultCard, "", Theme.Body - 4, Color.white, 30f, 340f, 30f, 70f, TextAnchor.MiddleCenter);
            resultLine2 = ArenaUi.Label(resultCard, "", Theme.Small - 2, Theme.Gold, 30f, 420f, 30f, 110f, TextAnchor.MiddleCenter);
            retryButton = UIKit.Button(resultCard, "RETRY SAVE", Theme.Warning, () => Ui.Gm.CommitRaid(), Theme.Caption, Theme.Ink);
            retryButton.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(560f, 130f));
            continueButton = UIKit.Button(resultCard, "CONTINUE", Theme.Success, () => Ui.Gm.LeaveRaid(), Theme.H3);
            continueButton.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(560f, 140f));
            resultCard.gameObject.SetActive(false);
        }

        public void ShowFor(RaidRunner r)
        {
            raid = r;
            shownCount = -1;
            resultTimer = -1f;
            resultCard.gameObject.SetActive(false);
            exitButton.gameObject.SetActive(true);
            exitButton.Label().text = r.IsReplay ? "EXIT" : "RETREAT";
            speedButton.gameObject.SetActive(r.IsReplay);
            speedButton.Label().text = "2×";
            timer.gameObject.SetActive(!r.IsReplay);
            title.text = r.IsReplay ? $"{r.Record.AttackerName} vs your base" : r.Target.Name;
            subtitle.text = r.IsReplay
                ? (r.Verified ? "REPLAY · VERIFIED" : "REPLAY · DOESN'T MATCH THE CLAIM")
                : r.Practice ? "PRACTICE RAID" : $"{UIKit.FormatNumber(r.Target.Trophies)} TROPHIES · {League.TierFor(r.Target.Trophies).Name.ToUpperInvariant()}";
            subtitle.color = r.IsReplay && !r.Verified ? Theme.Danger : Theme.Gold;
            hint.gameObject.SetActive(!r.IsReplay);
            Show();
        }

        void ToggleSpeed()
        {
            if (raid == null) return;
            raid.Speed = raid.Speed > 1f ? 1f : 2f;
            speedButton.Label().text = raid.Speed > 1f ? "1×" : "2×";
        }

        void OnExit()
        {
            if (raid == null) return;
            if (raid.IsReplay || raid.Ended) { Ui.Gm.LeaveRaid(); return; }
            Ui.Dialog.Open("Retreat?", "The raid ends now and counts as it stands.", "RETREAT", Theme.Danger, () => raid?.Retreat(), "FIGHT ON");
        }

        public override bool OnBack()
        {
            if (raid != null && raid.Ended && resultCard.gameObject.activeSelf) { Ui.Gm.LeaveRaid(); return true; }
            OnExit();
            return true;
        }

        protected override void OnTick(float dt)
        {
            if (raid == null) return;
            var sim = raid.Sim;
            int pct = sim.Destruction;
            pctBar.Set(pct / 100f);
            pctText.text = $"{pct}% DESTROYED";
            int st = RaidSim.StarsFor(pct, !sim.Hq.Alive);
            for (int i = 0; i < 3; i++) stars[i].color = i < st ? Theme.Gold : new Color(1f, 1f, 1f, 0.18f);
            int left = Mathf.Max(0, (RaidSim.MaxTicks - sim.Tick) / RaidSim.TickHz);
            timer.text = $"{left / 60}:{left % 60:00}";

            bool show = sim.Count > 0 && !raid.Ended;
            if (armyBubble.gameObject.activeSelf != show) armyBubble.gameObject.SetActive(show);
            if (show)
            {
                if (sim.Count != shownCount)
                {
                    shownCount = sim.Count;
                    armyText.text = UIKit.FormatNumber(sim.Count);
                    armyBubble.sizeDelta = new Vector2(Mathf.Max(130f, 70f + armyText.preferredWidth), 86f);
                }
                var cam = Ui.Gm.Cam;
                var world = raid.CrowdPosition + new Vector3(0f, 1.9f + raid.CrowdRadius * 0.15f, raid.CrowdRadius * 0.35f);
                var screen = cam.WorldToScreenPoint(world);
                if (screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screen, null, out var local))
                    armyBubble.anchoredPosition = local + new Vector2(0f, 20f);
            }

            if (raid.Ended && resultTimer < 0f) resultTimer = 1.3f;
            if (resultTimer > 0f)
            {
                resultTimer -= dt;
                if (resultTimer <= 0f) ShowResult();
            }
        }

        /// <summary>Fills the result card from the raid and the save state (GameManager calls it again after saving).</summary>
        public void ShowResult()
        {
            if (raid == null || !raid.Ended) return;
            resultTimer = 0f;
            var o = raid.Outcome;
            resultCard.gameObject.SetActive(true);
            hint.gameObject.SetActive(false);
            exitButton.gameObject.SetActive(false);
            resultTitle.text = raid.IsReplay ? (o.Won ? "BASE RAIDED" : "BASE HELD") : o.Won ? "VICTORY" : "DEFEAT";
            resultTitle.color = o.Won != raid.IsReplay ? Theme.Gold : Theme.Danger;
            for (int i = 0; i < 3; i++) resultStars[i].color = i < o.Stars ? Theme.Gold : new Color(1f, 1f, 1f, 0.15f);
            resultLine.text = $"{o.Destruction}% destroyed{(o.HqDestroyed ? " · HQ down" : "")}";
            var gm = Ui.Gm;
            retryButton.gameObject.SetActive(false);
            if (raid.IsReplay)
                resultLine2.text = raid.Verified ? "Replay checked: the result matches the raider's claim." : "This replay doesn't reproduce the claimed result.\nNo trophies are taken from you.";
            else if (raid.Practice) resultLine2.text = "Practice raid: no trophies or coins.";
            else switch (gm.RaidSave)
            {
                case GameManager.RaidSaveState.Saving: resultLine2.text = "Saving the raid…"; break;
                case GameManager.RaidSaveState.Saved:
                    var c = gm.LastCommit;
                    resultLine2.text = $"Trophies {ArenaUi.Signed(c.Delta)} → {UIKit.FormatNumber(c.NewTrophies)}" +
                                       (c.Loot > 0 ? $"\n+{c.Loot} coins" : "") + (c.CityGain > 0 ? $" · +{c.CityGain} for {Cities.Name(gm.Profile.arena.city)}" : "");
                    break;
                case GameManager.RaidSaveState.Failed:
                    resultLine2.text = "Couldn't save the raid: " + gm.Arena.LastError;
                    retryButton.gameObject.SetActive(true);
                    break;
                default: resultLine2.text = ""; break;
            }
        }

        protected override void OnHide() => raid = null;
    }
}

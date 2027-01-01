using System;
using UnityEngine;
using UnityEngine.UI;

namespace ArmyGrowth
{
    /// <summary>Common chrome for full-page meta screens: background, title, back button, coin pill.</summary>
    public abstract class PageScreen : UIScreen
    {
        protected readonly RectTransform Safe;
        protected readonly Text Coins;

        protected PageScreen(UIRoot ui, Transform parent, string name, string title) : base(ui, parent, name)
        {
            UIKit.Image(Root, Theme.Gradient(new Color(0.08f, 0.16f, 0.36f), Theme.Ink), Color.white, "Background", true).rectTransform.Stretch();
            Safe = UIKit.Rect("Safe", Root).Stretch();
            Safe.gameObject.AddComponent<SafeArea>();
            var head = UIKit.Text(Safe, title, Theme.H2, Color.white, TextAnchor.MiddleCenter, true);
            ((Baniantree.LangText)head).Room = 480f; // between BACK and the coins
            head.rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(560f, 100f));
            var back = UIKit.Button(Safe, "‹ BACK", Theme.Card, () => { Hide(); Ui.Menu.Refresh(); }, Theme.Caption);
            back.GetComponent<RectTransform>().Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -50f), new Vector2(220f, 110f));
            Coins = UIKit.Pill(Safe, null, Color.clear, "0", out var pill);
            pill.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -54f), new Vector2(260f, 92f));
            UIKit.Coin(pill.Find("Icon"), 64f).Stretch();
        }

        protected void RefreshCoins() => Coins.text = UIKit.FormatNumber(Ui.Gm.Profile.coins);

        public override bool OnBack()
        {
            Hide();
            Ui.Menu.Refresh();
            return true;
        }

        /// <summary>Shared row layout: icon on the left, title + detail, action button on the right.</summary>
        protected static Button Row(ScrollList list, Color iconColor, Sprite icon, string title, string detail,
            string action, Color actionColor, bool interactable, Action onAction, int price = -1)
        {
            var row = list.AddRow(200f, Theme.Card);
            var badge = UIKit.Image(row, Theme.Circle, new Color(1f, 1f, 1f, 0.08f), "IconBg");
            badge.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(150f, 150f));
            var ic = UIKit.Image(badge.transform, icon, iconColor, "Icon");
            ic.rectTransform.Stretch(28f, 28f, 28f, 28f);

            UIKit.Text(row, title, Theme.Body, Color.white, TextAnchor.LowerLeft, true).rectTransform
                .Place(new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(196f, 4f), new Vector2(460f, 70f));
            UIKit.Text(row, detail, Theme.Small - 2, Theme.Muted, TextAnchor.UpperLeft).rectTransform
                .Place(new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(196f, -4f), new Vector2(460f, 80f));

            var btn = UIKit.Button(row, action, actionColor, onAction, Theme.Caption);
            btn.GetComponent<RectTransform>().Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(280f, 130f));
            btn.interactable = interactable;
            if (price >= 0)
            {
                var label = btn.Label();
                label.text = UIKit.FormatNumber(price);
                label.rectTransform.Stretch(84f, 6f, 16f, 10f);
                UIKit.Coin(btn.transform, 56f).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(56f, 56f));
            }
            return btn;
        }
    }

    // ======================================================================
    public sealed class ShopScreen : PageScreen
    {
        enum Tab { Upgrades, Weapons, Champions, Skins, Squad, Premium }

        static readonly string[] TabNames = { "UPGRADES", "WEAPONS", "CHAMPS", "SKINS", "SQUAD", "PREMIUM" };

        readonly Button[] tabs = new Button[6];
        readonly ScrollList list;
        Tab tab;

        public ShopScreen(UIRoot ui, Transform parent) : base(ui, parent, "Shop", "SHOP")
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                var t = (Tab)i;
                tabs[i] = UIKit.Button(Safe, TabNames[i], Theme.Card, () => Select(t, true), Theme.Small - 6);
                tabs[i].GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2((i - 2.5f) * 166f, -200f), new Vector2(158f, 100f));
            }
            list = new ScrollList(Safe, 40f, 330f, 40f, 30f);
        }

        protected override void OnShow() => Select(tab, true);

        void Select(Tab t, bool resetScroll)
        {
            tab = t;
            for (int i = 0; i < tabs.Length; i++) tabs[i].GetComponent<Image>().color = i == (int)t ? Theme.Primary : Theme.Card;
            Rebuild(resetScroll);
        }

        void Rebuild(bool resetScroll)
        {
            RefreshCoins();
            list.Clear(resetScroll);
            var p = Ui.Gm.Profile;
            switch (tab)
            {
                case Tab.Upgrades:
                    for (int i = 0; i < 4; i++)
                    {
                        var u = (UpgradeType)i;
                        int lvl = Progression.UpgradeLevel(p, u);
                        bool max = Progression.UpgradeMaxed(p, u);
                        int price = Progression.UpgradePrice(p, u);
                        string detail = $"LV {lvl}: {Progression.UpgradeEffect(u, lvl)}" + (max ? "" : $"\nNext: {Progression.UpgradeEffect(u, lvl + 1)}");
                        Row(list, Theme.Gold, Theme.Star, Progression.UpgradeName(u), detail,
                            max ? "MAX" : "", Theme.Success, !max && p.coins >= price,
                            () => Buy(Progression.BuyUpgrade(p, u)), max ? -1 : price);
                    }
                    break;

                case Tab.Weapons:
                    for (int i = 0; i < GameConfig.WeaponCount; i++)
                    {
                        var w = (WeaponType)i;
                        var stats = GameConfig.Weapon(w);
                        if (!Progression.OwnsWeapon(p, w))
                        {
                            Row(list, stats.Color, Theme.Circle, stats.Name, WeaponBlurb(w), "", Theme.Success,
                                p.coins >= stats.UnlockCost, () => Buy(Progression.BuyWeapon(p, w)), stats.UnlockCost);
                            continue;
                        }
                        bool equipped = p.equippedWeapon == i;
                        bool max = Progression.WeaponMaxed(p, w);
                        int price = Progression.WeaponUpgradePrice(p, w);
                        var row = Row(list, stats.Color, Theme.Circle, $"{stats.Name}  LV {p.weaponLevels[i]}", WeaponBlurb(w),
                            max ? "MAX" : "", Theme.Success, !max && p.coins >= price, () => Buy(Progression.UpgradeWeapon(p, w)), max ? -1 : price);
                        // Equip toggle sits on the icon.
                        var equip = UIKit.Button(row.transform.parent, equipped ? "EQUIPPED" : "EQUIP", equipped ? Theme.Success : Theme.Primary,
                            () => { Progression.EquipWeapon(p, w); Rebuild(false); }, Theme.Small - 6);
                        equip.GetComponent<RectTransform>().Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 10f), new Vector2(160f, 56f));
                        equip.interactable = !equipped;
                    }
                    break;

                case Tab.Champions:
                    for (int i = 0; i < Champions.Count; i++)
                    {
                        int k = i;
                        var c = Champions.All[i];
                        int lvl = Champions.Level(p, i);
                        if (lvl <= 0)
                        {
                            Row(list, Theme.Locked, Theme.Star, c.Name, $"{c.Role} · Locked\nUnlock: {c.UnlockText}", "LOCKED", Theme.Locked, false, null);
                            continue;
                        }
                        bool on = p.champion == i, max = lvl >= Champions.MaxLevel;
                        int price = Champions.UpgradeCost(p, i);
                        string detail = $"LV {lvl}: {c.Effect(lvl)}" + (max ? "" : $"\nNext: {c.Effect(lvl + 1)}");
                        var row = Row(list, c.Color, Theme.Star, c.Name, detail, max ? "MAX" : "", Theme.Success, !max && p.coins >= price,
                            () => Buy(Champions.Upgrade(p, k)), max ? -1 : price);
                        var lead = UIKit.Button(row.transform.parent, on ? "LEADING" : "LEAD", on ? Theme.Success : Theme.Primary,
                            () => { Champions.Equip(p, on ? -1 : k); Ui.Gm.OnProfileChanged(); Rebuild(false); }, Theme.Small - 6);
                        lead.GetComponent<RectTransform>().Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 10f), new Vector2(160f, 56f));
                    }
                    break;

                case Tab.Skins:
                    for (int i = 0; i < Progression.Skins.Length; i++)
                    {
                        int k = i;
                        var s = Progression.Skins[i];
                        bool owned = p.skinsOwned[i], on = p.skin == i;
                        if (s.SeasonOnly && !owned)
                        {
                            Row(list, s.Look.Helmet, Theme.Star, s.Name, "Season pass reward (tier 20).\nFree, earned by playing that month.",
                                "SEASON", Theme.Locked, false, null);
                            continue;
                        }
                        if (s.Premium && !owned)
                        {
                            string id = s.ProductId;
                            Row(list, s.Look.Helmet, Theme.Star, s.Name, "Premium cosmetic skin", Ui.Gm.Money.PriceOf(id), Theme.Warning,
                                Ui.Gm.Money.StoreReady, () => Ui.Gm.Money.Buy(id, ok => { if (ok) Ui.Toast.Show($"{s.Name} unlocked!"); Rebuild(false); }));
                            continue;
                        }
                        Row(list, s.Look.Helmet, Theme.Circle, s.Name, owned ? "Owned" : "Cosmetic squad colours",
                            owned ? (on ? "EQUIPPED" : "EQUIP") : "", owned ? (on ? Theme.Success : Theme.Primary) : Theme.Success,
                            owned ? !on : p.coins >= s.Cost,
                            () => { if (owned) { Progression.EquipSkin(p, k); Rebuild(false); } else Buy(Progression.BuySkin(p, k)); },
                            owned ? -1 : s.Cost);
                    }
                    break;

                case Tab.Squad:
                    for (int i = 0; i < Progression.Formations.Length; i++)
                    {
                        int k = i;
                        var f = Progression.Formations[i];
                        bool owned = p.formationsOwned[i], on = p.formation == i;
                        Row(list, Theme.Cyan, Theme.Star, Formations.Name(f.Type), f.Description,
                            owned ? (on ? "ACTIVE" : "USE") : "", owned ? (on ? Theme.Success : Theme.Primary) : Theme.Success,
                            owned ? !on : p.coins >= f.Cost,
                            () => { if (owned) { Progression.EquipFormation(p, k); Rebuild(false); } else Buy(Progression.BuyFormation(p, k)); },
                            owned ? -1 : f.Cost);
                    }
                    break;

                case Tab.Premium:
                {
                    var money = Ui.Gm.Money;
                    bool noAds = p.removeAds;
                    if (money.AdsEnabled)
                    Row(list, Theme.Danger, Theme.Circle, "Remove Ads",
                        noAds ? "Owned. Thank you for supporting the game!" : "No more breaks between levels.\nOptional reward videos stay available.",
                        noAds ? "OWNED" : money.PriceOf(Products.RemoveAds), noAds ? Theme.Locked : Theme.Warning,
                        !noAds && money.StoreReady,
                        () => money.Buy(Products.RemoveAds, ok => { if (ok) Ui.Toast.Show("Ads removed. Thank you!"); Rebuild(false); }));
                    Row(list, Theme.Cyan, Theme.Star, "Restore Purchases", "Re-unlock items bought on this account", "RESTORE", Theme.Primary,
                        money.StoreReady,
                        () => money.Restore(n => { Ui.Toast.Show(n > 0 ? $"Restored {n} purchase(s)" : "Nothing to restore"); Rebuild(false); }));
                    break;
                }
            }
        }

        static string WeaponBlurb(WeaponType w)
        {
            switch (w)
            {
                case WeaponType.Shotgun: return "Close-range spread, hits several enemies";
                case WeaponType.MachineGun: return "Very fast fire, light damage";
                case WeaponType.RocketLauncher: return "Explosive splash, ignores armour";
                case WeaponType.Laser: return "Instant beam that pierces 4 enemies";
                default: return "Reliable all-rounder";
            }
        }

        void Buy(bool ok)
        {
            if (ok) Ui.Gm.OnProfileChanged();
            else Ui.Toast.Show("Not enough coins");
            Rebuild(false);
        }
    }

    // ======================================================================
    public sealed class DailyScreen : PageScreen
    {
        readonly Image[] cells = new Image[DailyRewards.Coins.Length];
        readonly Text[] cellLabels = new Text[DailyRewards.Coins.Length];
        readonly Button claim, claimDouble;
        readonly Text status;

        public DailyScreen(UIRoot ui, Transform parent) : base(ui, parent, "Daily", "DAILY REWARD")
        {
            UIKit.Text(Safe, "Come back every day. Day 7 pays big!", Theme.Caption, Theme.Muted).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(960f, 60f));
            for (int i = 0; i < cells.Length; i++)
            {
                bool big = i == cells.Length - 1;
                int row = i / 4, col = i % 4;
                Vector2 pos = big ? new Vector2(225f, -700f) : row == 0
                    ? new Vector2((col - 1.5f) * 235f, -420f)
                    : new Vector2((col - 1f) * 235f - 120f, -700f);
                var cell = UIKit.Panel(Safe, Theme.Card, $"Day{i + 1}", 1.4f);
                cell.raycastTarget = false;
                cell.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), pos, big ? new Vector2(440f, 250f) : new Vector2(215f, 250f));
                cells[i] = cell;
                UIKit.Text(cell.transform, $"DAY {i + 1}", Theme.Small, Color.white).rectTransform
                    .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(200f, 50f));
                UIKit.Coin(cell.transform, big ? 96f : 72f).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), big ? new Vector2(96f, 96f) : new Vector2(72f, 72f));
                cellLabels[i] = UIKit.Text(cell.transform, UIKit.FormatNumber(DailyRewards.Coins[i]), Theme.Caption, Theme.Gold, TextAnchor.MiddleCenter, true);
                cellLabels[i].rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(200f, 56f));
            }

            claim = UIKit.Button(Safe, "CLAIM", Theme.Success, OnClaim, Theme.H2);
            claim.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 360f), new Vector2(640f, 170f));
            claimDouble = UIKit.Button(Safe, "", Theme.Warning, OnClaimDouble, Theme.Caption, Theme.Ink);
            claimDouble.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 200f), new Vector2(640f, 130f));
            status = UIKit.Text(Safe, "", Theme.Caption, Color.white);
            status.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(900f, 60f));
        }

        protected override void OnShow() => Refresh();

        void Refresh()
        {
            RefreshCoins();
            var p = Ui.Gm.Profile;
            var now = DateTime.Now;
            bool can = DailyRewards.CanClaim(p, now);
            int today = DailyRewards.TodayIndex(p, now);
            int done = DailyRewards.ClaimedInCycle(p, now);
            for (int i = 0; i < cells.Length; i++)
            {
                bool claimed = i < done;
                bool current = i == today && can;
                cells[i].color = current ? Theme.Primary : claimed ? new Color(0.2f, 0.45f, 0.3f) : Theme.Card;
                cellLabels[i].text = claimed ? "CLAIMED" : UIKit.FormatNumber(DailyRewards.Coins[i]);
            }
            claim.interactable = can;
            claim.Label().text = can ? $"CLAIM {UIKit.FormatNumber(DailyRewards.Coins[today])}" : "CLAIMED";
            claimDouble.gameObject.SetActive(can && Ui.Gm.Money.RewardedReady);
            claimDouble.Label().text = $"CLAIM {UIKit.FormatNumber(DailyRewards.Coins[today] * 2)}  \u00B7  WATCH AD";
        }

        protected override void OnTick(float dt)
        {
            var p = Ui.Gm.Profile;
            var now = DateTime.Now;
            if (DailyRewards.CanClaim(p, now))
            {
                if (!claim.interactable) Refresh(); // the day rolled over while open
                status.text = $"Day {DailyRewards.TodayIndex(p, now) + 1} of 7 is ready!";
            }
            else
            {
                var t = DailyRewards.UntilNext(now);
                status.text = $"Next reward in {(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
            }
        }

        void OnClaimDouble()
        {
            Ui.Gm.Money.Rewarded(Placements.DailyDouble, () =>
            {
                int got = DailyRewards.Claim(Ui.Gm.Profile, DateTime.Now, 2);
                if (got > 0)
                {
                    Ui.Toast.Show($"+{UIKit.FormatNumber(got)} coins!");
                    Ui.Gm.OnProfileChanged();
                }
                Refresh();
            }, () => Ui.Toast.Show("No video available right now. Try again later."));
        }

        void OnClaim()
        {
            int got = DailyRewards.Claim(Ui.Gm.Profile, DateTime.Now);
            if (got > 0)
            {
                Ui.Toast.Show($"+{UIKit.FormatNumber(got)} coins!");
                Ui.Gm.OnProfileChanged();
            }
            Refresh();
        }
    }

    // ======================================================================
    public sealed class AchievementsScreen : PageScreen
    {
        readonly ScrollList list;

        public AchievementsScreen(UIRoot ui, Transform parent) : base(ui, parent, "Awards", "AWARDS")
        {
            list = new ScrollList(Safe, 40f, 200f, 40f, 30f);
        }

        protected override void OnShow() => Rebuild(true);

        void Rebuild(bool resetScroll)
        {
            RefreshCoins();
            list.Clear(resetScroll);
            var p = Ui.Gm.Profile;
            p.EnsureSize(LevelCatalog.Count);
            for (int i = 0; i < Achievements.All.Length; i++)
            {
                int k = i;
                var a = Achievements.All[i];
                bool claimed = Achievements.IsClaimed(p, i), can = Achievements.CanClaim(p, i);
                int prog = Achievements.Progress(p, i);
                var row = list.AddRow(200f, claimed ? new Color(0.12f, 0.24f, 0.2f) : Theme.Card);

                var icon = UIKit.Image(row, Theme.Star, claimed || can ? Theme.Gold : new Color(1f, 1f, 1f, 0.2f), "Icon");
                icon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(130f, 130f));
                UIKit.Text(row, a.Title, Theme.Body, Color.white, TextAnchor.LowerLeft, true).rectTransform
                    .Place(new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(190f, 16f), new Vector2(460f, 64f));
                UIKit.Text(row, a.Description, Theme.Small - 4, Theme.Muted, TextAnchor.UpperLeft).rectTransform
                    .Place(new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(190f, 12f), new Vector2(460f, 40f));
                var bar = UIKit.Bar(row, new Color(0f, 0f, 0f, 0.35f), claimed ? Theme.Success : Theme.Primary);
                bar.Root.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(190f, 26f), new Vector2(330f, 26f));
                bar.Set(prog / (float)a.Target);
                UIKit.Text(row, $"{UIKit.FormatNumber(prog)}/{UIKit.FormatNumber(a.Target)}", Theme.Small - 6, Theme.Muted, TextAnchor.MiddleLeft)
                    .rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(530f, 14f), new Vector2(150f, 50f));

                var btn = UIKit.Button(row, claimed ? "DONE" : "", can ? Theme.Warning : Theme.Locked,
                    () => { if (Achievements.Claim(p, k) > 0) { Ui.Toast.Show($"+{a.Reward} coins!"); Ui.Gm.OnProfileChanged(); } Rebuild(false); },
                    Theme.Caption, can ? Theme.Ink : Color.white);
                btn.GetComponent<RectTransform>().Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(240f, 120f));
                btn.interactable = can;
                if (!claimed)
                {
                    var label = btn.Label();
                    label.text = UIKit.FormatNumber(a.Reward);
                    label.rectTransform.Stretch(74f, 6f, 14f, 10f);
                    UIKit.Coin(btn.transform, 50f).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(50f, 50f));
                }
            }
        }
    }
}

namespace ArmyGrowth
{
    // ======================================================================
    /// <summary>Sound, music and vibration toggles plus version and credits.</summary>
    public sealed class SettingsScreen : PageScreen
    {
        readonly UnityEngine.UI.Button sound, music, vibration, graphics, language;

        public SettingsScreen(UIRoot ui, UnityEngine.Transform parent) : base(ui, parent, "Settings", "SETTINGS")
        {
            sound = Toggle("SOUND EFFECTS", 0, () => { var p = Ui.Gm.Profile; p.soundOn = !p.soundOn; Changed(); });
            music = Toggle("MUSIC", 1, () => { var p = Ui.Gm.Profile; p.musicOn = !p.musicOn; Changed(); });
            vibration = Toggle("VIBRATION", 2, () => { var p = Ui.Gm.Profile; p.vibrationOn = !p.vibrationOn; Changed(); });
            graphics = Toggle("GRAPHICS", 3, () =>
            {
                var p = Ui.Gm.Profile;
                p.graphics = (p.graphics + 1) % 4;
                Changed();
                Ui.Gm.OnGraphicsChanged();
            });
            graphics.GetComponent<UnityEngine.RectTransform>().sizeDelta = new UnityEngine.Vector2(360f, 130f);

            language = Toggle("LANGUAGE", 4, () => Baniantree.LangPicker.Open(Safe, Theme.Success, () => UIKit.PlaySound?.Invoke(Sfx.Click), ShowLanguage));
            language.GetComponent<UnityEngine.RectTransform>().sizeDelta = new UnityEngine.Vector2(360f, 130f);
            language.GetComponent<UnityEngine.UI.Image>().color = Theme.Primary;
            language.name = "Language";
            ShowLanguage();

            var reset = UIKit.Button(Safe, "RESET PROGRESS", Theme.Danger, ConfirmReset, Theme.Caption);
            reset.GetComponent<UnityEngine.RectTransform>().Place(new UnityEngine.Vector2(0.5f, 0f), new UnityEngine.Vector2(0.5f, 0f),
                new UnityEngine.Vector2(0f, 320f), new UnityEngine.Vector2(520f, 120f));

            UIKit.Text(Safe, $"Army Growth v{GameConfig.Version}\nAll art, music and sound effects are original and generated in code.\nMade with Unity.",
                Theme.Small - 2, Theme.Muted).rectTransform
                .Place(new UnityEngine.Vector2(0.5f, 0f), new UnityEngine.Vector2(0.5f, 0f), new UnityEngine.Vector2(0f, 80f), new UnityEngine.Vector2(940f, 200f));
        }

        UnityEngine.UI.Button Toggle(string label, int row, System.Action onClick)
        {
            var card = UIKit.Panel(Safe, Theme.Card, label, 1.4f);
            card.raycastTarget = false;
            card.rectTransform.Place(new UnityEngine.Vector2(0.5f, 1f), new UnityEngine.Vector2(0.5f, 1f),
                new UnityEngine.Vector2(0f, -240f - row * 230f), new UnityEngine.Vector2(960f, 200f));
            UIKit.Text(card.transform, label, Theme.Body, UnityEngine.Color.white, UnityEngine.TextAnchor.MiddleLeft, true).rectTransform
                .Stretch(50f, 0f, 420f, 0f);
            var btn = UIKit.Button(card.transform, "ON", Theme.Success, onClick, Theme.H3);
            btn.GetComponent<UnityEngine.RectTransform>().Place(new UnityEngine.Vector2(1f, 0.5f), new UnityEngine.Vector2(1f, 0.5f),
                new UnityEngine.Vector2(-40f, 0f), new UnityEngine.Vector2(240f, 130f));
            return btn;
        }

        void ShowLanguage() => Baniantree.LangPicker.ShowName(language.Label());

        protected override void OnShow() => Refresh();

        void ConfirmReset()
        {
            Ui.Dialog.Open("Reset all progress?",
                "Levels, stars, coins, upgrades and unlocks will be erased. This can't be undone.",
                "RESET", Theme.Danger, () =>
                {
                    Ui.Gm.ResetProgress();
                    Refresh();
                    Ui.Toast.Show("Progress reset. Good luck, recruit!");
                }, "CANCEL");
        }

        void Changed()
        {
            Ui.Gm.ApplySettings();
            Ui.Gm.OnSettingsChanged();
            Refresh();
        }

        void Refresh()
        {
            RefreshCoins();
            var p = Ui.Gm.Profile;
            Set(sound, p.soundOn);
            Set(music, p.musicOn);
            Set(vibration, p.vibrationOn);
            graphics.Label().text = DeviceQuality.Label(p.graphics);
            graphics.GetComponent<UnityEngine.UI.Image>().color = Theme.Primary;
        }

        static void Set(UnityEngine.UI.Button b, bool on)
        {
            b.Label().text = on ? "ON" : "OFF";
            b.GetComponent<UnityEngine.UI.Image>().color = on ? Theme.Success : Theme.Locked;
        }
    }
}

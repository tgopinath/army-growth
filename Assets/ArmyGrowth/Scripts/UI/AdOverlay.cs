using System;
using UnityEngine;
using UnityEngine.UI;

namespace ArmyGrowth
{
    /// <summary>
    /// Stand-in for a network ad while no ad SDK is configured: a full-screen, clearly labelled
    /// "TEST AD" with a countdown. Rewarded ads must run to the end to grant the reward (closing early
    /// forfeits it, like a real network); interstitials can be skipped after a short delay.
    /// </summary>
    public sealed class AdOverlay : UIScreen
    {
        const float RewardedSeconds = 5f;
        const float InterstitialSeconds = 3f;
        const float SkipAfter = 1.5f;

        readonly Text kind, countdown, body;
        readonly ProgressBar bar;
        readonly Button close;
        readonly RectTransform emblem;
        Action<bool> done;
        bool rewarded;
        float t, length;

        protected override bool ScaleIn => false;

        public AdOverlay(UIRoot ui, Transform parent) : base(ui, parent, "AdOverlay")
        {
            UIKit.Image(Root, Theme.Gradient(new Color(0.12f, 0.08f, 0.3f), new Color(0.02f, 0.02f, 0.08f)), Color.white, "Background", true).rectTransform.Stretch();
            var safe = UIKit.Rect("Safe", Root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();

            var tag = UIKit.Panel(safe, Theme.Warning, "TestTag", 2f);
            tag.raycastTarget = false;
            tag.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -40f), new Vector2(300f, 80f));
            UIKit.Text(tag.transform, "TEST AD", Theme.Caption, Theme.Ink).rectTransform.Stretch();

            kind = UIKit.Text(safe, "", Theme.Caption, Theme.Muted);
            kind.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(900f, 60f));

            emblem = Brand.Emblem(safe, 280f);
            emblem.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 260f), new Vector2(280f, 280f));
            body = UIKit.Text(safe, "", Theme.Body, Color.white, TextAnchor.MiddleCenter, true);
            body.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(900f, 260f));

            countdown = UIKit.Text(safe, "", Theme.H1, Theme.Gold, TextAnchor.MiddleCenter, true);
            countdown.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 420f), new Vector2(400f, 140f));
            bar = UIKit.Bar(safe, new Color(1f, 1f, 1f, 0.15f), Theme.Gold);
            bar.Root.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 360f), new Vector2(700f, 24f));

            close = UIKit.Button(safe, "CLOSE", Theme.Card, Close, Theme.H3);
            close.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(560f, 150f));
        }

        public void Play(bool isRewarded, string placement, Action<bool> onDone)
        {
            Debug.Log($"[ArmyGrowth] Test ad shown: {(isRewarded ? "rewarded" : "interstitial")} ({placement})");
            rewarded = isRewarded;
            done = onDone;
            t = 0f;
            length = isRewarded ? RewardedSeconds : InterstitialSeconds;
            kind.text = isRewarded ? "Rewarded video" : "Break between levels";
            body.text = "This is where a real ad will play once an ad network is set up.\nNo real advertising is shown.";
            Show();
            Root.SetAsLastSibling();
            UpdateButton();
        }

        protected override void OnTick(float dt)
        {
            if (done == null) return;
            t += dt;
            bar.Set(t / length);
            float left = Mathf.Max(0f, length - t);
            countdown.text = left > 0f ? Mathf.CeilToInt(left).ToString() : "";
            emblem.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2f) * 8f);
            UpdateButton();
        }

        void UpdateButton()
        {
            bool finished = t >= length;
            close.interactable = finished || (!rewarded && t >= SkipAfter) || rewarded;
            close.Label().text = finished ? (rewarded ? "CLAIM REWARD" : "CONTINUE") : rewarded ? "CLOSE (NO REWARD)" : t >= SkipAfter ? "SKIP" : "...";
            close.GetComponent<Image>().color = finished ? Theme.Success : Theme.Card;
        }

        void Close()
        {
            if (done == null) return;
            if (!rewarded && t < SkipAfter) return;
            bool completed = t >= length;
            var cb = done;
            done = null;
            Hide();
            cb(rewarded ? completed : true);
        }

        public bool Finished => done != null && t >= length;

        /// <summary>Automation hook (dev autopilot): closes a finished ad as if the button was tapped.</summary>
        public void CloseIfFinished()
        {
            if (Finished) Close();
        }

        /// <summary>Back during an ad behaves like the close button (rewarded: forfeits if unfinished).</summary>
        public override bool OnBack()
        {
            Close();
            return true;
        }
    }
}

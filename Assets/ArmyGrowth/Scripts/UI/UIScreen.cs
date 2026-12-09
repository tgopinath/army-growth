using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Base for full-screen UI layers: fade + slight scale transition, raycast blocking only while
    /// visible, and the GameObject is deactivated once fully hidden so hidden screens cost nothing.
    /// </summary>
    public abstract class UIScreen
    {
        public readonly RectTransform Root;
        protected readonly CanvasGroup Group;
        protected readonly UIRoot Ui;
        float target;
        float alpha;

        public bool Visible => target > 0.5f;
        protected virtual float FadeSpeed => 9f;
        protected virtual bool ScaleIn => true;
        /// <summary>False for pass-through overlays (tutorial hints) so touches still reach the game.</summary>
        protected virtual bool BlocksInput => true;

        protected UIScreen(UIRoot ui, Transform parent, string name)
        {
            Ui = ui;
            Root = UIKit.Rect(name, parent).Stretch();
            Group = Root.gameObject.AddComponent<CanvasGroup>();
            Group.alpha = 0f;
            Group.blocksRaycasts = false;
            Group.interactable = false;
            Root.gameObject.SetActive(false);
        }

        public void Show()
        {
            bool wasVisible = Visible;
            target = 1f;
            Root.gameObject.SetActive(true);
            if (BlocksInput) Root.SetAsLastSibling();
            Group.blocksRaycasts = BlocksInput;
            Group.interactable = BlocksInput;
            if (!wasVisible) OnShow();
        }

        public void Hide()
        {
            if (!Visible && !Root.gameObject.activeSelf) return;
            target = 0f;
            Group.blocksRaycasts = false;
            Group.interactable = false;
            OnHide();
        }

        public void Tick(float dt)
        {
            if (!Root.gameObject.activeSelf) return;
            alpha = Mathf.MoveTowards(alpha, target, dt * FadeSpeed);
            Group.alpha = alpha;
            if (ScaleIn)
            {
                float s = Mathf.Lerp(0.94f, 1f, Mathf.SmoothStep(0f, 1f, alpha));
                Root.localScale = new Vector3(s, s, 1f);
            }
            if (alpha <= 0f && target <= 0f) { Root.gameObject.SetActive(false); return; }
            OnTick(dt);
        }

        protected virtual void OnShow() { }
        protected virtual void OnHide() { }
        protected virtual void OnTick(float dt) { }

        /// <summary>Android back button while this screen is on top. Return true if handled.</summary>
        public virtual bool OnBack() => false;
    }
}

using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArmyGrowth
{
    /// <summary>Code-first uGUI helpers. Every screen is assembled from these few building blocks.</summary>
    public static class UIKit
    {
        /// <summary>Set by GameManager: plays a UI sound (button clicks, star pops, coins).</summary>
        public static Action<Sfx> PlaySound;

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Fill the parent with optional insets (left, top, right, bottom).</summary>
        public static RectTransform Stretch(this RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Anchor to a point of the parent (0..1), pivot on self, offset and size in reference px.</summary>
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(Transform parent, Sprite sprite, Color color, string name = "Image", bool raycast = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border.sqrMagnitude > 0f) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        public static Image Panel(Transform parent, Color color, string name = "Panel", float corner = 1f)
        {
            var img = Image(parent, Theme.Rounded, color, name, true);
            img.pixelsPerUnitMultiplier = corner;
            return img;
        }

        public static Text Text(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter,
            bool shadow = false, string name = "Text")
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Baniantree.LangText>();
            t.font = Theme.Font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = false;
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.45f);
                s.effectDistance = new Vector2(0f, -Mathf.Max(3f, size * 0.07f));
            }
            return t;
        }

        /// <summary>Rounded button with a drop shadow, press bounce and label. <paramref name="onClick"/> runs on release.</summary>
        public static Button Button(Transform parent, string label, Color color, Action onClick, int fontSize = Theme.H3,
            Color? textColor = null, string name = null)
        {
            var img = Image(parent, Theme.Rounded, color, name ?? "Button_" + label, true);
            var go = img.gameObject;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            shadow.effectDistance = new Vector2(0f, -10f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.82f, 0.82f, 0.86f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.6f, 0.8f);
            colors.fadeDuration = 0.06f;
            btn.colors = colors;
            btn.onClick.AddListener(() =>
            {
                PlaySound?.Invoke(Sfx.Click);
                onClick?.Invoke();
            });
            go.AddComponent<ButtonFeedback>();

            // Always create the label (possibly empty) so callers can set it later.
            var t = Text(go.transform, label ?? "", fontSize, textColor ?? Color.white, TextAnchor.MiddleCenter, true, "Label");
            t.rectTransform.Stretch(16f, 6f, 16f, 10f);
            return btn;
        }

        public static Text Label(this Button b) => b.transform.Find("Label")?.GetComponent<Text>();

        /// <summary>Horizontal progress bar (rounded track + fill).</summary>
        public static ProgressBar Bar(Transform parent, Color track, Color fill, string name = "Bar")
        {
            var trackImg = Image(parent, Theme.Rounded, track, name);
            trackImg.pixelsPerUnitMultiplier = 2.5f;
            var fillImg = Image(trackImg.transform, Theme.Rounded, fill, "Fill");
            fillImg.pixelsPerUnitMultiplier = 2.5f;
            var frt = fillImg.rectTransform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(0f, 1f);
            frt.pivot = new Vector2(0f, 0.5f);
            frt.offsetMin = new Vector2(4f, 4f);
            frt.offsetMax = new Vector2(-4f, -4f);
            return new ProgressBar(trackImg.rectTransform, fillImg);
        }

        /// <summary>A small rounded "pill" with an icon on the left and a value, e.g. the coin counter.</summary>
        public static Text Pill(Transform parent, Sprite icon, Color iconColor, string value, out RectTransform root)
        {
            var bg = Panel(parent, Theme.PanelSoft, "Pill", 1.6f);
            bg.raycastTarget = false;
            root = bg.rectTransform;
            var ic = Image(root, icon, iconColor, "Icon");
            ic.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(64f, 64f));
            var t = Text(root, value, Theme.Body, Color.white, TextAnchor.MiddleRight, true, "Value");
            t.rectTransform.Stretch(84f, 0f, 26f, 4f);
            return t;
        }

        /// <summary>A gold coin icon (two stacked circles) inside the given parent.</summary>
        public static RectTransform Coin(Transform parent, float size)
        {
            var outer = Image(parent, Theme.Circle, new Color(0.95f, 0.62f, 0.08f), "Coin");
            outer.rectTransform.sizeDelta = new Vector2(size, size);
            var inner = Image(outer.transform, Theme.Circle, Theme.Gold, "Face");
            inner.rectTransform.Stretch(size * 0.12f, size * 0.12f, size * 0.12f, size * 0.12f);
            return outer.rectTransform;
        }

        public static string FormatNumber(int n)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (n >= 1_000_000) return (n / 1_000_000f).ToString("0.#", inv) + "M";
            if (n >= 10_000) return (n / 1000f).ToString("0.#", inv) + "K";
            return n.ToString("#,0", inv);
        }
    }

    /// <summary>Vertical scrolling list of fixed-height rows (shop, achievements).</summary>
    public sealed class ScrollList
    {
        public readonly RectTransform Root;
        readonly RectTransform content;
        readonly ScrollRect scroll;

        public ScrollList(Transform parent, float left, float top, float right, float bottom)
        {
            Root = UIKit.Rect("List", parent).Stretch(left, top, right, bottom);
            scroll = Root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            var viewport = UIKit.Rect("Viewport", Root).Stretch();
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            content = UIKit.Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 22f;
            layout.padding = new RectOffset(0, 0, 8, 60);
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
        }

        public void Clear(bool resetScroll)
        {
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var child = content.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
            if (resetScroll) scroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>Adds a rounded card row of the given height and returns it.</summary>
        public RectTransform AddRow(float height, Color color)
        {
            var card = UIKit.Panel(content, color, "Row", 1.4f);
            card.raycastTarget = false;
            card.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return card.rectTransform;
        }
    }

    public sealed class ProgressBar
    {
        public readonly RectTransform Root;
        public readonly Image Fill;
        float shown = -1f;

        public ProgressBar(RectTransform root, Image fill)
        {
            Root = root;
            Fill = fill;
            Set(0f);
        }

        public void Set(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Abs(value - shown) < 0.001f) return;
            shown = value;
            Fill.rectTransform.anchorMax = new Vector2(value, 1f);
            Fill.enabled = value > 0.005f;
        }
    }

    /// <summary>Press-down squash and release spring for any button. Uses unscaled time.</summary>
    public sealed class ButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        float target = 1f, scale = 1f, velocity;

        public void OnPointerDown(PointerEventData e) => target = 0.92f;
        public void OnPointerUp(PointerEventData e) => target = 1f;
        public void OnPointerExit(PointerEventData e) => target = 1f;

        void OnDisable()
        {
            target = scale = 1f;
            velocity = 0f;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            scale = Mathf.SmoothDamp(scale, target, ref velocity, 0.05f, Mathf.Infinity, Time.unscaledDeltaTime);
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }

    /// <summary>Keeps its RectTransform inside Screen.safeArea (notches, rounded corners, gesture bars).</summary>
    public sealed class SafeArea : MonoBehaviour
    {
        Rect applied;
        Vector2Int screen;

        void Update()
        {
            var sa = Screen.safeArea;
            if (sa == applied && screen.x == Screen.width && screen.y == Screen.height) return;
            applied = sa;
            screen = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}

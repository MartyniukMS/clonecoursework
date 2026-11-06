using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace VirtualMuseum.EditorTools
{
    /// <summary>Допоміжні методи для побудови World Space UI з коду (абсолютна верстка від верхнього лівого кута).</summary>
    public static class UIFactory
    {
        public static TMP_FontAsset Font;
        public static Sprite Rounded;
        public static Sprite Circle;

        public static readonly Color PanelColor = new Color(0.07f, 0.075f, 0.09f, 0.94f);
        public static readonly Color AccentColor = new Color(0.89f, 0.71f, 0.36f, 1f);
        public static readonly Color TextColor = new Color(0.95f, 0.94f, 0.91f, 1f);
        public static readonly Color MutedText = new Color(0.72f, 0.7f, 0.66f, 1f);
        public static readonly Color ButtonColor = new Color(0.18f, 0.19f, 0.23f, 1f);

        public static Canvas WorldCanvas(string name, Transform parent, Vector2 sizePx, float metersPerPixel, bool interactive)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = sizePx;
            rt.localScale = Vector3.one * metersPerPixel;
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            if (interactive)
            {
                go.AddComponent<GraphicRaycaster>();
                go.AddComponent<TrackedDeviceGraphicRaycaster>();
            }
            return canvas;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Розміщення від верхнього лівого кута батька (px).</summary>
        public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
            return rt;
        }

        public static Image Image(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            img.type = sprite ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft, FontStyles style = FontStyles.Normal)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (Font) t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        public static Button Button(string name, Transform parent, string label, float fontSize, out TextMeshProUGUI labelText, Color? bg = null)
        {
            var img = Image(name, parent, bg ?? ButtonColor, Rounded);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.35f, 1.3f, 1.15f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.selectedColor = Color.white;
            colors.colorMultiplier = 1.6f;
            colors.fadeDuration = 0.08f;
            b.colors = colors;
            b.targetGraphic = img;
            labelText = Text("Label", img.transform, label, fontSize, TextColor, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(labelText.rectTransform, 6f);
            labelText.overflowMode = TextOverflowModes.Overflow;
            labelText.enableAutoSizing = true;
            labelText.fontSizeMin = fontSize * 0.6f;
            labelText.fontSizeMax = fontSize;
            return b;
        }
    }
}

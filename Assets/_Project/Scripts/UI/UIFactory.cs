using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GardenWise
{
    // builds the overlay menus in code (pause, options, garden guide, hotbar, hints) with the colours of the team UI,
    // so they need no hand-made prefab and work in every scene that has a canvas
    public static class UIFactory
    {
        public static readonly Color DarkGreen = new Color(0.11f, 0.24f, 0.17f, 0.97f);
        public static readonly Color ButtonGreen = new Color(0.25f, 0.52f, 0.28f, 1f);
        public static readonly Color ButtonDark = new Color(0.2f, 0.4f, 0.27f, 1f);
        public static readonly Color Gold = new Color(1f, 0.8f, 0.2f, 1f);
        public static readonly Color Shade = new Color(0f, 0f, 0f, 0.55f);
        public static readonly Color Card = new Color(1f, 1f, 1f, 0.08f);

        public static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        // anchored at one point of the parent (0.5, 0.5 = centre)
        public static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static RectTransform Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Image CreatePanel(string name, Transform parent, Color color)
        {
            RectTransform rect = CreateRect(name, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, TextAlignmentOptions alignment)
        {
            RectTransform rect = CreateRect(name, parent);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = Color.white;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }

        public static Button CreateButton(string name, Transform parent, string text, Vector2 size, UnityAction onClick)
        {
            Image image = CreatePanel(name, parent, ButtonGreen);
            image.rectTransform.sizeDelta = size;

            Button button = image.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(onClick);

            TextMeshProUGUI label = CreateText("Label", image.transform, text, 30f, TextAlignmentOptions.Center);
            Stretch(label.rectTransform);
            return button;
        }

        public static VerticalLayoutGroup AddColumn(GameObject target, float spacing, int padding)
        {
            VerticalLayoutGroup layout = target.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        // fixed height for an element inside a layout group
        public static void SetHeight(Component element, float height)
        {
            LayoutElement layout = element.GetComponent<LayoutElement>();
            if (layout == null) layout = element.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = height;
            layout.minHeight = height;
        }

        // "Mouse sensitivity   <  2.0  >": the arrows change the value, works with a mouse and with a VR pointer
        public static TextMeshProUGUI CreateStepper(Transform parent, string label, Action<int> onStep)
        {
            RectTransform row = CreateRect(label, parent);
            SetHeight(row, 60f);

            TextMeshProUGUI name = CreateText("Name", row, label, 28f, TextAlignmentOptions.MidlineLeft);
            name.rectTransform.anchorMin = new Vector2(0f, 0f);
            name.rectTransform.anchorMax = new Vector2(0.55f, 1f);
            name.rectTransform.offsetMin = new Vector2(10f, 0f);
            name.rectTransform.offsetMax = Vector2.zero;

            Button left = CreateButton("Less", row, "<", new Vector2(64f, 52f), () => onStep(-1));
            Place(left.GetComponent<RectTransform>(), new Vector2(0.58f, 0.5f), Vector2.zero, new Vector2(64f, 52f));
            left.GetComponent<RectTransform>().pivot = new Vector2(0f, 0.5f);

            TextMeshProUGUI value = CreateText("Value", row, "", 28f, TextAlignmentOptions.Center);
            value.rectTransform.anchorMin = new Vector2(0.58f, 0f);
            value.rectTransform.anchorMax = new Vector2(1f, 1f);
            value.rectTransform.offsetMin = new Vector2(70f, 0f);
            value.rectTransform.offsetMax = new Vector2(-70f, 0f);
            value.color = Gold;

            Button right = CreateButton("More", row, ">", new Vector2(64f, 56f), () => onStep(1));
            Place(right.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(64f, 52f));
            return value;
        }

        // dark panel just behind a text, so it stays readable over the light gravel or the sky
        public static Image CreateBackdrop(TMP_Text text)
        {
            if (text == null) return null;

            Image backdrop = CreatePanel(text.name + " Backdrop", text.transform.parent, Shade);
            backdrop.raycastTarget = false;
            RectTransform rect = backdrop.rectTransform;
            RectTransform source = text.rectTransform;
            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMax;
            rect.pivot = source.pivot;
            rect.anchoredPosition = source.anchoredPosition;
            backdrop.transform.SetSiblingIndex(text.transform.GetSiblingIndex());
            backdrop.gameObject.SetActive(false);
            return backdrop;
        }

        // call after changing the text: the backdrop takes the size of the written lines
        public static void FitBackdrop(Image backdrop, TMP_Text text)
        {
            if (backdrop == null || text == null) return;

            bool empty = string.IsNullOrEmpty(text.text);
            if (backdrop.gameObject.activeSelf == empty) backdrop.gameObject.SetActive(!empty);
            if (empty) return;

            Vector2 size = text.GetPreferredValues(text.text, text.rectTransform.rect.width, 0f);
            RectTransform rect = backdrop.rectTransform;
            float top = text.rectTransform.anchoredPosition.y;
            float height = size.y + 12f;
            rect.sizeDelta = new Vector2(Mathf.Min(size.x, text.rectTransform.rect.width) + 32f, height);

            // a text aligned to its top grows downwards, a centred one around its middle
            bool alignedTop = (text.alignment & (TextAlignmentOptions)0xFF00) == (TextAlignmentOptions)0x100;
            rect.anchoredPosition = alignedTop
                ? new Vector2(text.rectTransform.anchoredPosition.x, top + text.rectTransform.rect.height / 2f - height / 2f + 6f)
                : text.rectTransform.anchoredPosition;
        }

        // a full-screen dark layer that blocks the clicks on what is behind
        public static Image CreateBlocker(string name, Transform parent)
        {
            Image blocker = CreatePanel(name, parent, new Color(0f, 0f, 0f, 0.6f));
            Stretch(blocker.rectTransform);
            return blocker;
        }
    }
}

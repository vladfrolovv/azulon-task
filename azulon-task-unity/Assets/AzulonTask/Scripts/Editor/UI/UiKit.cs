using System;
using AzulonTask.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AzulonTask.Editor.UI
{
    /// <summary>Small factory for building uGUI hierarchies in code, with the theme's sprites and fonts.</summary>
    public sealed class UiKit
    {
        public UiKit(UiTheme theme)
        {
            Theme = theme;
        }

        public UiTheme Theme { get; }

        // ---- Rects ----

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>Anchors at one point (<paramref name="anchor"/>) with the same pivot; position and size in pixels.</summary>
        public static RectTransform At(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot ?? anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>Stretches to the parent with insets.</summary>
        public static RectTransform Fill(RectTransform rect, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        /// <summary>Stretches across the parent's width, at a fixed height from the top.</summary>
        public static RectTransform TopRow(RectTransform rect, float top, float height, float left = 0f, float right = 0f)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        public static RectTransform BottomRow(RectTransform rect, float bottom, float height, float left = 0f, float right = 0f)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, bottom + height);
            return rect;
        }

        // ---- Graphics ----

        public Image Image(Transform parent, string name, Sprite sprite, Color color, float pixelsPerUnitMultiplier = 2f)
        {
            var rect = Rect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero)
            {
                image.type = UnityEngine.UI.Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            }
            else
            {
                image.preserveAspect = true;
            }

            return image;
        }

        public Image Panel(Transform parent, string name, Color? color = null) => Image(parent, name, Theme.Panel, color ?? Theme.PanelColor);

        public Image Rounded(Transform parent, string name, Color color, float pixelsPerUnitMultiplier = 2f) =>
            Image(parent, name, Theme.Rounded, color, pixelsPerUnitMultiplier);

        public Image Icon(Transform parent, string name, Sprite sprite, Color? color = null)
        {
            var image = Image(parent, name, sprite, color ?? Color.white);
            image.preserveAspect = true;
            return image;
        }

        public TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool body = false)
        {
            var rect = Rect(name, parent);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = body ? Theme.BodyFont : Theme.Font;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.text = text;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = true;
            return label;
        }

        /// <summary>A button with a sliced background and a centred label.</summary>
        public Button Button(Transform parent, string name, Sprite sprite, Color color, string text, float fontSize, Color textColor, out TextMeshProUGUI label)
        {
            var image = Image(parent, name, sprite, color);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.disabledColor = new Color(0.8f, 0.8f, 0.8f, 0.9f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            label = Text(image.transform, "Label", text, fontSize, textColor, TextAlignmentOptions.Center);
            Fill(label.rectTransform, 12f, 12f, 4f, 14f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return button;
        }

        // ---- Layout ----

        public static VerticalLayoutGroup Vertical(GameObject target, float spacing, RectOffset padding = null, TextAnchor alignment = TextAnchor.UpperLeft)
        {
            var layout = target.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = padding ?? new RectOffset();
            layout.childAlignment = alignment;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static HorizontalLayoutGroup Horizontal(GameObject target, float spacing, RectOffset padding = null, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var layout = target.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = padding ?? new RectOffset();
            layout.childAlignment = alignment;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static LayoutElement Size(Component target, float preferredWidth = -1f, float preferredHeight = -1f, float flexibleWidth = -1f, float flexibleHeight = -1f)
        {
            if (!target.TryGetComponent<LayoutElement>(out var element))
                element = target.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = preferredWidth;
            element.preferredHeight = preferredHeight;
            element.minWidth = preferredWidth;
            element.minHeight = preferredHeight;
            element.flexibleWidth = flexibleWidth;
            element.flexibleHeight = flexibleHeight;
            return element;
        }

        public static ContentSizeFitter FitHeight(GameObject target)
        {
            var fitter = target.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return fitter;
        }

        public static CanvasGroup Group(GameObject target) => target.TryGetComponent<CanvasGroup>(out var group) ? group : target.AddComponent<CanvasGroup>();

        /// <summary>A vertical scroll view; returns the content rect that children go into.</summary>
        public static ScrollRect Scroll(Transform parent, string name, out RectTransform content)
        {
            var root = Rect(name, parent);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            var viewport = Rect("Viewport", root);
            Fill(viewport);
            var mask = viewport.gameObject.AddComponent<RectMask2D>();
            mask.padding = Vector4.zero;
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;
            return scroll;
        }

        // ---- Wiring ----

        /// <summary>Sets a private [SerializeField] on a component by name.</summary>
        public static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field) ?? throw new ArgumentException($"{target.GetType().Name} has no field {field}");
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static T Add<T>(Component host, params (string field, Object value)[] fields) where T : Component
        {
            var component = host.gameObject.AddComponent<T>();
            foreach (var (field, value) in fields)
                Set(component, field, value);
            return component;
        }
    }
}

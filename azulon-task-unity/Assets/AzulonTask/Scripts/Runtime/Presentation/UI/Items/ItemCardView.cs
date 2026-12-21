using System.Collections.Generic;
using AzulonTask.Items;
using AzulonTask.Packing;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>
    /// A small tooltip for the item the player points at or holds (<c>PackingStage.HoverChanged</c>): icon, name,
    /// rarity, value, size and rule chips. The first rule's line shows only while the item is held, when it matters.
    /// It floats next to the pointer and picks the side that keeps it off the item itself, the van's cargo grid,
    /// the HUD and the packing panel, and as far as it can off other items.
    /// </summary>
    public sealed class ItemCardView : MonoBehaviour
    {
        [SerializeField] private RectTransform _panel;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _iconBackground;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _rarity;
        [SerializeField] private GameObject _newBadge;
        [SerializeField] private TMP_Text _value;
        [SerializeField] private TMP_Text _size;
        [SerializeField] private RuleChipView _ruleTemplate;
        [SerializeField] private GameObject _rulesRow;
        [SerializeField] private TMP_Text _line;
        [SerializeField, Tooltip("Gap between the tooltip and what it avoids, in canvas units.")] private float _gap = 18f;
        [SerializeField, Tooltip("Keep-out box around the pointer when the item cannot be found, in canvas units.")] private float _pointerBox = 140f;
        [SerializeField, Tooltip("Keep-out band under the top edge for the HUD, in canvas units.")] private float _hudBand = 112f;
        [SerializeField] private float _follow = 16f;

        private readonly List<PackingItem> _items = new();
        private UiContext _context;
        private ViewPool<RuleChipView> _rules;
        private ItemDefinition _shown;
        private PackingItem _target;
        private bool _held;
        private bool _snap;

        public ItemDefinition Shown => _shown;
        public RectTransform Panel => _panel;
        /// <summary>Screen rect of the item the tooltip avoids (pixels), for checks.</summary>
        public Rect TargetRect { get; private set; }
        /// <summary>Editor tools set a pointer position (screen pixels); null reads the mouse.</summary>
        public Vector2? PointerOverride { get; set; }

        public void Bind(UiContext context)
        {
            _context = context;
            _rules ??= new ViewPool<RuleChipView>(_ruleTemplate);
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = Vector2.zero;
            _panel.gameObject.SetActive(false);
        }

        public void Show(ItemDefinition item)
        {
            if (item == null)
            {
                Hide();
                return;
            }

            var wasHidden = _shown == null;
            var changed = item != _shown;
            _shown = item;
            _items.Clear();
            _items.AddRange(FindObjectsByType<PackingItem>(FindObjectsSortMode.None));
            _target = null;
            if (changed)
                Fill(item);
            _panel.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);
            Juice.Fade(_context.Animator, _group, 1f, 0.12f);
            if (wasHidden)
            {
                _snap = true;
                Juice.Appear(_context.Animator, _panel, 0.18f);
            }

            Place(0f);
        }

        /// <summary>The player holds an item: show the rule line (placement is when rules matter).</summary>
        public void SetHeld(bool held)
        {
            if (_held == held)
                return;
            _held = held;
            if (_shown == null)
                return;
            RefreshLine(_shown);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);
        }

        public void Hide()
        {
            if (_shown == null)
                return;
            _shown = null;
            _target = null;
            Juice.Fade(_context.Animator, _group, 0f, 0.12f).OnComplete(() =>
            {
                if (_shown == null)
                    _panel.gameObject.SetActive(false);
            });
        }

        /// <summary>Follows the pointer; called every frame by the UI root.</summary>
        public void Tick(float deltaTime)
        {
            if (_shown != null)
                Place(deltaTime);
        }

        private void Fill(ItemDefinition item)
        {
            var theme = _context.Theme;
            var rarityColor = theme.RarityColor(item.Rarity);
            _icon.sprite = item.Icon;
            _icon.enabled = item.Icon != null;
            _iconBackground.color = Color.Lerp(rarityColor, Color.white, 0.75f);
            _name.text = item.DisplayName;
            _rarity.text = item.Rarity.ToString().ToUpperInvariant();
            _rarity.color = rarityColor;
            _newBadge.SetActive(!_context.Session.Collection.IsDiscovered(item));
            _value.text = UiFormat.Coins(item.Value);
            _size.text = UiFormat.Size(item.Size);

            _rulesRow.SetActive(item.Rules.Count > 0);
            var chips = _rules.Show(item.Rules.Count);
            for (var i = 0; i < item.Rules.Count; i++)
                chips[i].Show(item.Rules[i], theme);
            RefreshLine(item);
        }

        private void RefreshLine(ItemDefinition item)
        {
            var line = _held && item.Rules.Count > 0 ? item.Rules[0].Description : null;
            _line.text = line ?? string.Empty;
            _line.gameObject.SetActive(!string.IsNullOrEmpty(line));
        }

        // ------------------------------------------------------------ placement (screen pixels)

        private void Place(float deltaTime)
        {
            var canvas = _panel.GetComponentInParent<Canvas>().rootCanvas;
            var scale = canvas.scaleFactor;
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            var pointer = PointerOverride ?? (Mouse.current != null ? Mouse.current.position.ReadValue() : screen.center);
            var camera = _context.Stage != null ? _context.Stage.Camera : null;

            _target = FindTarget(camera, pointer);
            var itemRect = _target != null && camera != null ? ScreenBounds(camera, _target) : default;
            if (itemRect.width <= 0f || !itemRect.Contains(pointer))
                itemRect = Union(itemRect, Box(pointer, _pointerBox * scale));
            TargetRect = itemRect;

            var size = _panel.rect.size * scale;
            var gap = _gap * scale;
            var safe = Rect.MinMaxRect(16f * scale, 16f * scale, screen.width - 16f * scale, screen.height - _hudBand * scale);
            var van = VanRect(camera);
            var panel = WorldRect(_context.Root.Packing.Panel);
            var vanOnLeft = van.width > 0f && van.center.x < screen.width * 0.5f;

            // Right, left, above, below the item; the side away from the van first.
            var candidates = new Vector2[4];
            var midY = pointer.y - size.y * 0.5f;
            var midX = pointer.x - size.x * 0.5f;
            var right = new Vector2(itemRect.xMax + gap, midY);
            var left = new Vector2(itemRect.xMin - gap - size.x, midY);
            candidates[0] = vanOnLeft ? right : left;
            candidates[1] = new Vector2(midX, itemRect.yMax + gap);
            candidates[2] = new Vector2(midX, itemRect.yMin - gap - size.y);
            candidates[3] = vanOnLeft ? left : right;

            var best = candidates[0];
            var bestScore = float.MaxValue;
            for (var i = 0; i < candidates.Length; i++)
            {
                var position = Clamp(candidates[i], size, safe);
                var rect = new Rect(position, size);
                var score = 1000f * Overlap(rect, itemRect) + 1000f * Overlap(rect, van) + 300f * Overlap(rect, panel)
                            + OtherItems(camera, rect) + i * 0.5f * size.x * size.y * 0.01f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = position;
                }
            }

            var goal = best / scale;
            _panel.anchoredPosition = _snap || deltaTime <= 0f
                ? goal
                : Vector2.Lerp(_panel.anchoredPosition, goal, 1f - Mathf.Exp(-_follow * deltaTime));
            _snap = false;
        }

        /// <summary>The held copy of the shown item, else the one under or nearest the pointer.</summary>
        private PackingItem FindTarget(Camera camera, Vector2 pointer)
        {
            if (camera == null)
                return null;
            PackingItem best = null;
            var bestDistance = float.MaxValue;
            foreach (var item in _items)
            {
                if (item == null || item.Definition != _shown || item.State is PackingItemState.Riding or PackingItemState.Flying)
                    continue;
                if (item.State == PackingItemState.Held)
                    return item;
                var screen = camera.WorldToScreenPoint(item.FootprintCentre);
                if (screen.z <= 0f)
                    continue;
                var distance = ((Vector2)screen - pointer).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = item;
                }
            }

            return best;
        }

        private float OtherItems(Camera camera, Rect rect)
        {
            if (camera == null)
                return 0f;
            var total = 0f;
            foreach (var item in _items)
            {
                if (item == null || item == _target || item.State != PackingItemState.Pile)
                    continue;
                var screen = camera.WorldToScreenPoint(item.FootprintCentre);
                if (screen.z > 0f && rect.Contains(screen))
                    total += rect.width * rect.height * 0.02f;
            }

            return total;
        }

        private static Rect ScreenBounds(Camera camera, PackingItem item)
        {
            var renderers = item.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return Box(camera.WorldToScreenPoint(item.FootprintCentre), 60f);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
            return Project(camera, bounds.min, bounds.max);
        }

        private Rect VanRect(Camera camera)
        {
            var stage = _context.Stage;
            if (camera == null || stage == null || stage.CargoBay == null)
                return default;
            var size = (Vector3)_context.Session.Cargo.Size;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (var i = 0; i < 8; i++)
            {
                var cell = new Vector3((i & 1) * size.x, ((i >> 1) & 1) * size.y, ((i >> 2) & 1) * size.z);
                var screen = (Vector2)camera.WorldToScreenPoint(stage.CargoBay.CellToWorld(cell));
                min = Vector2.Min(min, screen);
                max = Vector2.Max(max, screen);
            }

            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Rect Project(Camera camera, Vector3 min, Vector3 max)
        {
            var lo = new Vector2(float.MaxValue, float.MaxValue);
            var hi = new Vector2(float.MinValue, float.MinValue);
            for (var i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                var screen = (Vector2)camera.WorldToScreenPoint(corner);
                lo = Vector2.Min(lo, screen);
                hi = Vector2.Max(hi, screen);
            }

            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }

        /// <summary>Screen rect of a UI element on an overlay canvas (world space is screen pixels there).</summary>
        private static Rect WorldRect(RectTransform rect)
        {
            if (rect == null || !rect.gameObject.activeInHierarchy)
                return default;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private static Rect Box(Vector2 centre, float size) => new(centre - Vector2.one * size * 0.5f, Vector2.one * size);

        private static Rect Union(Rect a, Rect b) => a.width <= 0f
            ? b
            : Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        private static Vector2 Clamp(Vector2 position, Vector2 size, Rect safe) => new(
            Mathf.Clamp(position.x, safe.xMin, Mathf.Max(safe.xMin, safe.xMax - size.x)),
            Mathf.Clamp(position.y, safe.yMin, Mathf.Max(safe.yMin, safe.yMax - size.y)));

        private static float Overlap(Rect a, Rect b)
        {
            if (b.width <= 0f || b.height <= 0f)
                return 0f;
            var w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            var h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }
    }
}

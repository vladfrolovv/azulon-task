using AzulonTask.Economy;
using AzulonTask.Items;
using TMPro;
using UnityEngine;

namespace AzulonTask.UI
{
    /// <summary>The one look of the UI: font, sprites and colours. Views read colours from here, never from literals.</summary>
    [CreateAssetMenu(menuName = "Azulon Task/UI Theme", fileName = "UiTheme")]
    public sealed class UiTheme : ScriptableObject
    {
        [Header("Fonts")]
        [Tooltip("Headings, numbers and buttons.")] public TMP_FontAsset Font;
        [Tooltip("Descriptions and small print.")] public TMP_FontAsset BodyFont;

        [Header("Sprites")]
        public Sprite Panel;
        public Sprite Rounded;
        public Sprite ButtonDepth;
        public Sprite Circle;
        public Sprite Bar;
        public Sprite Coin;
        public Sprite Star;
        public Sprite Divider;
        public Sprite IconCheck;
        public Sprite IconCross;
        public Sprite IconArrowUp;
        public Sprite IconPlay;
        public Sprite IconRotate;

        [Header("Base colours")]
        public Color Ink = Hex("2B3245");
        public Color Muted = Hex("7A8199");
        public Color PanelColor = Color.white;
        public Color PanelSoft = Hex("EEF0F6");
        public Color Backdrop = new(0.09f, 0.11f, 0.18f, 0.72f);
        public Color Accent = Hex("FFC21A");
        public Color AccentDark = Hex("B47A00");
        public Color Good = Hex("2EBD6B");
        public Color Bad = Hex("E8434F");
        public Color Info = Hex("3A9BE8");
        public Color Tight = Hex("2EBD6B");
        public Color Perfect = Hex("FF9F1A");
        public Color New = Hex("E8434F");

        [Header("Rarity")]
        public Color Common = Hex("9AA0B0");
        public Color Uncommon = Hex("3DBE5B");
        public Color Rare = Hex("3A8EF0");
        public Color Epic = Hex("A050E0");

        /// <summary>Tint that turns an icon into a dark shape (items not delivered yet). UI images multiply, so black works for any icon.</summary>
        public static readonly Color Silhouette = new(0f, 0f, 0f, 0.72f);

        public Color RarityColor(Rarity rarity) => rarity switch
        {
            Rarity.Uncommon => Uncommon,
            Rarity.Rare => Rare,
            Rarity.Epic => Epic,
            _ => Common,
        };

        public Color MoodColor(OutcomeMood mood) => mood switch
        {
            OutcomeMood.Good => Good,
            OutcomeMood.Bad => Bad,
            _ => Muted,
        };

        public Color GradeColor(LoadGrade grade) => grade switch
        {
            LoadGrade.Perfect => Perfect,
            LoadGrade.Tight => Tight,
            _ => Muted,
        };

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var color) ? color : Color.magenta;
    }
}

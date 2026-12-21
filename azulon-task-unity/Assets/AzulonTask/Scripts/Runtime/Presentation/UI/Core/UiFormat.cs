using System.Collections.Generic;
using System.Globalization;
using System.Text;
using AzulonTask.Economy;
using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.UI
{
    /// <summary>How numbers, sizes and notes are written on screen, in one place.</summary>
    public static class UiFormat
    {
        public static string Coins(int amount) => amount.ToString("N0", CultureInfo.InvariantCulture);

        public static string Size(Vector3Int size) => $"{size.x}\u00D7{size.y}\u00D7{size.z}";

        /// <summary>"×3", for counts.</summary>
        public static string Times(int count) => $"\u00D7{count}";

        public static string Cells(int cells) => cells == 1 ? "1 cell" : $"{cells} cells";

        public static string Percent(float ratio) => $"{Mathf.RoundToInt(ratio * 100f)}%";

        public static string Colored(string text, Color color) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";

        public static string GradeName(LoadGrade grade) => grade switch
        {
            LoadGrade.Perfect => "Perfect load",
            LoadGrade.Tight => "Tight load",
            _ => "Loose load",
        };

        /// <summary>The rule notes of a receipt line ("Intact", "Crushed!", "Living room set") plus the first-delivery note, coloured by mood.</summary>
        public static string Notes(ReceiptLine line, UiTheme theme, float firstDeliveryBonus)
        {
            var builder = new StringBuilder();
            foreach (var outcome in line.Outcomes)
                Append(builder, outcome.Note, theme.MoodColor(outcome.Mood));
            if (line.IsFirstDelivery)
                Append(builder, $"New +{Percent(firstDeliveryBonus)}", theme.New);
            return builder.ToString();
        }

        public static string RuleNames(IReadOnlyList<ItemRule> rules)
        {
            var builder = new StringBuilder();
            foreach (var rule in rules)
            {
                if (rule == null)
                    continue;
                if (builder.Length > 0)
                    builder.Append(", ");
                builder.Append(rule.DisplayName);
            }

            return builder.ToString();
        }

        private static void Append(StringBuilder builder, string note, Color color)
        {
            if (string.IsNullOrEmpty(note))
                return;
            if (builder.Length > 0)
                builder.Append("  ");
            builder.Append(Colored(note, color));
        }
    }
}

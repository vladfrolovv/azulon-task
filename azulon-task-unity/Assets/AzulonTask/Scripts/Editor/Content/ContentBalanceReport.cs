using System.Collections.Generic;
using System.Linq;
using System.Text;
using AzulonTask.Items;
using AzulonTask.Items.Rules;
using AzulonTask.Session;
using UnityEditor;
using UnityEngine;

namespace AzulonTask.Editor.Content
{
    /// <summary>Logs a table of every item (cells, value per cell) and what the pile generator makes from them over many houses.</summary>
    public static class ContentBalanceReport
    {
        private const int Runs = 300;

        [MenuItem("Azulon Task/Content/Log Balance Report")]
        public static string Log()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ContentPaths.GameConfig);
            var sb = new StringBuilder("[Content] Balance report\n");

            sb.AppendLine("id | rarity | size | cells | value | value/cell | rules");
            foreach (var item in config.Catalogue.Items)
            {
                var rules = new StringBuilder();
                foreach (var rule in item.Rules)
                    rules.Append(rule.DisplayName).Append(' ');
                sb.AppendLine($"{item.Id} | {item.Rarity} | {item.Size.x}x{item.Size.y}x{item.Size.z} | {item.CellCount} | {item.Value} | {(float)item.Value / item.CellCount:F1} | {rules}");
            }

            foreach (var level in config.VanUpgrades.Levels)
            {
                foreach (var house in new[] { 0, 5 })
                    AppendPileStats(sb, config, level.Size, level.Name, house);
            }

            var text = sb.ToString();
            Debug.Log(text);
            return text;
        }

        private static void AppendPileStats(StringBuilder sb, GameConfig config, Vector3Int van, string vanName, int house)
        {
            var items = 0f;
            var cells = 0f;
            var value = 0f;
            var rarity = new int[4];
            var fullSets = new Dictionary<SetBonusRule, int>();
            for (var seed = 0; seed < Runs; seed++)
            {
                var pile = new PileGenerator(config.Catalogue, config.Pile, seed).Generate(van, house);
                items += pile.Count;
                foreach (var item in pile)
                {
                    cells += item.CellCount;
                    value += item.Value;
                    rarity[(int)item.Rarity]++;
                }

                foreach (var set in Sets(config))
                {
                    if (set.Members.All(pile.Contains))
                        fullSets[set] = fullSets.GetValueOrDefault(set) + 1;
                }
            }

            var vanCells = van.x * van.y * van.z;
            var total = Mathf.Max(1f, items);
            sb.AppendLine($"{vanName} ({vanCells} cells), house {house}: {items / Runs:F1} items, {cells / Runs:F1} cells " +
                          $"({cells / Runs / vanCells:F2} vans), pile value {value / Runs:F0}, mix C/U/R/E " +
                          $"{rarity[0] / total:P0}/{rarity[1] / total:P0}/{rarity[2] / total:P0}/{rarity[3] / total:P0}");
            foreach (var set in Sets(config))
                sb.AppendLine($"    full {set.SetName} set in the pile: {(float)fullSets.GetValueOrDefault(set) / Runs:P0} of houses");
        }

        private static IEnumerable<SetBonusRule> Sets(GameConfig config)
        {
            var sets = new HashSet<SetBonusRule>();
            foreach (var item in config.Catalogue.Items)
            {
                foreach (var rule in item.Rules)
                {
                    if (rule is SetBonusRule set)
                        sets.Add(set);
                }
            }

            return sets;
        }
    }
}

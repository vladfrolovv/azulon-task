using System;
using System.Collections.Generic;
using AzulonTask.Cargo;
using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.Economy
{
    /// <summary>
    /// Turns the van's contents into coins: item values, then each item's rules, then the load bonus.
    /// The same calculation runs live while packing (preview) and at delivery, so the player is never surprised.
    /// </summary>
    public sealed class PayoutCalculator
    {
        private readonly PayoutSettings _settings;
        private readonly Func<ItemDefinition, bool> _isDiscovered;

        /// <param name="isDiscovered">Tells whether an item was delivered before. Undiscovered items earn the first-delivery bonus.</param>
        public PayoutCalculator(PayoutSettings settings, Func<ItemDefinition, bool> isDiscovered = null)
        {
            _settings = settings ? settings : PayoutSettings.Create();
            _isDiscovered = isDiscovered ?? (_ => true);
        }

        public DeliveryReceipt Calculate(CargoGrid cargo)
        {
            var lines = new List<ReceiptLine>(cargo.Items.Count);
            var itemsTotal = 0;
            var firstTimeSeen = new HashSet<ItemDefinition>();

            foreach (var placed in cargo.Items)
            {
                var line = CalculateLine(cargo, placed, firstTimeSeen);
                lines.Add(line);
                itemsTotal += line.Total;
            }

            var grade = GradeOf(cargo);
            var loadBonus = grade switch
            {
                LoadGrade.Perfect => Mathf.RoundToInt(itemsTotal * _settings.PerfectLoadBonus),
                LoadGrade.Tight => Mathf.RoundToInt(itemsTotal * _settings.TightLoadBonus),
                _ => 0,
            };

            return new DeliveryReceipt(lines, itemsTotal, cargo.FillRatio, grade, loadBonus);
        }

        /// <summary>The current payout of one item, for the hover tooltip and the live labels in the van.</summary>
        public ReceiptLine CalculateLine(CargoGrid cargo, PlacedItem placed)
        {
            return CalculateLine(cargo, placed, new HashSet<ItemDefinition>());
        }

        public LoadGrade GradeOf(CargoGrid cargo)
        {
            if (cargo.Items.Count == 0)
                return LoadGrade.Normal;
            if (cargo.IsFull)
                return LoadGrade.Perfect;
            return cargo.FillRatio >= _settings.TightLoadThreshold ? LoadGrade.Tight : LoadGrade.Normal;
        }

        private ReceiptLine CalculateLine(CargoGrid cargo, PlacedItem placed, HashSet<ItemDefinition> firstTimeSeen)
        {
            var definition = placed.Definition;
            var multiplier = 1f;
            var bonus = 0;
            var outcomes = new List<RuleOutcome>();

            foreach (var rule in definition.Rules)
            {
                var outcome = rule.Evaluate(cargo, placed);
                if (outcome.IsNone)
                    continue;

                outcomes.Add(outcome);
                multiplier *= outcome.Multiplier;
                bonus += outcome.Bonus;
            }

            // Only the first copy of a new item gets the discovery bonus.
            var isFirstDelivery = !_isDiscovered(definition) && firstTimeSeen.Add(definition);
            if (isFirstDelivery)
                multiplier *= 1f + _settings.FirstDeliveryBonus;

            var total = Mathf.Max(0, Mathf.RoundToInt(definition.Value * multiplier) + bonus);
            return new ReceiptLine(placed, definition.Value, outcomes, isFirstDelivery, total);
        }
    }
}

using System;
using System.Collections.Generic;
using AzulonTask.Cargo;
using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.Economy
{
    public sealed class PayoutCalculator
    {
        private readonly PayoutSettings _settings;
        private readonly Func<ItemModel, bool> _isDiscovered;

        public PayoutCalculator(PayoutSettings settings, Func<ItemModel, bool> isDiscovered = null)
        {
            _settings = settings ? settings : PayoutSettings.Create();
            _isDiscovered = isDiscovered ?? (_ => true);
        }

        public ReceiptModel Calculate(CargoModel cargo)
        {
            var lines = new List<ReceiptLineModel>(cargo.Items.Count);
            var itemsTotal = 0;
            var firstTimeSeen = new HashSet<ItemModel>();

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

            return new ReceiptModel(lines, itemsTotal, cargo.FillRatio, grade, loadBonus);
        }

        public ReceiptLineModel CalculateLine(CargoModel cargo, PlacedItemModel placed)
        {
            return CalculateLine(cargo, placed, new HashSet<ItemModel>());
        }

        public LoadGrade GradeOf(CargoModel cargo)
        {
            if (cargo.Items.Count == 0)
                return LoadGrade.Normal;
            if (cargo.IsFull)
                return LoadGrade.Perfect;
            return cargo.FillRatio >= _settings.TightLoadThreshold ? LoadGrade.Tight : LoadGrade.Normal;
        }

        private ReceiptLineModel CalculateLine(CargoModel cargo, PlacedItemModel placed, HashSet<ItemModel> firstTimeSeen)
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

            var isFirstDelivery = !_isDiscovered(definition) && firstTimeSeen.Add(definition);
            if (isFirstDelivery)
                multiplier *= 1f + _settings.FirstDeliveryBonus;

            var total = Mathf.Max(0, Mathf.RoundToInt(definition.Value * multiplier) + bonus);
            return new ReceiptLineModel(placed, definition.Value, outcomes, isFirstDelivery, total);
        }
    }
}

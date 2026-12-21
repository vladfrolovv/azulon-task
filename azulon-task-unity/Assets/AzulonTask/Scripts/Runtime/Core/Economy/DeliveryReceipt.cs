using System.Collections.Generic;
using AzulonTask.Cargo;
using AzulonTask.Items;

namespace AzulonTask.Economy
{
    /// <summary>One item on the receipt: its base value, what the rules did to it and what it finally pays.</summary>
    public sealed class ReceiptLine
    {
        public ReceiptLine(PlacedItem item, int baseValue, IReadOnlyList<RuleOutcome> outcomes, bool isFirstDelivery, int total)
        {
            Item = item;
            BaseValue = baseValue;
            Outcomes = outcomes;
            IsFirstDelivery = isFirstDelivery;
            Total = total;
        }

        public PlacedItem Item { get; }
        public ItemDefinition Definition => Item.Definition;
        public int BaseValue { get; }
        public IReadOnlyList<RuleOutcome> Outcomes { get; }
        public bool IsFirstDelivery { get; }
        public int Total { get; }
    }

    public enum LoadGrade
    {
        Normal = 0,
        Tight = 1,
        Perfect = 2,
    }

    /// <summary>What one delivery pays, line by line. Views read it to play the payout animation.</summary>
    public sealed class DeliveryReceipt
    {
        public DeliveryReceipt(IReadOnlyList<ReceiptLine> lines, int itemsTotal, float fillRatio, LoadGrade grade, int loadBonus)
        {
            Lines = lines;
            ItemsTotal = itemsTotal;
            FillRatio = fillRatio;
            Grade = grade;
            LoadBonus = loadBonus;
        }

        public IReadOnlyList<ReceiptLine> Lines { get; }
        public int ItemsTotal { get; }
        public float FillRatio { get; }
        public LoadGrade Grade { get; }
        public int LoadBonus { get; }
        public int Total => ItemsTotal + LoadBonus;
    }
}

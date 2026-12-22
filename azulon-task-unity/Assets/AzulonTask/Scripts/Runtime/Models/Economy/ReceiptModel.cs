using System.Collections.Generic;
using AzulonTask.Cargo;
using AzulonTask.Items;

namespace AzulonTask.Economy
{
    public sealed class ReceiptLineModel
    {
        public ReceiptLineModel(PlacedItemModel item, int baseValue, IReadOnlyList<RuleOutcome> outcomes, bool isFirstDelivery, int total)
        {
            Item = item;
            BaseValue = baseValue;
            Outcomes = outcomes;
            IsFirstDelivery = isFirstDelivery;
            Total = total;
        }

        public PlacedItemModel Item { get; }
        public ItemModel Definition => Item.Definition;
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

    public sealed class ReceiptModel
    {
        public ReceiptModel(IReadOnlyList<ReceiptLineModel> lines, int itemsTotal, float fillRatio, LoadGrade grade, int loadBonus)
        {
            Lines = lines;
            ItemsTotal = itemsTotal;
            FillRatio = fillRatio;
            Grade = grade;
            LoadBonus = loadBonus;
        }

        public IReadOnlyList<ReceiptLineModel> Lines { get; }
        public int ItemsTotal { get; }
        public float FillRatio { get; }
        public LoadGrade Grade { get; }
        public int LoadBonus { get; }
        public int Total => ItemsTotal + LoadBonus;
    }
}

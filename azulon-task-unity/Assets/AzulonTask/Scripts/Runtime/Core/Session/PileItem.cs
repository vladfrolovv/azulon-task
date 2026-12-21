using AzulonTask.Items;

namespace AzulonTask.Session
{
    /// <summary>One item waiting in the pile outside the house.</summary>
    public sealed class PileItem
    {
        internal PileItem(int id, ItemDefinition definition)
        {
            Id = id;
            Definition = definition;
        }

        /// <summary>Unique within a house, so two identical chairs stay distinct.</summary>
        public int Id { get; }
        public ItemDefinition Definition { get; }

        public override string ToString() => $"#{Id} {Definition.Id}";
    }
}

using AzulonTask.Items;

namespace AzulonTask.Game
{
    public sealed class PileItemModel
    {
        internal PileItemModel(int id, ItemModel definition)
        {
            Id = id;
            Definition = definition;
        }

        public int Id { get; }
        public ItemModel Definition { get; }

        public override string ToString() => $"#{Id} {Definition.Id}";
    }
}

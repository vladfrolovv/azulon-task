using System;
using AzulonTask.Items;

namespace AzulonTask.Progress
{
    /// <summary>
    /// Which items the player has delivered and how many times. An item becomes "discovered" on its first delivery,
    /// which fills its catalogue entry and pays the first-delivery bonus.
    /// </summary>
    public sealed class CollectionLog
    {
        private readonly ProgressData _data;

        public CollectionLog(ProgressData data)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
        }

        public event Action<ItemDefinition> Discovered;

        public int DiscoveredCount => _data.Collection.Count;

        public bool IsDiscovered(ItemDefinition item) => Find(item.Id) != null;

        public int DeliveredCount(ItemDefinition item) => Find(item.Id)?.Delivered ?? 0;

        public void RecordDelivery(ItemDefinition item)
        {
            var entry = Find(item.Id);
            if (entry != null)
            {
                entry.Delivered++;
                return;
            }

            _data.Collection.Add(new CollectionEntry { ItemId = item.Id, Delivered = 1 });
            Discovered?.Invoke(item);
        }

        private CollectionEntry Find(string id) => _data.Collection.Find(entry => entry.ItemId == id);
    }
}

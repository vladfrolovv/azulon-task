using System;
using AzulonTask.Items;

namespace AzulonTask.Progress
{
    public sealed class CollectionModel
    {
        private readonly ProgressModel _data;

        public CollectionModel(ProgressModel data)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
        }

        public event Action<ItemModel> Discovered;

        public int DiscoveredCount => _data.Collection.Count;

        public bool IsDiscovered(ItemModel item) => Find(item.Id) != null;

        public int DeliveredCount(ItemModel item) => Find(item.Id)?.Delivered ?? 0;

        public void RecordDelivery(ItemModel item)
        {
            var entry = Find(item.Id);
            if (entry != null)
            {
                entry.Delivered++;
                return;
            }

            _data.Collection.Add(new CollectionEntryModel { ItemId = item.Id, Delivered = 1 });
            Discovered?.Invoke(item);
        }

        private CollectionEntryModel Find(string id) => _data.Collection.Find(entry => entry.ItemId == id);
    }
}

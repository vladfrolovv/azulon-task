using System;
using System.Collections.Generic;

namespace AzulonTask.Progress
{
    [Serializable]
    public sealed class ProgressModel
    {
        public int Coins;
        public int CargoLevel;
        public int HousesDelivered;
        public int BestDelivery;
        public List<CollectionEntryModel> Collection = new();
    }

    [Serializable]
    public sealed class CollectionEntryModel
    {
        public string ItemId;
        public int Delivered;
    }
}

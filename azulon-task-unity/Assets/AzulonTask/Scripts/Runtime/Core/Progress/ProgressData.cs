using System;
using System.Collections.Generic;

namespace AzulonTask.Progress
{
    /// <summary>Everything saved between play sessions. Plain data, serialised to JSON.</summary>
    [Serializable]
    public sealed class ProgressData
    {
        public int Coins;
        public int CargoLevel;
        public int HousesDelivered;
        public int BestDelivery;
        public List<CollectionEntry> Collection = new();
    }

    [Serializable]
    public sealed class CollectionEntry
    {
        public string ItemId;
        public int Delivered;
    }
}

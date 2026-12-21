namespace AzulonTask.Packing
{
    /// <summary>Where an item visual is in its life: on the pile, in the hand, in the van and so on.</summary>
    public enum PackingItemState
    {
        /// <summary>Lying on the ground, moved by physics.</summary>
        Pile,
        /// <summary>Following the pointer.</summary>
        Held,
        /// <summary>Animating into a spot; not clickable.</summary>
        Flying,
        /// <summary>Sitting exactly on its cargo pose; kinematic.</summary>
        InVan,
        /// <summary>Delivered: parented to the van as it drives off.</summary>
        Riding,
    }
}

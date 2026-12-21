using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.Cargo
{
    /// <summary>An item sitting in the van: which item, where its bottom corner is, and whether it is turned 90 degrees.</summary>
    public sealed class PlacedItem
    {
        internal PlacedItem(ItemDefinition definition, Vector3Int origin, bool rotated)
        {
            Definition = definition;
            Origin = origin;
            Rotated = rotated;
            Size = CargoGrid.RotatedSize(definition.Size, rotated);
        }

        public ItemDefinition Definition { get; }
        public Vector3Int Origin { get; }
        public bool Rotated { get; }

        /// <summary>Size in cells after rotation.</summary>
        public Vector3Int Size { get; }

        public BoundsInt Cells => new(Origin, Size);
        public int Top => Origin.y + Size.y;

        public override string ToString() => $"{Definition.Id} at {Origin}{(Rotated ? " rotated" : "")}";
    }
}

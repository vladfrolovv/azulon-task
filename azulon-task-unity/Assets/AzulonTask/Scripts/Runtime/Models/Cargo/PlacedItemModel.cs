using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.Cargo
{
    public sealed class PlacedItemModel
    {
        internal PlacedItemModel(ItemModel definition, Vector3Int origin, bool rotated)
        {
            Definition = definition;
            Origin = origin;
            Rotated = rotated;
            Size = CargoModel.RotatedSize(definition.Size, rotated);
        }

        public ItemModel Definition { get; }
        public Vector3Int Origin { get; }
        public bool Rotated { get; }

        public Vector3Int Size { get; }

        public BoundsInt Cells => new(Origin, Size);
        public int Top => Origin.y + Size.y;

        public override string ToString() => $"{Definition.Id} at {Origin}{(Rotated ? " rotated" : "")}";
    }
}

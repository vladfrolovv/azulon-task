using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.Cargo
{
    public readonly struct PlacementQuery
    {
        public readonly CargoModel Cargo;
        public readonly ItemModel Item;
        public readonly Vector3Int Origin;
        public readonly Vector3Int Size;

        public PlacementQuery(CargoModel cargo, ItemModel item, Vector3Int origin, Vector3Int size)
        {
            Cargo = cargo;
            Item = item;
            Origin = origin;
            Size = size;
        }
    }

    public readonly struct PlacementCheck
    {
        public static readonly PlacementCheck Allowed = new(true, null);

        public readonly bool IsAllowed;
        public readonly string Reason;

        private PlacementCheck(bool isAllowed, string reason)
        {
            IsAllowed = isAllowed;
            Reason = reason;
        }

        public static PlacementCheck Refuse(string reason) => new(false, reason);
    }

    public readonly struct PlacementResult
    {
        public readonly ItemModel Item;
        public readonly Vector3Int Origin;
        public readonly Vector3Int Size;
        public readonly bool Rotated;
        public readonly bool IsValid;
        public readonly string Reason;

        public PlacementResult(ItemModel item, Vector3Int origin, bool rotated, bool isValid, string reason)
        {
            Item = item;
            Origin = origin;
            Size = CargoModel.RotatedSize(item.Size, rotated);
            Rotated = rotated;
            IsValid = isValid;
            Reason = reason;
        }

        public BoundsInt Cells => new(Origin, Size);
    }
}

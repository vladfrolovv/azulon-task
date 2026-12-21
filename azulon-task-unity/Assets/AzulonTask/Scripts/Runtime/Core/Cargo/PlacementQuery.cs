using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.Cargo
{
    /// <summary>What a rule sees when it is asked about a placement.</summary>
    public readonly struct PlacementQuery
    {
        public readonly CargoGrid Cargo;
        public readonly ItemDefinition Item;
        public readonly Vector3Int Origin;
        public readonly Vector3Int Size;

        public PlacementQuery(CargoGrid cargo, ItemDefinition item, Vector3Int origin, Vector3Int size)
        {
            Cargo = cargo;
            Item = item;
            Origin = origin;
            Size = size;
        }
    }

    /// <summary>Whether a placement is allowed and, when not, why. The reason is shown to the player.</summary>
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

    /// <summary>
    /// The answer to "what happens if I drop this item here?": the cell it lands on and whether it may stay.
    /// The view uses it for the ghost preview; <see cref="CargoGrid.Place"/> accepts only valid results.
    /// </summary>
    public readonly struct PlacementResult
    {
        public readonly ItemDefinition Item;
        public readonly Vector3Int Origin;
        public readonly Vector3Int Size;
        public readonly bool Rotated;
        public readonly bool IsValid;
        public readonly string Reason;

        public PlacementResult(ItemDefinition item, Vector3Int origin, bool rotated, bool isValid, string reason)
        {
            Item = item;
            Origin = origin;
            Size = CargoGrid.RotatedSize(item.Size, rotated);
            Rotated = rotated;
            IsValid = isValid;
            Reason = reason;
        }

        public BoundsInt Cells => new(Origin, Size);
    }
}

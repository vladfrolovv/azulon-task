using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>One house stop on the street: where the van parks and where that house's pile lies.</summary>
    public readonly struct StreetStop
    {
        public StreetStop(int index, Vector3 parkPosition, Transform pileCenter, float pileRadius)
        {
            Index = index;
            ParkPosition = parkPosition;
            PileCenter = pileCenter;
            PileRadius = pileRadius;
        }

        public int Index { get; }
        public Vector3 ParkPosition { get; }
        public Transform PileCenter { get; }
        public float PileRadius { get; }
    }
}

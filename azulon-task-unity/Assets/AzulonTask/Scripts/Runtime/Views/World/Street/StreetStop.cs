using UnityEngine;

namespace AzulonTask.World
{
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

using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>One block of the endless street with a single house stop. Rebuilt with new houses when recycled.</summary>
    public sealed class StreetSegment : MonoBehaviour
    {
        public int Index { get; private set; }
        public Transform PileCenter { get; private set; }

        public void Init(int index, Transform pileCenter)
        {
            Index = index;
            PileCenter = pileCenter;
            name = $"Segment {index}";
        }
    }
}

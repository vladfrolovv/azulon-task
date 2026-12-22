using UnityEngine;

namespace AzulonTask.World
{
    public sealed class StreetSegmentView : MonoBehaviour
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

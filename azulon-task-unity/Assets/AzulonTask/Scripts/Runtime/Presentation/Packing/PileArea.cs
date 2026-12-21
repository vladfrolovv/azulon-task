using AzulonTask.World;
using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>
    /// Physics of the pile outside the house: drops new items in with a tumble, throws items back in an arc,
    /// and notices items that rolled too far away. Reads the pile spot from <see cref="PackingStage"/> each time,
    /// so it follows the van from house to house.
    /// </summary>
    public sealed class PileArea
    {
        private readonly PackingStage _stage;

        public PileArea(PackingStage stage)
        {
            _stage = stage;
        }

        public Vector3 Centre => _stage.PileCenter ? _stage.PileCenter.position : _stage.transform.position;
        public float Radius => _stage.PileRadius;

        /// <summary>
        /// Drops a new item from a little height with a random spin. Items of one batch start on a sunflower spiral
        /// (<paramref name="index"/> of <paramref name="count"/>), so they land side by side and tumble together instead of bouncing apart.
        /// </summary>
        public void DropIn(PackingItem item, int index, int count)
        {
            var spread = Radius * 0.8f * Mathf.Sqrt((index + 0.5f) / Mathf.Max(1, count));
            var angle = index * 137.5f * Mathf.Deg2Rad + Random.Range(-0.3f, 0.3f);
            var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * spread;
            var position = Centre + new Vector3(offset.x, 0.5f + index % 3 * 0.45f, offset.y);
            var rotation = Quaternion.Euler(Random.Range(-30f, 30f), Random.Range(0f, 360f), Random.Range(-30f, 30f));
            item.PlaceAtFootprint(position, rotation);
            item.Launch(Vector3.down * 0.5f, Random.insideUnitSphere * 2.5f);
        }

        /// <summary>Throws the item back onto the pile in an arc over anything in the way; physics takes over for the landing.</summary>
        public void ThrowTo(PackingItem item)
        {
            var offset = Random.insideUnitCircle * (Radius * 0.5f);
            var target = Centre + new Vector3(offset.x, 0.6f, offset.y);
            var distance = Vector3.Distance(item.FootprintCentre, target);
            item.ThrowArc(target, Mathf.Clamp(0.35f + distance * 0.08f, 0.45f, 0.9f), 0.6f + distance * 0.12f, Random.insideUnitSphere * 5f);
        }

        /// <summary>True when the point lies within <paramref name="scale"/> pile radii of the centre (ignoring height).</summary>
        public bool IsNear(Vector3 point, float scale)
        {
            var offset = point - Centre;
            offset.y = 0f;
            return offset.magnitude <= Radius * scale;
        }

        /// <summary>An item fell through the world or rolled off far away.</summary>
        public bool IsLost(PackingItem item)
        {
            var position = item.transform.position;
            return position.y < Centre.y - 4f || !IsNear(position, 6f);
        }
    }
}

using System.Collections.Generic;
using AzulonTask.World;
using UnityEngine;

namespace AzulonTask.Packing
{
    public sealed class PileAreaView
    {
        private readonly PackingStageView _stage;

        public PileAreaView(PackingStageView stage)
        {
            _stage = stage;
        }

        public Vector3 Centre => _stage.PileCenter ? _stage.PileCenter.position : _stage.transform.position;
        public float Radius => _stage.PileRadius;

        public void Settle(IReadOnlyList<PackingItemView> items, float cellSize)
        {
            var taken = new List<Spot>();
            foreach (var other in _existing)
                taken.Add(other);
            _existing.Clear();

            var order = new List<PackingItemView>(items);
            order.RemoveAll(item => item == null);
            order.Sort((a, b) => (b.Definition.Size.x * b.Definition.Size.z).CompareTo(a.Definition.Size.x * a.Definition.Size.z));
            for (var i = 0; i < order.Count; i++)
            {
                var item = order[i];
                var spot = FindSpot(item.Definition.Size, cellSize, taken, out var ground);
                taken.Add(spot);
                item.SettleAt(ground, spot.Rotation);
                item.Appear(0.04f * i);
            }
        }

        public void SettleOne(PackingItemView item, IEnumerable<PackingItemView> pile, float cellSize)
        {
            _existing.Clear();
            foreach (var other in pile)
            {
                if (other != item && other.State == PackingItemState.Pile)
                    _existing.Add(SpotOf(other, cellSize));
            }

            Settle(new[] { item }, cellSize);
        }

        public void AvoidExisting(IEnumerable<PackingItemView> pile, float cellSize)
        {
            _existing.Clear();
            foreach (var other in pile)
            {
                if (other.State == PackingItemState.Pile)
                    _existing.Add(SpotOf(other, cellSize));
            }
        }

        private Spot FindSpot(Vector3Int size, float cellSize, List<Spot> taken, out Vector3 ground)
        {
            var frame = Frame;
            var centre = Centre;
            const float gap = 0.08f;
            for (var k = 0; k < 1500; k++)
            {
                var radius = 0.2f * Mathf.Sqrt(k);
                var angle = k * 137.508f * Mathf.Deg2Rad;
                var local = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                var quarter = Random.value < 0.5f;
                var half = new Vector2(quarter ? size.z : size.x, quarter ? size.x : size.z) * (cellSize * 0.5f) + Vector2.one * (gap * 0.5f);
                var spot = new Spot(local, half, frame * Quaternion.Euler(0f, (quarter ? 90f : 0f) + Random.Range(-5f, 5f), 0f));
                if (taken.Exists(other => other.Overlaps(spot)))
                    continue;
                var world = centre + frame * new Vector3(local.x, 0f, local.y);
                if (!TryGround(world, out ground))
                    continue;
                return spot;
            }

            ground = centre;
            return new Spot(Vector2.zero, Vector2.one * cellSize, frame);
        }

        private bool TryGround(Vector3 point, out Vector3 ground)
        {
            ground = new Vector3(point.x, Centre.y, point.z);
            if (!Physics.Raycast(point + Vector3.up * 4f, Vector3.down, out var hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return true;
            if (hit.collider.GetComponentInParent<PackingItemView>() != null)
                return true;
            if (Mathf.Abs(hit.point.y - Centre.y) > 0.25f)
                return false;
            ground = hit.point;
            return true;
        }

        private Spot SpotOf(PackingItemView item, float cellSize)
        {
            var offset = Quaternion.Inverse(Frame) * (item.FootprintCentre - Centre);
            var size = item.Definition.Size;
            var radius = Mathf.Max(size.x, size.z) * cellSize * 0.5f;
            return new Spot(new Vector2(offset.x, offset.z), Vector2.one * radius, Frame);
        }

        private Quaternion Frame => _stage.PileCenter ? Quaternion.Euler(0f, _stage.PileCenter.eulerAngles.y, 0f) : Quaternion.identity;

        private readonly List<Spot> _existing = new();

        private readonly struct Spot
        {
            public readonly Vector2 Centre;
            public readonly Vector2 Half;
            public readonly Quaternion Rotation;

            public Spot(Vector2 centre, Vector2 half, Quaternion rotation)
            {
                Centre = centre;
                Half = half;
                Rotation = rotation;
            }

            public bool Overlaps(Spot other) =>
                Mathf.Abs(Centre.x - other.Centre.x) < Half.x + other.Half.x && Mathf.Abs(Centre.y - other.Centre.y) < Half.y + other.Half.y;
        }

        public void ThrowTo(PackingItemView item)
        {
            var offset = Random.insideUnitCircle * (Radius * 0.5f);
            var target = Centre + new Vector3(offset.x, 0.6f, offset.y);
            var distance = Vector3.Distance(item.FootprintCentre, target);
            item.ThrowArc(target, Mathf.Clamp(0.35f + distance * 0.08f, 0.45f, 0.9f), 0.6f + distance * 0.12f, Random.insideUnitSphere * 5f);
        }

        public bool IsNear(Vector3 point, float scale)
        {
            var offset = point - Centre;
            offset.y = 0f;
            return offset.magnitude <= Radius * scale;
        }

        public bool IsLost(PackingItemView item)
        {
            var position = item.transform.position;
            return position.y < Centre.y - 4f || !IsNear(position, 6f);
        }
    }
}

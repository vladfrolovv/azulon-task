using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.Packing
{
    public static class ItemPicker
    {
        private const float RayLength = 500f;
        private static readonly RaycastHit[] Hits = new RaycastHit[64];
        private static readonly List<MeshFilter> Filters = new();
        private static readonly Dictionary<Mesh, (Vector3[] vertices, int[] triangles)> Cache = new();

        public static PackingItemView Pick(Ray ray, System.Func<PackingItemView, bool> pickable)
        {
            var count = Physics.RaycastNonAlloc(ray, Hits, RayLength, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var blocker = float.PositiveInfinity;
            PackingItemView best = null;
            var bestDistance = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                var item = Hits[i].collider.GetComponentInParent<PackingItemView>();
                if (item == null)
                {
                    blocker = Mathf.Min(blocker, Hits[i].distance);
                    continue;
                }

                if (item == best || !pickable(item))
                    continue;
                if (!TryHitModel(item, ray, Hits[i].distance, out var distance))
                    continue;
                if (distance < bestDistance)
                {
                    best = item;
                    bestDistance = distance;
                }
            }

            return bestDistance <= blocker + 0.01f ? best : null;
        }

        public static bool TryHitModel(PackingItemView item, Ray ray, float colliderDistance, out float distance)
        {
            distance = float.PositiveInfinity;
            var tested = false;
            Filters.Clear();
            item.Model.GetComponentsInChildren(Filters);
            foreach (var filter in Filters)
            {
                var mesh = filter.sharedMesh;
                if (mesh == null)
                    continue;
                if (!mesh.isReadable)
                {
                    distance = Mathf.Min(distance, colliderDistance);
                    tested = true;
                    continue;
                }

                tested = true;
                if (!Cache.TryGetValue(mesh, out var data))
                    Cache[mesh] = data = (mesh.vertices, mesh.triangles);
                var toLocal = filter.transform.worldToLocalMatrix;
                var origin = toLocal.MultiplyPoint3x4(ray.origin);
                var direction = toLocal.MultiplyVector(ray.direction);
                var vertices = data.vertices;
                var triangles = data.triangles;
                for (var t = 0; t < triangles.Length; t += 3)
                {
                    if (RayTriangle(origin, direction, vertices[triangles[t]], vertices[triangles[t + 1]], vertices[triangles[t + 2]], out var hit) && hit < distance)
                        distance = hit;
                }
            }

            return tested && !float.IsPositiveInfinity(distance);
        }

        private static bool RayTriangle(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0f;
            var ab = b - a;
            var ac = c - a;
            var p = Vector3.Cross(direction, ac);
            var det = Vector3.Dot(ab, p);
            if (Mathf.Abs(det) < 1e-9f)
                return false;
            var inv = 1f / det;
            var s = origin - a;
            var u = Vector3.Dot(s, p) * inv;
            if (u < 0f || u > 1f)
                return false;
            var q = Vector3.Cross(s, ab);
            var v = Vector3.Dot(direction, q) * inv;
            if (v < 0f || u + v > 1f)
                return false;
            t = Vector3.Dot(ac, q) * inv;
            return t > 0f;
        }
    }
}

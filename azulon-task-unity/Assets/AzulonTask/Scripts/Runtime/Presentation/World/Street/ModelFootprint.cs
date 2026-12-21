using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>Measures a model prefab's mesh bounds in its own space, once per prefab.</summary>
    public static class ModelFootprint
    {
        private static readonly Dictionary<GameObject, Bounds> Cache = new();

        public static Bounds Get(GameObject prefab)
        {
            if (Cache.TryGetValue(prefab, out var cached))
                return cached;

            var root = prefab.transform.worldToLocalMatrix;
            var bounds = new Bounds();
            var any = false;
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh)
                    continue;
                var toRoot = root * filter.transform.localToWorldMatrix;
                var local = filter.sharedMesh.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = local.center + Vector3.Scale(local.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2f - Vector3.one);
                    var point = toRoot.MultiplyPoint3x4(corner);
                    if (!any)
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        any = true;
                    }
                    else
                    {
                        bounds.Encapsulate(point);
                    }
                }
            }

            Cache[prefab] = bounds;
            return bounds;
        }

        /// <summary>The bounds after a turn around Y and a uniform scale.</summary>
        public static Bounds Turned(Bounds bounds, float yaw, float scale)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var result = new Bounds(rotation * bounds.center * scale, Vector3.zero);
            for (var i = 0; i < 8; i++)
            {
                var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2f - Vector3.one);
                result.Encapsulate(rotation * corner * scale);
            }

            return result;
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;

namespace AzulonTask.Feel
{
    /// <summary>
    /// Makes a copy of a model's meshes, all drawn with one material. Used for ghosts and highlight glows.
    /// Only meshes are copied: no colliders, no scripts.
    /// </summary>
    public static class MeshCopy
    {
        /// <summary>
        /// Copies every mesh under <paramref name="source"/>. The returned root sits under <paramref name="parent"/>
        /// and repeats the source's local layout, so placing the root where the source is lines the copy up exactly.
        /// </summary>
        public static GameObject Create(Transform source, Material material, Transform parent, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            var sourceScale = source.lossyScale;
            foreach (var filter in source.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || !filter.TryGetComponent<MeshRenderer>(out var sourceRenderer) || !sourceRenderer.enabled)
                    continue;

                var part = new GameObject(filter.name);
                part.transform.SetParent(root.transform, false);
                part.transform.localPosition = source.InverseTransformPoint(filter.transform.position);
                part.transform.localRotation = Quaternion.Inverse(source.rotation) * filter.transform.rotation;
                var scale = filter.transform.lossyScale;
                part.transform.localScale = new Vector3(scale.x / sourceScale.x, scale.y / sourceScale.y, scale.z / sourceScale.z);

                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                var materials = new Material[mesh.subMeshCount];
                for (var i = 0; i < materials.Length; i++)
                    materials[i] = material;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
            }

            return root;
        }
    }
}

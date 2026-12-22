using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.Packing
{
    public sealed class LineMesh
    {
        private readonly List<Vector3> _vertices = new();
        private readonly List<Vector2> _uvs = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _triangles = new();

        public void Line(Vector3 a, Vector3 b, Vector3 normal, float width, Color color)
        {
            var side = Vector3.Cross(normal, b - a).normalized * (width * 0.5f);
            var along = (b - a).normalized * (width * 0.5f);
            Quad(a - along - side, b + along - side, b + along + side, a - along + side, color);
        }

        public void Pill(float width, float height, Color color)
        {
            var end = width * 0.5f;
            var middle = Mathf.Max(0f, end - height * 0.5f);
            Slice(-end, -middle, 0f, 0.5f);
            Slice(-middle, middle, 0.5f, 0.5f);
            Slice(middle, end, 0.5f, 1f);

            void Slice(float left, float right, float u0, float u1)
            {
                var y = height * 0.5f;
                Quad(new Vector3(left, -y), new Vector3(right, -y), new Vector3(right, y), new Vector3(left, y), color, u0, u1);
            }
        }

        public void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color color, float u0 = 0f, float u1 = 1f)
        {
            var start = _vertices.Count;
            _vertices.Add(p0);
            _vertices.Add(p1);
            _vertices.Add(p2);
            _vertices.Add(p3);
            _uvs.Add(new Vector2(u0, 0f));
            _uvs.Add(new Vector2(u1, 0f));
            _uvs.Add(new Vector2(u1, 1f));
            _uvs.Add(new Vector2(u0, 1f));
            for (var i = 0; i < 4; i++)
                _colors.Add(color);
            _triangles.Add(start);
            _triangles.Add(start + 2);
            _triangles.Add(start + 1);
            _triangles.Add(start);
            _triangles.Add(start + 3);
            _triangles.Add(start + 2);
        }

        public Mesh Build(Mesh mesh)
        {
            if (mesh == null)
                mesh = new Mesh { name = "Lines" };
            mesh.Clear();
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            _vertices.Clear();
            _uvs.Clear();
            _colors.Clear();
            _triangles.Clear();
            return mesh;
        }

        public static MeshFilter CreateHost(string name, Transform parent, Material material)
        {
            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            var filter = host.AddComponent<MeshFilter>();
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return filter;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>
    /// Builds a mesh of thin flat strips (glowing lines) and filled quads. UV.y runs across a strip, so the
    /// Soft shader's Line shape gives each strip a bright core and soft edges.
    /// </summary>
    public sealed class LineMesh
    {
        private readonly List<Vector3> _vertices = new();
        private readonly List<Vector2> _uvs = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _triangles = new();

        /// <summary>A strip from <paramref name="a"/> to <paramref name="b"/> that lies in the plane with the given normal.</summary>
        public void Line(Vector3 a, Vector3 b, Vector3 normal, float width, Color color)
        {
            var side = Vector3.Cross(normal, b - a).normalized * (width * 0.5f);
            // Stretch past the ends by half a width so corners meet cleanly.
            var along = (b - a).normalized * (width * 0.5f);
            Quad(a - along - side, b + along - side, b + along + side, a - along + side, color);
        }

        /// <summary>A quad with corners in order; UV (0,0) (1,0) (1,1) (0,1).</summary>
        public void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color color)
        {
            var start = _vertices.Count;
            _vertices.Add(p0);
            _vertices.Add(p1);
            _vertices.Add(p2);
            _vertices.Add(p3);
            _uvs.Add(new Vector2(0f, 0f));
            _uvs.Add(new Vector2(1f, 0f));
            _uvs.Add(new Vector2(1f, 1f));
            _uvs.Add(new Vector2(0f, 1f));
            for (var i = 0; i < 4; i++)
                _colors.Add(color);
            _triangles.Add(start);
            _triangles.Add(start + 2);
            _triangles.Add(start + 1);
            _triangles.Add(start);
            _triangles.Add(start + 3);
            _triangles.Add(start + 2);
        }

        /// <summary>Writes the strips into <paramref name="mesh"/> (created when null) and clears the builder.</summary>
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

        /// <summary>Creates a child object that draws a mesh with one material and casts no shadows.</summary>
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

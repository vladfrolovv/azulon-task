using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>Small flat-shaded meshes made in code for greenery (tree crowns, bushes), cached per shape.</summary>
    public static class LowPolyMesh
    {
        private static Mesh _icosahedron;
        private static Mesh _cone;

        /// <summary>A flat-shaded icosahedron of radius 1.</summary>
        public static Mesh Icosahedron
        {
            get
            {
                if (_icosahedron)
                    return _icosahedron;

                var p = (1f + Mathf.Sqrt(5f)) / 2f;
                var v = new[]
                {
                    new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
                    new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
                    new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1),
                };
                for (var i = 0; i < v.Length; i++)
                    v[i] = v[i].normalized;

                int[] f =
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
                };
                _icosahedron = Flat("LowPoly Icosahedron", v, f);
                return _icosahedron;
            }
        }

        /// <summary>A flat-shaded six-sided cone, base radius 1 at y = 0, tip at y = 1.</summary>
        public static Mesh Cone
        {
            get
            {
                if (_cone)
                    return _cone;

                const int sides = 6;
                var vertices = new List<Vector3> { Vector3.up, Vector3.zero };
                for (var i = 0; i < sides; i++)
                {
                    var a = i * Mathf.PI * 2f / sides;
                    vertices.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
                }

                var faces = new List<int>();
                for (var i = 0; i < sides; i++)
                {
                    var a = 2 + i;
                    var b = 2 + (i + 1) % sides;
                    faces.AddRange(new[] { 0, b, a, 1, a, b });
                }

                _cone = Flat("LowPoly Cone", vertices.ToArray(), faces.ToArray());
                return _cone;
            }
        }

        private static Mesh Flat(string name, Vector3[] vertices, int[] faces)
        {
            var positions = new Vector3[faces.Length];
            var triangles = new int[faces.Length];
            for (var i = 0; i < faces.Length; i++)
            {
                positions[i] = vertices[faces[i]];
                triangles[i] = i;
            }

            var mesh = new Mesh { name = name, vertices = positions, triangles = triangles, hideFlags = HideFlags.DontSave };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

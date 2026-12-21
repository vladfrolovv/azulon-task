using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace AzulonTask.World
{
    /// <summary>
    /// Builds an endless low-poly street along +X out of segments, one house stop per segment. Segments far behind
    /// the van are rebuilt ahead of it with new random houses, so the street never ends and rarely repeats.
    /// The van drives in the lane at z = -<see cref="LaneOffset"/>; house stops are on the -Z side.
    /// </summary>
    public sealed class StreetGenerator : MonoBehaviour
    {
        [Header("Layout (metres)")]
        [SerializeField, Min(12f)] private float _segmentLength = 28f;
        [SerializeField] private float _roadHalfWidth = 3f;
        [SerializeField] private float _sidewalkWidth = 4f;
        [SerializeField] private float _sidewalkHeight = 0.15f;
        [SerializeField, Tooltip("Distance of the van's lane centre from the road centre.")]
        private float _laneOffset = 1.6f;
        [SerializeField, Tooltip("How far a stop's house sits back from the sidewalk, leaving a paved yard.")]
        private float _yardDepth = 3f;
        [SerializeField] private float _yardWidth = 12f;
        [SerializeField, Tooltip("Pile centre relative to the park spot: x along the street, z from the sidewalk middle.")]
        private Vector2 _pileOffset = new(-1.2f, -0.4f);
        [SerializeField, Min(0.5f)] private float _pileRadius = 1.8f;

        [Header("Recycling")]
        [SerializeField, Min(0)] private int _segmentsBehind = 3;
        [SerializeField, Min(1)] private int _segmentsAhead = 4;
        [SerializeField] private int _seed = 1234;

        [Header("Models")]
        [SerializeField] private GameObject[] _houses = Array.Empty<GameObject>();
        [SerializeField] private GameObject[] _backdrop = Array.Empty<GameObject>();
        [SerializeField] private GameObject[] _parkedCars = Array.Empty<GameObject>();
        [SerializeField, Tooltip("Yaw that turns a building model so its front faces +Z.")]
        private float _buildingFrontYaw;
        [SerializeField] private float _buildingScale = 6.5f;
        [SerializeField] private Vector2 _backdropScale = new(6f, 9f);
        [SerializeField] private float _carScale = 1.25f;

        [Header("Materials")]
        [SerializeField] private Material[] _facades = Array.Empty<Material>();
        [SerializeField] private Material _asphalt;
        [SerializeField] private Material _marking;
        [SerializeField] private Material _curb;
        [SerializeField] private Material _sidewalk;
        [SerializeField] private Material _sidewalkAlt;
        [SerializeField] private Material _yard;
        [SerializeField] private Material _ground;
        [SerializeField] private Material _hedge;
        [SerializeField] private Material _soil;
        [SerializeField] private Material _trunk;
        [SerializeField] private Material[] _leaves = Array.Empty<Material>();
        [SerializeField] private Material _lampPole;
        [SerializeField] private Material _lampGlow;

        private readonly Dictionary<int, StreetSegment> _segments = new();
        private readonly Stack<StreetSegment> _free = new();
        private Transform _groundTile;

        public float SegmentLength => _segmentLength;
        public float LaneOffset => _laneOffset;
        public float PileRadius => _pileRadius;

        /// <summary>Where the van parks at a stop (world space, on the road).</summary>
        public Vector3 ParkPosition(int stopIndex) => transform.TransformPoint(new Vector3((stopIndex + 0.5f) * _segmentLength, 0f, -_laneOffset));

        /// <summary>Where the van waits between stop <paramref name="stopIndex"/> and the next one.</summary>
        public Vector3 WaitPosition(int stopIndex) => ParkPosition(stopIndex) + transform.right * (_segmentLength * 0.5f);

        /// <summary>Builds the stop's segment if needed and returns its park spot and pile area.</summary>
        public StreetStop GetStop(int index)
        {
            var segment = Ensure(index);
            return new StreetStop(index, ParkPosition(index), segment.PileCenter, _pileRadius);
        }

        /// <summary>Keeps segments around a stop and rebuilds the rest ahead of it.</summary>
        public void KeepAround(int stopIndex)
        {
            var first = stopIndex - _segmentsBehind;
            var last = stopIndex + _segmentsAhead;
            var stale = new List<int>();
            foreach (var index in _segments.Keys)
            {
                if (index < first || index > last)
                    stale.Add(index);
            }

            foreach (var index in stale)
            {
                var segment = _segments[index];
                _segments.Remove(index);
                Clear(segment.transform);
                segment.gameObject.SetActive(false);
                _free.Push(segment);
            }

            for (var i = first; i <= last; i++)
                Ensure(i);

            PlaceGround(stopIndex);
        }

        /// <summary>Removes every built segment (used by the editor preview).</summary>
        public void ClearAll()
        {
            _segments.Clear();
            _free.Clear();
            for (var i = transform.childCount - 1; i >= 0; i--)
                DestroyObject(transform.GetChild(i).gameObject);
            _groundTile = null;
        }

        private StreetSegment Ensure(int index)
        {
            if (_segments.TryGetValue(index, out var existing))
                return existing;

            var segment = _free.Count > 0 ? _free.Pop() : new GameObject("Segment").AddComponent<StreetSegment>();
            segment.transform.SetParent(transform, false);
            segment.transform.localPosition = new Vector3(index * _segmentLength, 0f, 0f);
            segment.transform.localRotation = Quaternion.identity;
            segment.gameObject.SetActive(true);
            var pileCenter = Build(segment.transform, index);
            segment.Init(index, pileCenter);
            _segments[index] = segment;
            return segment;
        }

        private Transform Build(Transform root, int index)
        {
            var random = new Random(unchecked(_seed * 7919 + index * 104729));
            var length = _segmentLength;
            var rh = _roadHalfWidth;
            var curbOuter = rh + 0.2f;
            var walkOuter = curbOuter + _sidewalkWidth;
            var top = _sidewalkHeight;
            var mid = length * 0.5f;

            // Road, markings, curbs.
            Box(root, "Road", new Vector3(mid, -0.1f, 0f), new Vector3(length, 0.2f, rh * 2f), _asphalt, true);
            for (var x = 0.75f; x < length; x += 3f)
                Box(root, "Dash", new Vector3(x + 0.75f, 0.004f, 0f), new Vector3(1.5f, 0.01f, 0.14f), _marking, false);
            foreach (var side in new[] { -1f, 1f })
            {
                Box(root, "Edge line", new Vector3(mid, 0.004f, side * (rh - 0.3f)), new Vector3(length, 0.01f, 0.1f), _marking, false);
                Box(root, "Curb", new Vector3(mid, top * 0.5f + 0.01f, side * (rh + 0.1f)), new Vector3(length, top + 0.02f, 0.2f), _curb, true);
                for (var i = 0; i < Mathf.RoundToInt(length / 2f); i++)
                {
                    var material = (i + (side > 0 ? 1 : 0)) % 2 == 0 ? _sidewalk : _sidewalkAlt;
                    Box(root, "Sidewalk", new Vector3(i * 2f + 1f, top * 0.5f, side * (curbOuter + _sidewalkWidth * 0.5f)), new Vector3(1.97f, top, _sidewalkWidth), material, true);
                }
            }

            // The stop: a paved yard in front of the house, hedges on its sides.
            var yardFrom = mid - _yardWidth * 0.5f;
            var yardTo = mid + _yardWidth * 0.5f;
            var yardBack = walkOuter + _yardDepth;
            Box(root, "Yard", new Vector3(mid, top * 0.5f, -(walkOuter + _yardDepth * 0.5f)), new Vector3(_yardWidth, top, _yardDepth), _yard, true);
            foreach (var x in new[] { yardFrom + 0.3f, yardTo - 0.3f })
                Box(root, "Hedge", new Vector3(x, top + 0.3f, -(walkOuter + _yardDepth * 0.5f + 0.2f)), new Vector3(0.55f, 0.6f, _yardDepth - 0.4f), _hedge, false);

            PlaceBuilding(root, Pick(_houses, random), mid, -yardBack, -1f, _buildingScale, random);
            FillRow(root, 0.3f, yardFrom - 0.4f, -walkOuter, -1f, random);
            FillRow(root, yardTo + 0.4f, length - 0.3f, -walkOuter, -1f, random);
            FillRow(root, 0.3f, length - 0.3f, walkOuter, 1f, random);
            Backdrop(root, -1f, walkOuter + 14f, random);
            Backdrop(root, 1f, walkOuter + 14f, random);

            // Greenery and street furniture, kept out of the pile area.
            Tree(root, new Vector3(2.2f, top, -(walkOuter - 0.8f)), random);
            Tree(root, new Vector3(length - 2.2f, top, -(walkOuter - 0.8f)), random);
            for (var x = 3.5f + (float)random.NextDouble() * 2f; x < length - 1f; x += 6f + (float)random.NextDouble() * 3f)
                Tree(root, new Vector3(x, top, walkOuter - 0.8f), random);
            Lamp(root, new Vector3(length - 4.5f, top, -(curbOuter + 0.35f)), 1f);
            Lamp(root, new Vector3(mid - 6f, top, curbOuter + 0.35f), -1f);
            ParkCars(root, random);

            var pileCenter = new GameObject("Pile Center").transform;
            pileCenter.SetParent(root, false);
            pileCenter.localPosition = new Vector3(mid + _pileOffset.x, top, -(curbOuter + _sidewalkWidth * 0.5f) + _pileOffset.y);
            return pileCenter;
        }

        private void FillRow(Transform root, float from, float to, float facadeZ, float side, Random random)
        {
            var cursor = from + (float)random.NextDouble() * 0.6f;
            for (var guard = 0; guard < 12 && cursor < to - 2f; guard++)
            {
                var placed = false;
                foreach (var model in Shuffled(_houses, random))
                {
                    var width = Footprint(model, side, _buildingScale).size.x;
                    if (cursor + width > to)
                        continue;
                    PlaceBuilding(root, model, cursor + width * 0.5f, facadeZ, side, _buildingScale, random);
                    cursor += width + 0.3f + (float)random.NextDouble() * 1.2f;
                    placed = true;
                    break;
                }

                if (!placed)
                    break;
            }
        }

        private void Backdrop(Transform root, float side, float distance, Random random)
        {
            if (_backdrop.Length == 0)
                return;
            for (var x = (float)random.NextDouble() * 4f; x < _segmentLength; x += 5f + (float)random.NextDouble() * 6f)
            {
                var scale = Mathf.Lerp(_backdropScale.x, _backdropScale.y, (float)random.NextDouble());
                var z = side * (distance + (float)random.NextDouble() * 10f);
                PlaceBuilding(root, Pick(_backdrop, random), x, z, side, scale, random);
            }
        }

        private Bounds Footprint(GameObject model, float side, float scale) =>
            ModelFootprint.Turned(ModelFootprint.Get(model), BuildingYaw(side), scale);

        private float BuildingYaw(float side) => _buildingFrontYaw + (side > 0f ? 180f : 0f);

        /// <summary>Places a building so its front lies on <paramref name="facadeZ"/>, facing the road.</summary>
        private void PlaceBuilding(Transform root, GameObject model, float centerX, float facadeZ, float side, float scale, Random random)
        {
            if (!model)
                return;
            var bounds = Footprint(model, side, scale);
            var instance = Instantiate(model, root, false);
            instance.name = model.name;
            instance.transform.localRotation = Quaternion.Euler(0f, BuildingYaw(side), 0f);
            instance.transform.localScale = Vector3.one * scale;
            var frontZ = side < 0f ? bounds.max.z : bounds.min.z;
            instance.transform.localPosition = new Vector3(centerX - bounds.center.x, -bounds.min.y, facadeZ - frontZ);

            if (_facades.Length > 0)
            {
                var facade = Pick(_facades, random);
                foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>())
                {
                    var materials = renderer.sharedMaterials;
                    for (var i = 0; i < materials.Length; i++)
                        materials[i] = facade;
                    renderer.sharedMaterials = materials;
                }
            }
        }

        private void ParkCars(Transform root, Random random)
        {
            if (_parkedCars.Length == 0)
                return;
            for (var x = 3f; x < _segmentLength - 2f; x += 7f)
            {
                if (random.NextDouble() < 0.45)
                    continue;
                var car = Instantiate(Pick(_parkedCars, random), root, false);
                car.transform.localPosition = new Vector3(x + (float)random.NextDouble(), 0f, _roadHalfWidth - 1.15f);
                car.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                car.transform.localScale = Vector3.one * _carScale;
            }
        }

        private void Tree(Transform root, Vector3 position, Random random)
        {
            var tree = new GameObject("Tree").transform;
            tree.SetParent(root, false);
            tree.localPosition = position;
            tree.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            var size = 0.85f + (float)random.NextDouble() * 0.35f;
            Box(tree, "Soil", new Vector3(0f, 0.01f, 0f), new Vector3(0.9f, 0.03f, 0.9f), _soil, false);
            Primitive(tree, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 0.8f * size, 0f), new Vector3(0.16f, 0.8f * size, 0.16f), Quaternion.identity, _trunk);
            var leaves = Pick(_leaves, random);
            Crown(tree, new Vector3(0f, 2.1f * size, 0f), 1.05f * size, leaves, random);
            Crown(tree, new Vector3(0.35f, 2.75f * size, -0.2f), 0.7f * size, leaves, random);
        }

        private void Crown(Transform parent, Vector3 position, float radius, Material material, Random random)
        {
            var crown = new GameObject("Crown", typeof(MeshFilter), typeof(MeshRenderer));
            crown.transform.SetParent(parent, false);
            crown.transform.localPosition = position;
            crown.transform.localRotation = Quaternion.Euler((float)random.NextDouble() * 360f, (float)random.NextDouble() * 360f, 0f);
            crown.transform.localScale = new Vector3(radius, radius * 0.9f, radius);
            crown.GetComponent<MeshFilter>().sharedMesh = LowPolyMesh.Icosahedron;
            crown.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void Lamp(Transform root, Vector3 position, float armDirection)
        {
            var lamp = new GameObject("Lamp").transform;
            lamp.SetParent(root, false);
            lamp.localPosition = position;
            Primitive(lamp, PrimitiveType.Cylinder, "Pole", new Vector3(0f, 1.9f, 0f), new Vector3(0.1f, 1.9f, 0.1f), Quaternion.identity, _lampPole);
            Box(lamp, "Arm", new Vector3(0f, 3.75f, armDirection * 0.4f), new Vector3(0.07f, 0.07f, 0.85f), _lampPole, false);
            Box(lamp, "Head", new Vector3(0f, 3.7f, armDirection * 0.8f), new Vector3(0.28f, 0.12f, 0.5f), _lampPole, false);
            Box(lamp, "Glow", new Vector3(0f, 3.635f, armDirection * 0.8f), new Vector3(0.2f, 0.02f, 0.4f), _lampGlow, false);
        }

        private void PlaceGround(int stopIndex)
        {
            if (!_groundTile)
            {
                _groundTile = Box(transform, "Ground", Vector3.zero, new Vector3(600f, 0.2f, 600f), _ground, true).transform;
            }

            _groundTile.localPosition = new Vector3((stopIndex + 0.5f) * _segmentLength, -0.13f, 0f);
        }

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool collider) =>
            Primitive(parent, PrimitiveType.Cube, name, position, size, Quaternion.identity, material, collider);

        private static GameObject Primitive(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Quaternion rotation, Material material, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!collider)
                DestroyObject(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            if (material)
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static void Clear(Transform root)
        {
            for (var i = root.childCount - 1; i >= 0; i--)
                DestroyObject(root.GetChild(i).gameObject);
        }

        private static void DestroyObject(UnityEngine.Object target)
        {
            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }

        private static T Pick<T>(IReadOnlyList<T> items, Random random) => items.Count == 0 ? default : items[random.Next(items.Count)];

        private static IEnumerable<T> Shuffled<T>(IReadOnlyList<T> items, Random random)
        {
            var copy = new List<T>(items);
            for (var i = copy.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (copy[i], copy[j]) = (copy[j], copy[i]);
            }

            return copy;
        }
    }
}

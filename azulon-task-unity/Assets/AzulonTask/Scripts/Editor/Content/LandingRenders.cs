using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using AzulonTask.Cargo;
using AzulonTask.Items;
using AzulonTask.Progress;
using AzulonTask.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace AzulonTask.Editor.Content
{
    /// <summary>
    /// Renders the transparent pictures of the landing page: every item, the van at each level, a packed van and the
    /// "how an item is made" steps. Uses the game's own sun, ambient light and grading (World.prefab).
    /// Batch: -executeMethod AzulonTask.Editor.Content.LandingRenders.Render -landingOut folder [-landingOnly items,van,packed,schema].
    /// Each picture is drawn on black and on white at 4x size; the difference is an exact alpha, glass included, so edges have no halo.
    /// </summary>
    public static class LandingRenders
    {
        private const string WorldPrefab = "Assets/AzulonTask/Prefabs/World/World.prefab";
        private const string VanPrefab = "Assets/AzulonTask/Prefabs/World/Van.prefab";
        private const string GradingProfile = "Assets/AzulonTask/Art/Rendering/WorldVolumeProfile.asset";
        private const string SchemaItem = "sofa-corner";
        private const int Supersample = 4;
        private const int ItemPixels = 512;
        private const int PackedLevel = 2;

        /// <summary>Lifts the picture so sunlit white comes out near white; the tone mapping stops well short of it.</summary>
        private static readonly Vector3 Lift = new(1.06f, 1.075f, 1.24f);

        private static readonly Quaternion ItemView = Quaternion.Euler(24f, 32f, 0f);
        private static readonly Quaternion VanView = Quaternion.Euler(16f, 232f, 0f);
        private static readonly Quaternion PackedView = Quaternion.Euler(30f, 52f, 0f);

        /// <summary>A high roof van loaded in this order: item, column x, column z, turned. Turned items face the camera side; the load steps down towards it.</summary>
        private static readonly (string id, int x, int z, bool rotated)[] PackedLoad =
        {
            ("washer", 2, 4, true), ("bookcase", 2, 2, true), ("arcade-machine", 1, 1, true), ("fridge-large", 2, 0, true),
            ("tv-cabinet", 1, 3, true), ("side-table", 1, 2, true), ("shopping-cart", 1, 0, true),
            ("pinball", 0, 3, false), ("sofa", 0, 1, true), ("flower-display", 0, 0, true),
            ("gacha-machine", 2, 4, true), ("lounge-chair", 1, 4, true), ("tv-vintage", 1, 3, true), ("microwave", 1, 2, true),
            ("tv-flat", 2, 2, true), ("teddy-bear", 2, 1, true), ("potted-plant", 2, 0, false), ("cardboard-box", 1, 0, true),
            ("radio", 0, 2, true),
        };

        private static Camera _camera;
        private static Light _sun;
        private static SerializedObject _pipeline;

        [MenuItem("Azulon Task/Content/Render Landing Pictures")]
        public static void Render()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var output = Argument("-landingOut") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Landing"));
            var only = Argument("-landingOnly")?.Split(',');
            bool Wanted(string part) => only == null || only.Contains(part);

            ShaderUtil.allowAsyncCompilation = false;
            var previousPipeline = QualitySettings.renderPipeline;
            var screenEffects = AssetDatabase.LoadAllAssetsAtPath(GradingProfile).Where(effect => effect.name is "Bloom" or "Vignette").ToArray();
            try
            {
                SetUpStage(screenEffects);
                var items = CatalogueCollector.FindAllItems();
                items.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
                if (Wanted("items"))
                    RenderItems(items, Path.Combine(output, "items"));
                if (Wanted("schema"))
                    RenderSchema(items.Find(item => item.Id == SchemaItem), Path.Combine(output, "schema"));
                if (Wanted("van"))
                    RenderVanLevels(Path.Combine(output, "van"));
                if (Wanted("packed"))
                    RenderPackedVan(items, Path.Combine(output, "van"));
                Debug.Log($"[Content] Landing pictures saved to {output}");
            }
            finally
            {
                foreach (var effect in screenEffects)
                    SetActive(effect, true);
                QualitySettings.renderPipeline = previousPipeline;
            }
        }

        /// <summary>The game's light, sky and grading with nothing in front of the camera. Screen effects that would leak into the alpha are off.</summary>
        private static void SetUpStage(Object[] screenEffects)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var world = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WorldPrefab));
            _camera = world.GetComponentInChildren<Camera>();
            _camera.transform.SetParent(null);
            _sun = world.GetComponentInChildren<Light>();
            foreach (var part in world.transform.Cast<Transform>().ToArray())
            {
                if (part.name is not ("Sun" or "Atmosphere" or "Post Processing"))
                    Object.DestroyImmediate(part.gameObject);
            }

            // On the street everything is tinted by one another; items shown alone need slightly cleaner whites to read the same.
            RenderSettings.fog = false;
            RenderSettings.ambientSkyColor = new Color(0.54f, 0.56f, 0.64f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.51f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.32f, 0.28f);
            _sun.color = Color.Lerp(_sun.color, Color.white, 0.25f);
            _sun.intensity = 1.5f;
            foreach (var effect in screenEffects)
                SetActive(effect, false);

            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.fieldOfView = 16f;
            var cameraData = new SerializedObject(_camera.GetComponent("UniversalAdditionalCameraData"));
            cameraData.FindProperty("m_Antialiasing").intValue = 0;
            cameraData.FindProperty("m_Dithering").boolValue = true;
            cameraData.ApplyModifiedPropertiesWithoutUndo();

            // A copy of the pipeline asset with one sharp shadow map that hugs the subject.
            var pipeline = Object.Instantiate(QualitySettings.renderPipeline ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline);
            _pipeline = new SerializedObject(pipeline);
            _pipeline.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
            _pipeline.FindProperty("m_ShadowCascadeCount").intValue = 1;
            // Full colour precision: the game's cheaper settings show pink and green bands on big flat faces.
            _pipeline.FindProperty("m_ColorGradingMode").intValue = 1;
            _pipeline.FindProperty("m_HDRColorBufferPrecision").intValue = 1;
            _pipeline.FindProperty("m_ColorGradingLutSize").intValue = 65;
            _pipeline.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue = RendererWithFineOcclusion();
            _pipeline.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.renderPipeline = pipeline;
        }

        /// <summary>A copy of the renderer whose ambient occlusion takes more samples: flat faces show rings without them.</summary>
        private static Object RendererWithFineOcclusion()
        {
            var renderer = Object.Instantiate(_pipeline.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue);
            var data = new SerializedObject(renderer);
            var feature = data.FindProperty("m_RendererFeatures").GetArrayElementAtIndex(0);
            feature.objectReferenceValue = Object.Instantiate(feature.objectReferenceValue);
            data.ApplyModifiedPropertiesWithoutUndo();
            var occlusion = new SerializedObject(feature.objectReferenceValue);
            occlusion.FindProperty("m_Settings.AOMethod").intValue = 1;
            occlusion.FindProperty("m_Settings.Samples").intValue = 0;
            occlusion.FindProperty("m_Settings.Radius").floatValue = 0.25f;
            occlusion.ApplyModifiedPropertiesWithoutUndo();
            return renderer;
        }

        // ---------------------------------------------------------------- pictures

        [Serializable]
        private sealed class ItemSheet
        {
            public List<ItemEntry> items = new();
        }

        [Serializable]
        private sealed class ItemEntry
        {
            public string id;
            public string name;
            public int rarity;
            public int value;
            public int[] size;
            public string[] rules;
            public double width;
            public double height;
            public double depth;
            public double frame;
            public double[] box;
        }

        private static void RenderItems(List<ItemDefinition> items, string folder)
        {
            var sheet = new ItemSheet();
            AimSun(ItemView, -12f);
            foreach (var item in items)
            {
                var instance = Object.Instantiate(item.Prefab);
                var bounds = Fit(instance, ItemView, ItemPixels, ItemPixels, 0.94f);
                var box = Shoot(ItemPixels, ItemPixels, Path.Combine(folder, item.Id));
                sheet.items.Add(new ItemEntry
                {
                    id = item.Id, name = item.DisplayName, rarity = (int)item.Rarity, value = item.Value,
                    size = new[] { item.Size.x, item.Size.y, item.Size.z },
                    rules = item.Rules.Select(rule => rule.DisplayName).ToArray(),
                    width = Round(bounds.size.x), height = Round(bounds.size.y), depth = Round(bounds.size.z),
                    frame = Round(FrameHeightAt(bounds.center)), box = box,
                });
                Object.DestroyImmediate(instance);
            }

            File.WriteAllText(Path.Combine(folder, "items.json"), JsonUtility.ToJson(sheet, true));
        }

        /// <summary>Three steps with one camera: the bare model, the model in its cells, the finished item.</summary>
        private static void RenderSchema(ItemDefinition item, string folder)
        {
            const int pixels = 768;
            AimSun(ItemView, -12f);
            var instance = Object.Instantiate(item.Prefab);
            var cells = CreateCellBox(item.Size);
            Fit(cells, ItemView, pixels, pixels, 0.96f);
            Shoot(pixels, pixels, Path.Combine(folder, "cells"));
            cells.SetActive(false);
            Shoot(pixels, pixels, Path.Combine(folder, "ready"));

            var clay = Lit(new Color(0.82f, 0.83f, 0.87f));
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterials = Enumerable.Repeat(clay, renderer.sharedMaterials.Length).ToArray();
            AddFoldLines(instance);
            Shoot(pixels, pixels, Path.Combine(folder, "model"));
            Object.DestroyImmediate(instance);
            Object.DestroyImmediate(cells);
        }

        private static void RenderVanLevels(string folder)
        {
            const int width = 1200;
            const int height = 800;
            var van = CreateVan();
            var levels = FindTrack().Levels;
            AimSun(VanView, 22f);
            SetLevel(van, levels[^1].Size, 0f);
            Fit(van.gameObject, VanView, width, height, 0.96f);
            for (var i = 0; i < levels.Count; i++)
            {
                SetLevel(van, levels[i].Size, 0f);
                Shoot(width, height, Path.Combine(folder, $"van-{i + 1}"));
            }

            Object.DestroyImmediate(van.gameObject);
        }

        private static void RenderPackedVan(List<ItemDefinition> items, string folder)
        {
            const int width = 1800;
            const int height = 1150;
            var van = CreateVan();
            var size = FindTrack().Levels[PackedLevel].Size;
            SetLevel(van, size, 0f);
            // A cutaway: without the roof, the tailgate, the near wall and its rear post all tiers of the load show.
            foreach (var part in van.CargoBox.GetComponentsInChildren<Renderer>())
                part.gameObject.SetActive(part.name is not ("Lid" or "Lid Lining" or "Tailgate" or "Wall Left" or "Stripe Left" or "Post 2"));

            var cargo = new CargoGrid(size);
            foreach (var (id, x, z, rotated) in PackedLoad)
            {
                var placement = cargo.Evaluate(items.Find(item => item.Id == id), new Vector2Int(x, z), rotated);
                if (!placement.IsValid)
                    throw new InvalidOperationException($"{id} at {x},{z}: {placement.Reason}");
                var pose = van.CargoBay.ItemPose(cargo.Place(placement));
                Settle(Object.Instantiate(placement.Item.Prefab, pose.position, pose.rotation, van.transform), placement);
            }

            foreach (var placed in cargo.Items)
            {
                foreach (var rule in placed.Definition.Rules)
                {
                    if (rule.Evaluate(cargo, placed).Multiplier < 1f)
                        Debug.LogError($"[Content] {placed} loses pay: {rule.DisplayName}");
                }
            }

            Debug.Log($"[Content] Packed van: {cargo.Items.Count} items, {cargo.UsedCells}/{cargo.TotalCells} cells");
            AimSun(PackedView, -14f, 52f);
            Fit(van.gameObject, PackedView, width, height, 0.97f);
            Shoot(width, height, Path.Combine(folder, "van-packed"));
            Object.DestroyImmediate(van.gameObject);
        }

        /// <summary>
        /// Models are a little smaller than their cells, so in a still picture a stacked item seems to float.
        /// Lowers it straight down until its mesh touches the meshes below. The load itself stays as the grid placed it.
        /// </summary>
        private static void Settle(GameObject item, PlacementResult placement)
        {
            const int steps = 40;
            foreach (var old in item.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(old);
            var meshes = item.GetComponentsInChildren<MeshFilter>().Select(filter => filter.gameObject.AddComponent<MeshCollider>()).ToArray();
            Physics.SyncTransforms();
            if (placement.Origin.y == 0)
                return;

            var bounds = meshes[0].bounds;
            foreach (var mesh in meshes)
                bounds.Encapsulate(mesh.bounds);
            var drop = float.MaxValue;
            for (var i = 0; i < steps * steps; i++)
            {
                var x = Mathf.Lerp(bounds.min.x, bounds.max.x, (i % steps + 0.5f) / steps);
                var z = Mathf.Lerp(bounds.min.z, bounds.max.z, (i / steps + 0.5f) / steps);
                var up = new Ray(new Vector3(x, bounds.min.y - 0.01f, z), Vector3.up);
                var underside = float.MaxValue;
                foreach (var mesh in meshes)
                {
                    if (mesh.Raycast(up, out var hit, 2f))
                        underside = Mathf.Min(underside, hit.point.y);
                }

                if (underside == float.MaxValue)
                    continue;
                foreach (var hit in Physics.RaycastAll(new Vector3(x, underside, z), Vector3.down, 2f))
                {
                    if (!meshes.Contains(hit.collider))
                        drop = Mathf.Min(drop, hit.distance);
                }
            }

            if (drop == float.MaxValue)
                throw new InvalidOperationException($"{placement.Item.Id} has nothing under it");
            item.transform.position += Vector3.down * drop;
            Physics.SyncTransforms();
            Debug.Log($"[Content] {placement.Item.Id} settled by {drop:0.000}");
        }

        // ---------------------------------------------------------------- subjects

        private static DeliveryVan CreateVan()
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(VanPrefab)).GetComponent<DeliveryVan>();
            foreach (var particles in van.GetComponentsInChildren<ParticleSystem>())
                particles.gameObject.SetActive(false);
            return van;
        }

        private static void SetLevel(DeliveryVan van, Vector3Int cells, float openness)
        {
            van.CargoBox.SetCells(cells, CargoBay.DefaultCellSize);
            van.CargoBox.SetOpenness(openness);
            // Rear posts reach down to the flatbed; on longer boxes there is no bed below, so they end with the box.
            foreach (var post in van.CargoBox.GetComponentsInChildren<Transform>().Where(part => part.name is "Post 2" or "Post 3"))
            {
                const float underside = -0.11f;
                var top = post.localPosition.y + post.localScale.y * 0.5f;
                post.localPosition = new Vector3(post.localPosition.x, (top + underside) * 0.5f, post.localPosition.z);
                post.localScale = new Vector3(post.localScale.x, top - underside, post.localScale.z);
            }
        }

        private static VanUpgradeTrack FindTrack() =>
            AssetDatabase.LoadAssetAtPath<VanUpgradeTrack>(ContentPaths.Settings + "/VanUpgradeTrack.asset");

        /// <summary>See-through cells with solid edges around an item of the given size.</summary>
        private static GameObject CreateCellBox(Vector3Int size)
        {
            const float cell = CargoBay.DefaultCellSize;
            const float bar = 0.008f;
            var root = new GameObject("Cells");
            var glass = Transparent(new Color(0.35f, 0.72f, 0.95f, 0.1f));
            var edge = Transparent(new Color(0.16f, 0.55f, 0.85f, 0.95f));
            var extent = (Vector3)size * cell;
            for (var axis = 0; axis < 3; axis++)
            {
                var u = (axis + 1) % 3;
                var v = (axis + 2) % 3;
                for (var i = 0; i <= size[u]; i++)
                for (var j = 0; j <= size[v]; j++)
                {
                    // Only lines on the outside of the box; lines inside would cut through the item.
                    if (i > 0 && i < size[u] && j > 0 && j < size[v])
                        continue;
                    var centre = extent * 0.5f;
                    centre[u] = i * cell;
                    centre[v] = j * cell;
                    var scale = Vector3.one * bar;
                    scale[axis] = extent[axis] + bar;
                    AddCube(root.transform, centre, scale, edge);
                }
            }

            AddCube(root.transform, extent * 0.5f, extent, glass);
            return root;
        }

        /// <summary>Draws thin dark lines along the folds of every mesh, so the clay model reads as geometry.</summary>
        private static void AddFoldLines(GameObject model)
        {
            var ink = Transparent(new Color(0.24f, 0.27f, 0.36f, 0.9f));
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var vertices = filter.sharedMesh.vertices.Select(filter.transform.TransformPoint).ToArray();
                var triangles = filter.sharedMesh.triangles;
                var edges = new Dictionary<(Vector3Int, Vector3Int), (Vector3 a, Vector3 b, Vector3 normal, bool fold)>();
                for (var i = 0; i < triangles.Length; i++)
                {
                    var first = i - i % 3;
                    Vector3 Corner(int n) => vertices[triangles[first + n % 3]];
                    var normal = Vector3.Cross(Corner(1) - Corner(0), Corner(2) - Corner(0)).normalized;
                    var (a, b) = (Corner(i % 3), Corner(i % 3 + 1));
                    var (keyA, keyB) = (Vector3Int.RoundToInt(a * 5000f), Vector3Int.RoundToInt(b * 5000f));
                    // The neighbour triangle walks the shared edge the other way.
                    if (edges.TryGetValue((keyB, keyA), out var other))
                        edges[(keyB, keyA)] = (a, b, normal, Vector3.Angle(other.normal, normal) > 25f);
                    else
                        edges[(keyA, keyB)] = (a, b, normal, true);
                }

                foreach (var (a, b, _, fold) in edges.Values)
                {
                    if (!fold || (b - a).sqrMagnitude < 1e-6f)
                        continue;
                    var line = AddCube(model.transform, Vector3.zero, new Vector3(0.0035f, 0.0035f, Vector3.Distance(a, b)), ink);
                    line.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(b - a));
                }
            }
        }

        private static Transform AddCube(Transform parent, Vector3 centre, Vector3 scale, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = centre;
            cube.transform.localScale = scale;
            var renderer = cube.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return cube.transform;
        }

        private static Material Lit(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.1f);
            return material;
        }

        private static Material Transparent(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        // ---------------------------------------------------------------- camera

        /// <summary>Turns the sun relative to the camera, so three visible sides get three different tones.</summary>
        private static void AimSun(Quaternion view, float turn, float elevation = 55f) =>
            _sun.transform.rotation = Quaternion.Euler(elevation, view.eulerAngles.y + turn, 0f);

        /// <summary>Moves the camera along the view until the subject is centred and fills the frame.</summary>
        private static Bounds Fit(GameObject subject, Quaternion view, int width, int height, float fill)
        {
            var points = new List<Vector3>();
            foreach (var filter in subject.GetComponentsInChildren<MeshFilter>())
            {
                foreach (var vertex in filter.sharedMesh.vertices)
                    points.Add(filter.transform.TransformPoint(vertex));
            }

            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (var point in points)
                bounds.Encapsulate(point);
            var target = bounds.center;
            var distance = bounds.size.magnitude * 4f;
            var camera = _camera.transform;
            _camera.aspect = (float)width / height;
            camera.rotation = view;
            for (var step = 0; step < 16; step++)
            {
                camera.position = target - camera.forward * distance;
                var min = Vector2.one * float.MaxValue;
                var max = Vector2.one * float.MinValue;
                foreach (var point in points)
                {
                    Vector2 seen = _camera.WorldToViewportPoint(point);
                    min = Vector2.Min(min, seen);
                    max = Vector2.Max(max, seen);
                }

                var off = (min + max) * 0.5f - Vector2.one * 0.5f;
                var frame = FrameHeightAt(target);
                target += camera.right * (off.x * frame * _camera.aspect) + camera.up * (off.y * frame);
                distance *= Mathf.Max(max.x - min.x, max.y - min.y) / fill;
            }

            camera.position = target - camera.forward * distance;
            var radius = bounds.extents.magnitude;
            _camera.nearClipPlane = Mathf.Max(0.05f, distance - radius * 2f);
            _camera.farClipPlane = distance + radius * 2f;
            _pipeline.FindProperty("m_ShadowDistance").floatValue = distance + radius * 1.5f;
            _pipeline.ApplyModifiedPropertiesWithoutUndo();
            return bounds;
        }

        /// <summary>How many world units the picture's height covers at a point.</summary>
        private static float FrameHeightAt(Vector3 point)
        {
            var depth = Vector3.Dot(point - _camera.transform.position, _camera.transform.forward);
            return 2f * depth * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        }

        /// <summary>Renders the frame with an exact alpha and saves it. Returns the visible box as fractions: left, top, width, height.</summary>
        private static double[] Shoot(int width, int height, string path)
        {
            var black = Capture(Color.black, width, height);
            var white = Capture(Color.white, width, height);

            // Both backgrounds went through the grading, so read them from the empty corner.
            var dark = ToVector(black[0]);
            var range = ToVector(white[0]) - dark;
            var pixels = new Color[width * height];
            const float samples = Supersample * Supersample;
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var sum = Vector3.zero;
                var alpha = 0f;
                for (var sy = 0; sy < Supersample; sy++)
                for (var sx = 0; sx < Supersample; sx++)
                {
                    var i = (y * Supersample + sy) * width * Supersample + x * Supersample + sx;
                    var onBlack = black[i];
                    var lost = white[i].g - onBlack.g;
                    if (lost >= range.y - 2f)
                        continue;
                    var a = lost <= 2 ? 1f : 1f - lost / range.y; // Dithering moves a colour by a step or two.
                    alpha += a;
                    sum.x += onBlack.r - dark.x * (1f - a);
                    sum.y += onBlack.g - dark.y * (1f - a);
                    sum.z += onBlack.b - dark.z * (1f - a);
                }

                if (alpha > 0.02f)
                    pixels[y * width + x] = new Color(sum.x * Lift.x / alpha / 255f, sum.y * Lift.y / alpha / 255f, sum.z * Lift.z / alpha / 255f, alpha / samples);
            }

            var box = VisibleBox(pixels, width, height);
            SpreadEdgeColour(pixels, width, height);
            Save(pixels, width, height, path);
            return box;
        }

        private static Vector3 ToVector(Color32 color) => new(color.r, color.g, color.b);

        private static Color32[] Capture(Color background, int width, int height)
        {
            width *= Supersample;
            height *= Supersample;
            _camera.backgroundColor = background;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _camera.targetTexture = target;
            _camera.Render(); // The first frame after a change can come out with old lighting.
            _camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = null;
            _camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            var pixels = image.GetPixels32();
            Object.DestroyImmediate(image);
            return pixels;
        }

        private static double[] VisibleBox(Color[] pixels, int width, int height)
        {
            int left = width, right = 0, bottom = height, top = 0;
            for (var i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a < 0.1f)
                    continue;
                left = Mathf.Min(left, i % width);
                right = Mathf.Max(right, i % width + 1);
                bottom = Mathf.Min(bottom, i / width);
                top = Mathf.Max(top, i / width + 1);
            }

            if (left == 0 || bottom == 0 || right == width || top == height)
                Debug.LogError("[Content] The subject touches the edge of the picture");
            return new[] { Round((float)left / width), Round(1f - (float)top / height), Round((float)(right - left) / width), Round((float)(top - bottom) / height) };
        }

        /// <summary>Gives the clear pixels around the subject its edge colour, so lossy compression has no dark rim to smear inwards.</summary>
        private static void SpreadEdgeColour(Color[] pixels, int width, int height)
        {
            var known = pixels.Select(pixel => pixel.a > 0f).ToArray();
            for (var step = 0; step < 16; step++)
            {
                var before = (bool[])known.Clone();
                for (var i = 0; i < pixels.Length; i++)
                {
                    if (before[i])
                        continue;
                    var sum = Color.clear;
                    var count = 0;
                    for (var n = 0; n < 9; n++)
                    {
                        var x = i % width + n % 3 - 1;
                        var y = i / width + n / 3 - 1;
                        if (x < 0 || y < 0 || x >= width || y >= height || !before[y * width + x])
                            continue;
                        sum += pixels[y * width + x];
                        count++;
                    }

                    if (count == 0)
                        continue;
                    sum /= count;
                    sum.a = 0f;
                    pixels[i] = sum;
                    known[i] = true;
                }
            }
        }

        private static void Save(Color[] pixels, int width, int height, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            image.SetPixels(pixels);
            File.WriteAllBytes(path + ".png", image.EncodeToPNG());
            Object.DestroyImmediate(image);

            var cwebp = Argument("-cwebp") ?? "/opt/homebrew/bin/cwebp";
            if (!File.Exists(cwebp))
                return;
            using var process = Process.Start(new ProcessStartInfo(cwebp, $"-quiet -q 90 -alpha_q 100 -m 4 -sharp_yuv -exact \"{path}.png\" -o \"{path}.webp\"") { UseShellExecute = false });
            process!.WaitForExit();
            if (process.ExitCode == 0)
                File.Delete(path + ".png");
        }

        // ---------------------------------------------------------------- helpers

        private static double Round(double value) => Math.Round(value, 3);

        private static void SetActive(Object effect, bool active)
        {
            var data = new SerializedObject(effect);
            data.FindProperty("active").boolValue = active;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, name);
            return index >= 0 && index < args.Length - 1 ? args[index + 1] : null;
        }
    }
}

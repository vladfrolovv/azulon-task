using System;
using System.Collections.Generic;
using System.IO;
using AzulonTask.Items;
using AzulonTask.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AzulonTask.Editor.Content
{
    /// <summary>
    /// Renders every item prefab side by side on a cell-grid floor next to the delivery van, plus a fully packed starter van,
    /// and saves PNGs. Used to check scale, pivots and sizes by eye. Opens a new empty scene.
    /// </summary>
    public static class ItemLineupRenderer
    {
        private const string VanModel = "Assets/AzulonTask/Art/Kenney/Vehicles/delivery-flat.fbx";
        private const float RowWidth = 9f;
        private const int Width = 1600;
        private const int Height = 900;

        [MenuItem("Azulon Task/Content/Render Item Lineup")]
        public static void Render()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            ShaderUtil.allowAsyncCompilation = false;
            var dir = ShotsDirectory();
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetUpLighting();
            CreateFloor();

            var items = CatalogueCollector.FindAllItems();
            items.Sort((a, b) => b.CellCount != a.CellCount ? b.CellCount.CompareTo(a.CellCount) : string.CompareOrdinal(a.Id, b.Id));
            var lineupBounds = PlaceLineup(items);

            var van = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(VanModel));
            van.transform.position = new Vector3(-2.5f, 0f, 2f);
            PackVan(van, items);

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.62f, 0.78f, 0.92f);
            camera.fieldOfView = 45f;

            // The first frame after scene setup comes out flat (lighting not ready yet), so render one throw-away frame.
            var centre = lineupBounds.center + new Vector3(-1.5f, 0f, 0f);
            Shoot(camera, centre + new Vector3(0f, 6f, -7f), centre, null, "warm-up");
            Shoot(camera, centre + new Vector3(0f, 7.5f, -8f), centre + new Vector3(0f, 0f, -0.4f), dir, "lineup-overview");
            Shoot(camera, new Vector3(1.5f, 3.2f, -3.5f), new Vector3(1.5f, 0.4f, 0.8f), dir, "lineup-front-left");
            Shoot(camera, new Vector3(6f, 3.2f, -3.5f), new Vector3(6f, 0.4f, 0.8f), dir, "lineup-front-right");
            Shoot(camera, new Vector3(4f, 3.2f, 7.5f), new Vector3(4f, 0.4f, 3f), dir, "lineup-back");
            Shoot(camera, van.transform.position + new Vector3(2.6f, 2.6f, -3.4f), van.transform.position + new Vector3(0f, 0.8f, -0.5f), dir, "van-packed");
            Shoot(camera, van.transform.position + new Vector3(-4.2f, 1.6f, -0.2f), van.transform.position + new Vector3(0f, 0.8f, -0.2f), dir, "van-packed-side");

            ShootCloseUp(camera, items, dir);

            camera.orthographic = true;
            camera.orthographicSize = 4.5f;
            Shoot(camera, centre + new Vector3(0f, 12f, 0f), centre, dir, "lineup-top", Quaternion.Euler(90f, 0f, 0f));
            Debug.Log($"[Content] Lineup shots saved to {dir}");
        }

        /// <summary>Glass, screens and mixed materials up close, away from the lineup.</summary>
        private static void ShootCloseUp(Camera camera, List<ItemDefinition> items, string dir)
        {
            string[] ids = { "gacha-machine", "claw-machine", "pinball", "arcade-machine", "washer", "side-table", "toilet", "flower-display" };
            const float row = -9f;
            var x = 0f;
            foreach (var id in ids)
            {
                var item = items.Find(candidate => candidate.Id == id);
                if (item == null)
                    continue;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(item.Prefab);
                instance.transform.position = new Vector3(x, 0f, row);
                x += item.Size.x * CargoBay.DefaultCellSize + 0.3f;
            }

            var middle = new Vector3(x * 0.5f, 0.45f, row + 0.4f);
            Shoot(camera, middle + new Vector3(0f, 2f, -4.6f), middle, dir, "items-close-up");
        }

        private static string ShotsDirectory()
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-shotsDir")
                    return args[i + 1];
            }

            // Temp/ is wiped when Unity quits, so keep shots in the git-ignored Logs/ folder.
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Shots"));
        }

        private static Bounds PlaceLineup(List<ItemDefinition> items)
        {
            var cell = CargoBay.DefaultCellSize;
            var x = 0f;
            var z = 0f;
            var rowDepth = 0f;
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var item in items)
            {
                var size = (Vector3)item.Size * cell;
                if (x > 0f && x + size.x > RowWidth)
                {
                    x = 0f;
                    z += rowDepth + cell * 2f;
                    rowDepth = 0f;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(item.Prefab);
                instance.transform.position = new Vector3(x, 0f, z);
                AddFootprintMarker(instance.transform, size);
                AddLabel(instance.transform, item, size);
                bounds.Encapsulate(new Bounds(instance.transform.position + size * 0.5f, size));

                x += size.x + cell;
                rowDepth = Mathf.Max(rowDepth, size.z);
            }

            return bounds;
        }

        /// <summary>Packs a full starter van (3x2x4 cells) through <see cref="CargoBay.ItemPose(Vector3Int, Vector3Int, bool)"/>, one item turned.</summary>
        private static void PackVan(GameObject van, List<ItemDefinition> items)
        {
            var bay = new GameObject("CargoBay").AddComponent<CargoBay>();
            bay.transform.position = van.transform.position + new Vector3(-0.75f, BedHeight(van), -1.65f);

            var load = new (string id, int x, int y, int z, bool rotated)[]
            {
                ("bed-double", 0, 0, 0, false), ("fridge", 2, 0, 0, false), ("washer", 2, 0, 1, false), ("teddy-bear", 2, 1, 1, false),
                ("arcade-machine", 2, 0, 2, false), ("bed-single", 0, 0, 3, true), ("tv-flat", 0, 1, 3, false),
                ("side-table", 0, 1, 0, false), ("radio", 1, 1, 0, false), ("microwave", 0, 1, 1, false),
                ("potted-plant", 1, 1, 1, false), ("cardboard-box", 0, 1, 2, false), ("chair", 1, 1, 2, false),
            };

            foreach (var (id, x, y, z, rotated) in load)
            {
                var item = items.Find(candidate => candidate.Id == id);
                if (item == null)
                    continue;

                var size = rotated ? new Vector3Int(item.Size.z, item.Size.y, item.Size.x) : item.Size;
                var pose = bay.ItemPose(new Vector3Int(x, y, z), size, rotated);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(item.Prefab);
                instance.transform.SetPositionAndRotation(pose.position, pose.rotation);
            }
        }

        /// <summary>Height of the van's flat bed, found by a ray cast down onto its meshes.</summary>
        private static float BedHeight(GameObject van)
        {
            var colliders = new List<MeshCollider>();
            foreach (var filter in van.GetComponentsInChildren<MeshFilter>())
            {
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                colliders.Add(collider);
            }

            Physics.SyncTransforms();
            var origin = van.transform.position + new Vector3(0f, 5f, -0.9f);
            var height = Physics.Raycast(origin, Vector3.down, out var hit, 10f) ? hit.point.y - van.transform.position.y : 0.5f;
            foreach (var collider in colliders)
                Object.DestroyImmediate(collider);
            Debug.Log($"[Content] delivery-flat bed height: {height:F3}");
            return height;
        }

        private static void SetUpLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.65f);
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void CreateFloor()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Cell Grid Floor";
            floor.transform.position = new Vector3(2f, 0f, 3f);
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var texture = GridTexture();
            material.SetTexture("_BaseMap", texture);
            material.SetTextureScale("_BaseMap", Vector2.one * (30f / CargoBay.DefaultCellSize));
            material.SetTextureOffset("_BaseMap", Vector2.zero);
            material.SetFloat("_Smoothness", 0.1f);
            floor.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Texture2D GridTexture()
        {
            const int size = 64;
            var texture = new Texture2D(size, size) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
            var fill = new Color(0.86f, 0.87f, 0.84f);
            var line = new Color(0.55f, 0.57f, 0.55f);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                    texture.SetPixel(x, y, x < 2 || y < 2 ? line : fill);
            }

            texture.Apply();
            return texture;
        }

        /// <summary>A thin tinted slab on the floor showing the item's footprint.</summary>
        private static void AddFootprintMarker(Transform parent, Vector3 size)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "Footprint";
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.transform.SetParent(parent, false);
            marker.transform.localPosition = new Vector3(size.x * 0.5f, 0.005f, size.z * 0.5f);
            marker.transform.localScale = new Vector3(size.x - 0.03f, 0.01f, size.z - 0.03f);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", new Color(0.35f, 0.75f, 0.45f));
            marker.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void AddLabel(Transform parent, ItemDefinition item, Vector3 size)
        {
            var label = new GameObject("Label").AddComponent<TextMesh>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = new Vector3(size.x * 0.5f, 0.01f, -0.08f);
            label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            label.text = $"{item.Id}\n{item.Size.x}x{item.Size.y}x{item.Size.z}";
            label.anchor = TextAnchor.UpperCenter;
            label.alignment = TextAlignment.Center;
            label.characterSize = item.Size.x > 1 ? 0.035f : 0.024f;
            label.fontSize = 48;
            label.color = Color.black;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
        }

        private static void Shoot(Camera camera, Vector3 position, Vector3 target, string dir, string name, Quaternion? rotation = null)
        {
            camera.transform.position = position;
            camera.transform.rotation = rotation ?? Quaternion.LookRotation(target - position);

            var rt = new RenderTexture(Width, Height, 24) { antiAliasing = 4 };
            camera.targetTexture = rt;
            camera.Render();

            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;

            if (dir != null)
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), image.EncodeToPNG());
            camera.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(image);
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using AzulonTask.App;
using AzulonTask.Economy;
using AzulonTask.Items;
using AzulonTask.Items.Rules;
using AzulonTask.Packing;
using AzulonTask.Progress;
using AzulonTask.Session;
using AzulonTask.UI;
using AzulonTask.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AzulonTask.Editor.Packing
{
    /// <summary>
    /// Builds the packing look (materials) and the packing sandbox: a placeholder van, a pile spot, sandbox items made
    /// from Kenney furniture, and the scene. Run from the menu or with -executeMethod. Safe to run again.
    /// </summary>
    public static class PackingSandboxBuilder
    {
        public const string ScenePath = "Assets/AzulonTask/Scenes/Sandbox_Packing.unity";
        public const string LookPath = MaterialFolder + "/PackingLook.asset";
        private const string MaterialFolder = "Assets/AzulonTask/Art/Materials/Packing";
        private const string SandboxFolder = "Assets/AzulonTask/Prefabs/Packing/Sandbox";
        private const string FurnitureFolder = "Assets/AzulonTask/Art/Kenney/Furniture";

        /// <summary>Cargo size of the placeholder van (the starter van).</summary>
        public static readonly Vector3Int VanCells = new(3, 2, 4);

        private enum Rule { None, Heavy, Fragile }

        private readonly struct SandboxItem
        {
            public readonly string Model;
            public readonly string Name;
            public readonly Vector3Int Size;
            public readonly int Value;
            public readonly Rarity Rarity;
            public readonly Rule Rule;

            public SandboxItem(string model, string name, Vector3Int size, int value, Rarity rarity, Rule rule = Rule.None)
            {
                Model = model;
                Name = name;
                Size = size;
                Value = value;
                Rarity = rarity;
                Rule = rule;
            }
        }

        private static readonly SandboxItem[] Items =
        {
            new("cardboardBoxClosed", "Box", new Vector3Int(1, 1, 1), 8, Rarity.Common),
            new("chair", "Chair", new Vector3Int(1, 2, 1), 14, Rarity.Common),
            new("loungeChair", "Armchair", new Vector3Int(1, 1, 1), 18, Rarity.Common),
            new("kitchenMicrowave", "Microwave", new Vector3Int(1, 1, 1), 22, Rarity.Uncommon, Rule.Fragile),
            new("televisionVintage", "Old TV", new Vector3Int(1, 1, 1), 26, Rarity.Uncommon, Rule.Fragile),
            new("pottedPlant", "Potted plant", new Vector3Int(1, 1, 1), 12, Rarity.Common, Rule.Fragile),
            new("washer", "Washer", new Vector3Int(1, 1, 1), 30, Rarity.Uncommon, Rule.Heavy),
            new("kitchenFridge", "Fridge", new Vector3Int(1, 2, 1), 45, Rarity.Rare, Rule.Heavy),
            new("loungeSofa", "Sofa", new Vector3Int(2, 1, 1), 40, Rarity.Uncommon),
            new("tableCoffee", "Coffee table", new Vector3Int(2, 1, 1), 20, Rarity.Common),
            new("desk", "Desk", new Vector3Int(2, 1, 1), 28, Rarity.Common),
            new("bookcaseClosedWide", "Bookcase", new Vector3Int(2, 2, 1), 38, Rarity.Rare),
            new("bedSingle", "Bed", new Vector3Int(1, 1, 2), 35, Rarity.Uncommon),
            new("bathtub", "Bathtub", new Vector3Int(2, 1, 1), 50, Rarity.Rare, Rule.Heavy),
            new("lampRoundFloor", "Floor lamp", new Vector3Int(1, 2, 1), 16, Rarity.Common, Rule.Fragile),
        };

        [MenuItem("Azulon Task/Packing/Build Sandbox")]
        public static void Build()
        {
            EnsureFolder(MaterialFolder);
            EnsureFolder(SandboxFolder + "/Items");
            EnsureFolder(SandboxFolder + "/Data");
            EnsureFolder("Assets/AzulonTask/Scenes");

            BuildLook();
            var configPath = AssetDatabase.GetAssetPath(BuildSandboxData());
            // Opening a new scene unloads unused assets, so save first and load the references again afterwards.
            AssetDatabase.SaveAssets();
            BuildScene(LookPath, configPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Packing sandbox built: " + ScenePath);
        }

        /// <summary>
        /// Unpacks TextMesh Pro's essential resources into Assets when they are missing (the world-space labels need them).
        /// The game branch gets them from the UI work; this is for a fresh checkout of this branch.
        /// <c>AssetDatabase.ImportPackage</c> runs late in batch mode, so the package is read directly: a .unitypackage
        /// is a gzipped tar with one folder per asset holding "pathname", "asset" and "asset.meta".
        /// </summary>
        [MenuItem("Azulon Task/Packing/Import TMP Essentials If Missing")]
        public static void EnsureTmpEssentials()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
                return;
            var package = Directory.GetDirectories("Library/PackageCache", "com.unity.ugui@*")
                .Select(folder => Path.Combine(folder, "Package Resources", "TMP Essential Resources.unitypackage"))
                .FirstOrDefault(File.Exists);
            if (package == null)
            {
                Debug.LogWarning("TMP Essential Resources package not found");
                return;
            }

            var entries = new Dictionary<string, Dictionary<string, byte[]>>();
            using (var stream = new System.IO.Compression.GZipStream(File.OpenRead(package), System.IO.Compression.CompressionMode.Decompress))
            {
                var header = new byte[512];
                while (ReadFully(stream, header) && header[0] != 0)
                {
                    var name = System.Text.Encoding.ASCII.GetString(header, 0, 100).TrimEnd('\0').TrimStart('.', '/');
                    var size = System.Convert.ToInt64(System.Text.Encoding.ASCII.GetString(header, 124, 12).Trim('\0', ' '), 8);
                    var data = new byte[size];
                    ReadFully(stream, data);
                    var padding = new byte[(512 - size % 512) % 512];
                    ReadFully(stream, padding);
                    var parts = name.Split('/');
                    if (parts.Length != 2 || size == 0)
                        continue;
                    if (!entries.TryGetValue(parts[0], out var files))
                        entries[parts[0]] = files = new Dictionary<string, byte[]>();
                    files[parts[1]] = data;
                }
            }

            foreach (var files in entries.Values)
            {
                if (!files.TryGetValue("pathname", out var pathBytes))
                    continue;
                var path = System.Text.Encoding.UTF8.GetString(pathBytes).Split('\n')[0].Trim();
                if (files.TryGetValue("asset", out var asset))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllBytes(path, asset);
                }
                else
                {
                    Directory.CreateDirectory(path);
                }

                if (files.TryGetValue("asset.meta", out var meta))
                    File.WriteAllBytes(path + ".meta", meta);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("TMP Essential Resources unpacked into Assets/TextMesh Pro");
        }

        private static bool ReadFully(Stream stream, byte[] buffer)
        {
            var read = 0;
            while (read < buffer.Length)
            {
                var count = stream.Read(buffer, read, buffer.Length - read);
                if (count == 0)
                    return false;
                read += count;
            }

            return true;
        }

        // ---------- Look ----------

        private static PackingLook BuildLook()
        {
            var look = LoadOrCreate<PackingLook>(LookPath);
            look.Ghost = SaveMaterial("PackingGhost", "AzulonTask/Packing/Ghost", null);
            look.Rim = SaveMaterial("PackingRim", "AzulonTask/Packing/Rim", material =>
            {
                material.SetFloat("_Fill", 0.3f);
                material.SetFloat("_RimPower", 1.6f);
            });
            look.GridLine = SaveMaterial("PackingGridLine", "AzulonTask/Packing/Soft", material =>
            {
                SetShape(material, "LINE", 0);
                material.SetFloat("_Softness", 0.85f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.One);
            });
            look.CellFill = SaveMaterial("PackingCellFill", "AzulonTask/Packing/Soft", material =>
            {
                SetShape(material, "FILL", 2);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.One);
            });
            look.Shadow = SaveMaterial("PackingShadow", "AzulonTask/Packing/Soft", material =>
            {
                SetShape(material, "BLOB", 1);
                material.SetFloat("_Softness", 0.9f);
                material.color = new Color(0f, 0f, 0f, 0.5f);
            });
            look.LabelBackdrop = SaveMaterial("PackingLabelBackdrop", "AzulonTask/Packing/Soft", material =>
            {
                SetShape(material, "BLOB", 1);
                material.SetFloat("_Softness", 0.25f);
                material.SetFloat("_ZTest", (float)CompareFunction.Always);
                material.renderQueue = 3100;
            });
            look.Dust = SaveMaterial("PackingDust", "AzulonTask/Packing/Soft", material =>
            {
                SetShape(material, "BLOB", 1);
                material.SetFloat("_Softness", 1f);
            });
            look.Outline = Shader.Find("AzulonTask/Packing/Outline");
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(UI.UiAssetsBuilder.ThemePath);
            if (theme != null)
            {
                look.LabelFont = theme.BodyFont;
                look.Refusal = theme.Bad;
            }
            EditorUtility.SetDirty(look);
            return look;
        }

        private static void SetShape(Material material, string keyword, int index)
        {
            foreach (var shape in new[] { "LINE", "BLOB", "FILL" })
                material.DisableKeyword("_SHAPE_" + shape);
            material.EnableKeyword("_SHAPE_" + keyword);
            material.SetFloat("_Shape", index);
        }

        private static Material SaveMaterial(string name, string shaderName, System.Action<Material> setup)
        {
            var path = $"{MaterialFolder}/{name}.mat";
            var shader = Shader.Find(shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            setup?.Invoke(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------- Sandbox data ----------

        private static GameConfig BuildSandboxData()
        {
            var data = SandboxFolder + "/Data";
            var heavy = LoadOrCreate<HeavyRule>($"{data}/Sandbox_HeavyRule.asset");
            var fragile = LoadOrCreate<FragileRule>($"{data}/Sandbox_FragileRule.asset");

            var definitions = new List<ItemDefinition>();
            foreach (var spec in Items)
            {
                var prefab = BuildItemPrefab(spec);
                var rules = spec.Rule switch
                {
                    Rule.Heavy => new ItemRule[] { heavy },
                    Rule.Fragile => new ItemRule[] { fragile },
                    _ => new ItemRule[0],
                };
                var path = $"{data}/Sandbox_{spec.Model}.asset";
                var definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
                var fresh = ItemDefinition.Create(spec.Model, spec.Size, spec.Value, spec.Rarity, rules);
                if (definition == null)
                {
                    definition = fresh;
                    AssetDatabase.CreateAsset(definition, path);
                }
                else
                {
                    EditorUtility.CopySerialized(fresh, definition);
                    definition.name = Path.GetFileNameWithoutExtension(path);
                }

                var serialized = new SerializedObject(definition);
                serialized.FindProperty("_displayName").stringValue = spec.Name;
                serialized.FindProperty("_prefab").objectReferenceValue = prefab;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                definitions.Add(definition);
            }

            var catalogue = LoadOrCreate<ItemCatalogue>($"{data}/Sandbox_Catalogue.asset");
            catalogue.SetItems(definitions);
            EditorUtility.SetDirty(catalogue);

            var upgrades = LoadOrCreate<VanUpgradeTrack>($"{data}/Sandbox_VanUpgrades.asset");
            var payout = LoadOrCreate<PayoutSettings>($"{data}/Sandbox_Payout.asset");
            var pile = LoadOrCreate<PileSettings>($"{data}/Sandbox_Pile.asset");
            var config = LoadOrCreate<GameConfig>($"{data}/Sandbox_GameConfig.asset");
            var configData = new SerializedObject(config);
            configData.FindProperty("_catalogue").objectReferenceValue = catalogue;
            configData.FindProperty("_vanUpgrades").objectReferenceValue = upgrades;
            configData.FindProperty("_payout").objectReferenceValue = payout;
            configData.FindProperty("_pile").objectReferenceValue = pile;
            configData.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        /// <summary>Wraps a Kenney model to the item prefab contract: pivot at the bottom-left-back corner, fits its cells, has a collider.</summary>
        private static GameObject BuildItemPrefab(SandboxItem spec)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{FurnitureFolder}/{spec.Model}.fbx");
            var root = new GameObject($"Sandbox_{spec.Model}");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            instance.name = "Mesh";

            var bounds = RendererBounds(instance);
            var room = (Vector3)spec.Size * CargoBay.DefaultCellSize;
            var margin = new Vector3(0.92f, 0.95f, 0.92f);
            var scale = Mathf.Min(room.x * margin.x / bounds.size.x, room.y * margin.y / bounds.size.y, room.z * margin.z / bounds.size.z);
            instance.transform.localScale = Vector3.one * scale;
            bounds = RendererBounds(instance);
            instance.transform.localPosition += new Vector3(room.x * 0.5f - bounds.center.x, -bounds.min.y, room.z * 0.5f - bounds.center.z);

            bounds = RendererBounds(instance);
            var box = root.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;

            var path = $"{SandboxFolder}/Items/Sandbox_{spec.Model}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Bounds RendererBounds(GameObject target)
        {
            var renderers = target.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        // ---------- Scene ----------

        private static void BuildScene(string lookPath, string configPath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var look = AssetDatabase.LoadAssetAtPath<PackingLook>(lookPath);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(configPath);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.84f, 0.95f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.64f, 0.66f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.36f, 0.33f);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            ground.GetComponent<Renderer>().sharedMaterial = SandboxMaterial("Ground", new Color(0.56f, 0.7f, 0.45f));
            var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            road.name = "Road";
            road.transform.position = new Vector3(0.75f, -0.045f, 0f);
            road.transform.localScale = new Vector3(4.2f, 0.1f, 40f);
            road.GetComponent<Renderer>().sharedMaterial = SandboxMaterial("Road", new Color(0.36f, 0.37f, 0.4f));

            var bay = BuildVan(out var van);

            var pileCenter = new GameObject("Pile Center").transform;
            pileCenter.position = new Vector3(4.6f, 0f, 1.2f);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.62f, 0.8f, 0.93f);
            camera.fieldOfView = 40f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 200f;
            cameraObject.AddComponent<AudioListener>();
            PlaceCamera(camera, OverviewCamera);

            var stage = new GameObject("Packing Stage").AddComponent<PackingStage>();
            stage.SetCargoBay(bay);
            stage.SetPileArea(pileCenter, 1.3f);
            var stageData = new SerializedObject(stage);
            stageData.FindProperty("_camera").objectReferenceValue = camera;
            stageData.ApplyModifiedPropertiesWithoutUndo();

            var context = new GameObject("Game Context").AddComponent<GameContext>();
            var contextData = new SerializedObject(context);
            contextData.FindProperty("_config").objectReferenceValue = config;
            contextData.FindProperty("_saveProgress").boolValue = false;
            contextData.ApplyModifiedPropertiesWithoutUndo();
            context.gameObject.AddComponent<PackingSandboxStarter>();
            var starterData = new SerializedObject(context.GetComponent<PackingSandboxStarter>());
            starterData.FindProperty("_context").objectReferenceValue = context;
            starterData.ApplyModifiedPropertiesWithoutUndo();

            var view = new GameObject("Packing View").AddComponent<PackingView>();
            var viewData = new SerializedObject(view);
            viewData.FindProperty("_context").objectReferenceValue = context;
            viewData.FindProperty("_stage").objectReferenceValue = stage;
            viewData.FindProperty("_look").objectReferenceValue = look;
            viewData.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>Camera pose that shows the van and the pile together.</summary>
        public static readonly (Vector3 position, Vector3 target) OverviewCamera = (new Vector3(2.3f, 6.4f, -4.4f), new Vector3(2.6f, 0.4f, 1.1f));

        /// <summary>Camera pose above the open van, like the game's packing view.</summary>
        public static readonly (Vector3 position, Vector3 target) PackingCamera = (new Vector3(1.2f, 5.4f, -1.3f), new Vector3(0.8f, 0.55f, 1.05f));

        public static void PlaceCamera(Camera camera, (Vector3 position, Vector3 target) pose)
        {
            camera.transform.position = pose.position;
            camera.transform.LookAt(pose.target);
        }

        /// <summary>A placeholder van: open-top cargo box on a chassis with a cab. The world session builds the real van.</summary>
        private static CargoBay BuildVan(out GameObject van)
        {
            van = new GameObject("Placeholder Van");
            var cell = CargoBay.DefaultCellSize;
            var inner = (Vector3)VanCells * cell;
            const float wall = 0.06f;
            const float floorTop = 0.55f;

            var body = SandboxMaterial("Van Body", new Color(0.95f, 0.95f, 0.93f));
            var trim = SandboxMaterial("Van Trim", new Color(0.18f, 0.45f, 0.85f));
            var inside = SandboxMaterial("Van Inside", new Color(0.55f, 0.47f, 0.4f));
            var dark = SandboxMaterial("Van Tyre", new Color(0.12f, 0.12f, 0.13f));
            var glass = SandboxMaterial("Van Glass", new Color(0.35f, 0.5f, 0.6f));

            Box(van, "Chassis", new Vector3(inner.x * 0.5f, floorTop - 0.2f, inner.z * 0.5f + 0.35f), new Vector3(inner.x + 2 * wall, 0.3f, inner.z + 0.9f), trim);
            Box(van, "Floor", new Vector3(inner.x * 0.5f, floorTop - 0.03f, inner.z * 0.5f), new Vector3(inner.x, 0.06f, inner.z), inside);
            Box(van, "Wall Left", new Vector3(-wall * 0.5f, floorTop + inner.y * 0.5f, inner.z * 0.5f), new Vector3(wall, inner.y, inner.z + 2 * wall), body);
            Box(van, "Wall Right", new Vector3(inner.x + wall * 0.5f, floorTop + inner.y * 0.5f, inner.z * 0.5f), new Vector3(wall, inner.y, inner.z + 2 * wall), body);
            Box(van, "Wall Back", new Vector3(inner.x * 0.5f, floorTop + inner.y * 0.5f, -wall * 0.5f), new Vector3(inner.x, inner.y, wall), body);
            Box(van, "Wall Front", new Vector3(inner.x * 0.5f, floorTop + inner.y * 0.5f, inner.z + wall * 0.5f), new Vector3(inner.x, inner.y, wall), body);
            Box(van, "Stripe Left", new Vector3(-wall - 0.005f, floorTop + inner.y * 0.35f, inner.z * 0.5f), new Vector3(0.01f, 0.12f, inner.z + 2 * wall), trim);
            Box(van, "Stripe Right", new Vector3(inner.x + wall + 0.005f, floorTop + inner.y * 0.35f, inner.z * 0.5f), new Vector3(0.01f, 0.12f, inner.z + 2 * wall), trim);
            Box(van, "Cab", new Vector3(inner.x * 0.5f, floorTop + 0.42f, inner.z + 0.55f), new Vector3(inner.x + 2 * wall, 0.85f, 0.95f), body);
            Box(van, "Windscreen", new Vector3(inner.x * 0.5f, floorTop + 0.6f, inner.z + 1.03f), new Vector3(inner.x - 0.1f, 0.35f, 0.02f), glass);
            foreach (var x in new[] { -wall, inner.x + wall })
            foreach (var z in new[] { 0.35f, inner.z + 0.45f })
            {
                var tyre = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tyre.name = "Tyre";
                tyre.transform.SetParent(van.transform, false);
                tyre.transform.localPosition = new Vector3(x, 0.22f, z);
                tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                tyre.transform.localScale = new Vector3(0.44f, 0.08f, 0.44f);
                tyre.GetComponent<Renderer>().sharedMaterial = dark;
                Object.DestroyImmediate(tyre.GetComponent<Collider>());
            }

            var origin = new GameObject("Cargo Origin").transform;
            origin.SetParent(van.transform, false);
            origin.localPosition = new Vector3(0f, floorTop, 0f);

            var bay = van.AddComponent<CargoBay>();
            var bayData = new SerializedObject(bay);
            bayData.FindProperty("_origin").objectReferenceValue = origin;
            bayData.ApplyModifiedPropertiesWithoutUndo();
            return bay;
        }

        private static void Box(GameObject parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent.transform, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Material SandboxMaterial(string name, Color color)
        {
            var path = $"{MaterialFolder}/Sandbox_{name.Replace(" ", "")}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------- Helpers ----------

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}

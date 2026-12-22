using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AzulonTask.App;
using AzulonTask.Cargo;
using AzulonTask.Items;
using AzulonTask.Items.Rules;
using AzulonTask.Progress;
using AzulonTask.Game;
using AzulonTask.UI;
using AzulonTask.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AzulonTask.Editor.UI
{
    public static class UiSandbox
    {
        public const string ScenePath = "Assets/AzulonTask/Scenes/Sandbox_UI.unity";
        private const string IconsRoot = "Assets/AzulonTask/Art/Kenney/Icons/Furniture";
        private const string ModelsRoot = "Assets/AzulonTask/Art/Kenney";
        private const float Frame = 1f / 30f;

        private static string ShotsDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/Shots"));

        public static void BuildAndCapture()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameUiPrefabBuilder.PrefabPath) ??
                         throw new FileNotFoundException(GameUiPrefabBuilder.PrefabPath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = BuildBackdrop();
            var context = new GameObject("GameContext").AddComponent<GameController>();
            var serialized = new SerializedObject(context);
            serialized.FindProperty("_saveProgress").boolValue = false;
            serialized.FindProperty("_seed").intValue = 7;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var stage = new GameObject("PackingStage").AddComponent<PackingStageView>();
            UiKit.Set(stage, "_camera", camera);
            var ui = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene)).GetComponent<GameUiController>();
            ui.SetSceneReferences(context, stage);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            EditorSceneManager.SaveScene(scene, ScenePath);

            var config = BuildConfig(out var items);
            Capture(ui, stage, camera, config, items);
        }

        private static void Capture(GameUiController ui, PackingStageView stage, Camera camera, GameConfig config, Dictionary<string, ItemModel> items)
        {
            Directory.CreateDirectory(ShotsDir);
            var storage = new MemoryProgressStorage();
            storage.Save(Progress(items));
            var (model, seed) = FindPerfectSeed(config, storage);
            Debug.Log($"[UI] Sandbox seed {seed} packs a perfect load");
            storage.Save(Progress(items));
            model = new GameModel(config, storage, seed);
            var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = target;
            var canvas = ui.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            var scaler = ui.GetComponent<CanvasScaler>();
            scaler.enabled = false;
            scaler.enabled = true;
            Canvas.ForceUpdateCanvases();
            camera.Render();

            ui.Bind(model, config, stage);
            Step(ui, 0.5f);

            model.StartHouse();
            Step(ui, 0.3f);
            model.BeginPacking();
            Step(ui, 0.6f);

            var plan = PackPlan(config, model, seed);
            var loaded = 0;
            foreach (var (pileItem, column, rotated) in plan.Take(6))
            {
                model.TryLoad(pileItem, column, rotated, out _);
                loaded++;
                Step(ui, 0.25f);
            }

            stage.RaiseHoverChanged(items["sofa"]);
            Step(ui, 0.2f);
            stage.RaisePlacementRefused("Too heavy to stack: put it on the floor");
            Step(ui, 0.6f);
            Shot(ui, camera, "01_hud_packing");

            stage.RaiseHoverChanged(items["tv"]);
            Step(ui, 0.6f);
            Shot(ui, camera, "02_item_card");

            stage.RaiseHoverChanged(null);
            foreach (var (pileItem, column, rotated) in plan.Skip(loaded))
            {
                model.TryLoad(pileItem, column, rotated, out _);
                Step(ui, 0.2f);
            }

            Step(ui, 0.5f);
            Shot(ui, camera, "03_packing_perfect");
            Step(ui, 3f);

            model.Depart();
            Step(ui, 2.6f);
            model.CompleteDeparture();
            var lines = model.LastReceipt.Lines.Count;
            Step(ui, 0.45f + lines * 0.32f * 0.6f);
            Shot(ui, camera, "04_receipt_lines");
            Step(ui, lines * 0.32f * 0.4f + 0.25f + 0.9f + 0.45f);
            Shot(ui, camera, "05_receipt_counting");
            Step(ui, 4f);
            Shot(ui, camera, "06_receipt_perfect_done");

            ui.Hud.GetComponentsInChildren<Button>(true).First(button => button.name == "Buy").onClick.Invoke();
            Step(ui, 0.45f);
            Shot(ui, camera, "07_upgrade_bought");
            Step(ui, 3f);
            Shot(ui, camera, "08_upgrade_next");

            ui.ToggleCatalogue();
            Step(ui, 0.6f);
            ui.Catalogue.Select(items["sofa"]);
            Step(ui, 0.4f);
            Shot(ui, camera, "09_catalogue");
            ui.Catalogue.Select(items.Values.First(item => !model.Collection.IsDiscovered(item)));
            Step(ui, 0.4f);
            Shot(ui, camera, "10_catalogue_undelivered");
            ui.ToggleCatalogue();
            Step(ui, 0.5f);

            model.StartHouse();
            Step(ui, 0.3f);
            model.BeginPacking();
            Step(ui, 1f);
            Shot(ui, camera, "11_next_house_empty");

            var poorStorage = new MemoryProgressStorage();
            poorStorage.Save(new ProgressModel { Coins = 5, HousesDelivered = 1, BestDelivery = 400 });
            var poor = new GameModel(config, poorStorage, seed);
            ui.Bind(poor, config, stage);
            poor.StartHouse();
            poor.BeginPacking();
            foreach (var (pileItem, column, rotated) in PackPlan(config, poor, seed).Take(3))
                poor.TryLoad(pileItem, column, rotated, out _);
            Step(ui, 0.5f);
            poor.Depart();
            Step(ui, 2.6f);
            poor.CompleteDeparture();
            Step(ui, 6f);
            Shot(ui, camera, "12_receipt_upgrade_locked");

            camera.targetTexture = null;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            target.Release();
            Object.DestroyImmediate(target);
        }

        private static (GameModel model, int seed) FindPerfectSeed(GameConfig config, MemoryProgressStorage storage)
        {
            for (var seed = 1; seed < 400; seed++)
            {
                var model = new GameModel(config, storage, seed);
                model.StartHouse();
                model.BeginPacking();
                foreach (var (item, column, rotated) in PackPlan(config, model, seed))
                    model.TryLoad(item, column, rotated, out _);
                var fragileCrushed = model.PreviewReceipt().Lines.Any(line => line.Outcomes.Any(o => o.Mood == OutcomeMood.Bad));
                if (model.Cargo.IsFull && fragileCrushed)
                    return (model, seed);
            }

            throw new InvalidOperationException("No seed packs a perfect load with the sandbox items");
        }

        private static List<(PileItemModel item, Vector2Int column, bool rotated)> PackPlan(GameConfig config, GameModel live, int seed)
        {
            var scratch = new CargoModel(live.Cargo.Size);
            var plan = new List<(PileItemModel, Vector2Int, bool)>();
            var ordered = live.Pile
                .OrderByDescending(item => item.Definition.Rules.Any(rule => rule is HeavyRule))
                .ThenByDescending(item => item.Definition.CellCount)
                .ToList();
            foreach (var item in ordered)
            {
                PlacementResult? best = null;
                for (var z = 0; z < scratch.Size.z; z++)
                for (var x = 0; x < scratch.Size.x; x++)
                foreach (var rotated in new[] { false, true })
                {
                    var result = scratch.Evaluate(item.Definition, new Vector2Int(x, z), rotated);
                    if (!result.IsValid)
                        continue;
                    if (best == null || result.Origin.y < best.Value.Origin.y)
                        best = result;
                }

                if (best == null)
                    continue;
                scratch.Place(best.Value);
                plan.Add((item, new Vector2Int(best.Value.Origin.x, best.Value.Origin.z), best.Value.Rotated));
            }

            return plan;
        }

        private static void Step(GameUiController ui, float seconds)
        {
            for (var time = 0f; time < seconds; time += Frame)
                ui.Tick(Frame);
        }

        private static void Shot(GameUiController ui, Camera camera, string name)
        {
            var canvas = ui.GetComponent<Canvas>();
            var texture = camera.targetTexture;
            for (var pass = 0; pass < 3; pass++)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)ui.transform);
            }

            Canvas.ForceUpdateCanvases();
            var canvasSize = ((RectTransform)canvas.transform).rect.size;
            camera.Render();

            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(ShotsDir, $"ui_{name}.png"), image.EncodeToPNG());

            Object.DestroyImmediate(image);
            Debug.Log($"[UI] Shot {name} (canvas size {canvasSize})");
        }

        private static Camera BuildBackdrop()
        {
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.78f, 0.93f);
            camera.fieldOfView = 40f;
            camera.nearClipPlane = 0.1f;
            camera.transform.position = new Vector3(-5.4f, 5.8f, -7.2f);
            camera.transform.rotation = Quaternion.Euler(34f, 38f, 0f);

            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.66f, 0.72f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = Vector3.one * 6f;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null)
            {
                var material = new Material(shader) { color = new Color(0.56f, 0.76f, 0.45f) };
                ground.GetComponent<Renderer>().sharedMaterial = material;
            }

            Place("Vehicles/delivery.fbx", new Vector3(0f, 0f, 0f), 90f, 1f);
            return camera;
        }

        private static void Place(string model, Vector3 position, float yaw, float scale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/{model}");
            if (asset == null)
                return;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            instance.transform.localScale = Vector3.one * scale;
        }

        private static ProgressModel Progress(Dictionary<string, ItemModel> items)
        {
            var data = new ProgressModel { Coins = 140, HousesDelivered = 3, BestDelivery = 210 };
            foreach (var (id, count) in new[] { ("chair", 4), ("side-table", 3), ("box", 5), ("desk", 1), ("coffee-table", 2), ("sofa", 1), ("lamp", 2), ("bed", 1), ("plant", 2) })
                data.Collection.Add(new CollectionEntryModel { ItemId = items[id].Id, Delivered = count });
            return data;
        }

        private static GameConfig BuildConfig(out Dictionary<string, ItemModel> items)
        {
            var heavy = Rule<HeavyRule>("Heavy", "Must stand on the van floor.");
            var fragile = Rule<FragileRule>("Fragile", "+25% if nothing rests on it. Crushed (no pay) if something does.");
            var livingRoom = SetBonusRule.Create("Living room", 0.5f);
            Describe(livingRoom, "Living room set", "+50% when the sofa, coffee table and TV travel together.");

            var made = new Dictionary<string, ItemModel>();
            items = made;
            void Add(string id, string name, string icon, Vector3Int size, int value, Rarity rarity, string description, params ItemRule[] rules)
            {
                var item = ItemModel.Create(id, size, value, rarity, rules);
                var serialized = new SerializedObject(item);
                serialized.FindProperty("_displayName").stringValue = name;
                serialized.FindProperty("_description").stringValue = description;
                serialized.FindProperty("_icon").objectReferenceValue = Icon(icon);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                made[id] = item;
            }

            Add("chair", "Chair", "chair", new Vector3Int(1, 1, 1), 12, Rarity.Common, "A sturdy kitchen chair. Stacks well.");
            Add("side-table", "Side table", "sideTable", new Vector3Int(1, 1, 1), 10, Rarity.Common, "Small, light and easy to fit anywhere.");
            Add("box", "Cardboard box", "cardboardBoxClosed", new Vector3Int(1, 1, 1), 8, Rarity.Common, "Somebody's books. Probably.");
            Add("plant", "Potted plant", "pottedPlant", new Vector3Int(1, 1, 1), 14, Rarity.Common, "Keep it upright and keep things off it.", fragile);
            Add("lamp", "Floor lamp", "lampRoundFloor", new Vector3Int(1, 2, 1), 16, Rarity.Common, "Tall and thin. Fills a gap nicely.", fragile);
            Add("desk", "Desk", "desk", new Vector3Int(2, 1, 1), 30, Rarity.Common, "A wide desk with a lot of scratches.");
            Add("bed", "Single bed", "bedSingle", new Vector3Int(1, 1, 2), 35, Rarity.Common, "Long and low.", heavy);
            Add("toilet", "Toilet", "toilet", new Vector3Int(1, 1, 1), 20, Rarity.Common, "Don't ask.", heavy);
            Add("coffee-table", "Coffee table", "tableCoffee", new Vector3Int(2, 1, 1), 24, Rarity.Common, "Part of the living room set.", livingRoom);
            Add("sofa", "Sofa", "loungeSofa", new Vector3Int(2, 1, 1), 40, Rarity.Uncommon, "Comfy, bulky and heavy. Part of the living room set.", heavy, livingRoom);
            Add("radio", "Radio", "radio", new Vector3Int(1, 1, 1), 18, Rarity.Uncommon, "Old but it still plays.", fragile);
            Add("armchair", "Armchair", "loungeChair", new Vector3Int(1, 1, 1), 22, Rarity.Uncommon, "The best seat in the house.");
            Add("speaker", "Speaker", "speaker", new Vector3Int(1, 1, 1), 26, Rarity.Uncommon, "Loud enough for the whole street.");
            Add("washer", "Washing machine", "washer", new Vector3Int(1, 1, 1), 38, Rarity.Uncommon, "Small but very heavy.", heavy);
            Add("bookcase", "Bookcase", "bookcaseClosedWide", new Vector3Int(2, 2, 1), 45, Rarity.Uncommon, "Big and heavy. Empty it first.", heavy);
            Add("tv", "Flat TV", "televisionModern", new Vector3Int(2, 1, 1), 55, Rarity.Rare, "Big screen, thin glass. Part of the living room set.", fragile, livingRoom);
            Add("fridge", "Fridge", "kitchenFridge", new Vector3Int(1, 2, 1), 60, Rarity.Rare, "Tall, cold and heavy.", heavy);
            Add("bathtub", "Bathtub", "bathtub", new Vector3Int(1, 1, 2), 80, Rarity.Rare, "Cast iron. Needs two people.", heavy);
            Add("computer", "Computer", "computerScreen", new Vector3Int(1, 1, 1), 70, Rarity.Epic, "A gaming rig. Handle with care.", fragile);
            Add("bear", "Teddy bear", "bear", new Vector3Int(1, 1, 1), 90, Rarity.Epic, "Someone's oldest friend. Priceless.");

            livingRoom.SetMembers(new[] { items["sofa"], items["coffee-table"], items["tv"] });
            var catalogue = CatalogueModel.Create(items.Values.ToArray());
            return GameConfig.Create(catalogue);
        }

        private static T Rule<T>(string name, string description) where T : ItemRule
        {
            var rule = ScriptableObject.CreateInstance<T>();
            Describe(rule, name, description);
            return rule;
        }

        private static void Describe(ItemRule rule, string name, string description)
        {
            rule.name = name;
            var serialized = new SerializedObject(rule);
            serialized.FindProperty("_displayName").stringValue = name;
            serialized.FindProperty("_description").stringValue = description;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Sprite Icon(string name)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconsRoot}/{name}.png");
            if (texture == null)
            {
                Debug.LogWarning($"[UI] Sandbox icon {name} not found");
                return null;
            }

            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
    }
}

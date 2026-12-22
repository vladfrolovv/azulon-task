using AzulonTask.App;
using AzulonTask.Items;
using AzulonTask.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AzulonTask.World.Editor
{
    internal static class WorldSandboxBuilder
    {
        public static readonly (string Id, Vector3Int Size, int Value, Rarity Rarity)[] Items =
        {
            ("Cardboard box", new Vector3Int(1, 1, 1), 8, Rarity.Common),
            ("Armchair", new Vector3Int(2, 2, 2), 35, Rarity.Common),
            ("Sofa", new Vector3Int(3, 2, 2), 60, Rarity.Uncommon),
            ("Fridge", new Vector3Int(1, 2, 1), 55, Rarity.Uncommon),
            ("Coffee table", new Vector3Int(2, 1, 1), 20, Rarity.Common),
            ("Washer", new Vector3Int(1, 1, 1), 40, Rarity.Rare),
            ("Television", new Vector3Int(2, 1, 1), 70, Rarity.Rare),
            ("Floor lamp", new Vector3Int(1, 2, 1), 18, Rarity.Common),
        };

        [MenuItem("Azulon Task/World/Rebuild Sandbox Scene")]
        public static void Build()
        {
            WorldPrefabBuilder.BuildAll();
            BuildConfig();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(WorldPaths.SandboxConfig);
            var context = new GameObject("Game Context").AddComponent<GameController>();
            var contextObject = new SerializedObject(context);
            contextObject.FindProperty("_config").objectReferenceValue = config;
            contextObject.FindProperty("_saveProgress").boolValue = false;
            contextObject.FindProperty("_seed").intValue = 7;
            contextObject.ApplyModifiedPropertiesWithoutUndo();

            var stage = new GameObject("Packing Stage").AddComponent<PackingStageView>();

            var world = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WorldPaths.WorldPrefab));
            var director = world.GetComponentInChildren<DeliveryController>();
            var directorObject = new SerializedObject(director);
            directorObject.FindProperty("_context").objectReferenceValue = context;
            directorObject.FindProperty("_stage").objectReferenceValue = stage;
            directorObject.ApplyModifiedPropertiesWithoutUndo();

            var stageObject = new SerializedObject(stage);
            stageObject.FindProperty("_camera").objectReferenceValue = world.GetComponentInChildren<Camera>();
            stageObject.ApplyModifiedPropertiesWithoutUndo();

            world.GetComponentInChildren<AtmosphereView>().Apply();
            EditorSceneManager.SaveScene(scene, WorldPaths.SandboxScene);
        }

        private static void BuildConfig()
        {
            AssetDatabase.DeleteAsset(WorldPaths.SandboxConfig);
            var definitions = new ItemModel[Items.Length];
            for (var i = 0; i < Items.Length; i++)
                definitions[i] = ItemModel.Create(Items[i].Id, Items[i].Size, Items[i].Value, Items[i].Rarity);

            var catalogue = CatalogueModel.Create(definitions);
            catalogue.name = "Sandbox Catalogue";
            var config = GameConfig.Create(catalogue);
            config.name = "SandboxGameConfig";
            AssetDatabase.CreateAsset(config, WorldPaths.SandboxConfig);
            foreach (var definition in definitions)
                AssetDatabase.AddObjectToAsset(definition, config);
            AssetDatabase.AddObjectToAsset(catalogue, config);
            config.VanUpgrades.name = "Sandbox Van Upgrades";
            config.Payout.name = "Sandbox Payout";
            config.Pile.name = "Sandbox Pile";
            AssetDatabase.AddObjectToAsset(config.VanUpgrades, config);
            AssetDatabase.AddObjectToAsset(config.Payout, config);
            AssetDatabase.AddObjectToAsset(config.Pile, config);
            AssetDatabase.SaveAssets();
        }
    }
}

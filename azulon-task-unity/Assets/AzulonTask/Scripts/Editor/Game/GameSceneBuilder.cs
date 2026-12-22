using System.IO;
using AzulonTask.App;
using AzulonTask.Editor.Content;
using AzulonTask.Editor.Packing;
using AzulonTask.Editor.UI;
using AzulonTask.Packing;
using AzulonTask.Game;
using AzulonTask.UI;
using AzulonTask.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AzulonTask.Editor.Game
{
    public static class GameSceneBuilder
    {
        public const string ScenePath = "Assets/AzulonTask/Scenes/Gameplay.unity";
        public const string WorldPrefabPath = "Assets/AzulonTask/Prefabs/World/World.prefab";

        [MenuItem("Azulon Task/Build Game Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var config = Load<GameConfig>(ContentPaths.GameConfig);
            var look = Load<PackingLook>(PackingSandboxBuilder.LookPath);
            var worldPrefab = Load<GameObject>(WorldPrefabPath);
            var uiPrefab = Load<GameObject>(GameUiPrefabBuilder.PrefabPath);

            var context = new GameObject("Game Context").AddComponent<GameController>();
            Set(context, "_config", config);

            var stage = new GameObject("Packing Stage").AddComponent<PackingStageView>();

            var world = (GameObject)PrefabUtility.InstantiatePrefab(worldPrefab, scene);
            var director = world.GetComponentInChildren<DeliveryController>();
            Set(director, "_context", context);
            Set(director, "_stage", stage);
            Set(stage, "_camera", world.GetComponentInChildren<Camera>());

            var packing = new GameObject("Packing View").AddComponent<PackingView>();
            Set(packing, "_context", context);
            Set(packing, "_stage", stage);
            Set(packing, "_look", look);

            var ui = ((GameObject)PrefabUtility.InstantiatePrefab(uiPrefab, scene)).GetComponent<GameUiController>();
            ui.SetSceneReferences(context, stage);
            EditorUtility.SetDirty(ui);

            world.GetComponentInChildren<AtmosphereView>().Apply();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log($"[Game] Built {ScenePath}");
        }

        private static T Load<T>(string path) where T : Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException($"Missing {typeof(T).Name}", path);
        }

        private static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field) ?? throw new System.MissingFieldException(target.GetType().Name, field);
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

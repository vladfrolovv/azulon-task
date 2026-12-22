using System.IO;
using AzulonTask.App;
using AzulonTask.Editor.Content;
using AzulonTask.Editor.Packing;
using AzulonTask.Editor.UI;
using AzulonTask.Packing;
using AzulonTask.Session;
using AzulonTask.UI;
using AzulonTask.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AzulonTask.Editor.Game
{
    /// <summary>
    /// Builds Gameplay.unity, the scene the player runs: GameContext with the real GameConfig, one PackingStage,
    /// the World prefab (street, van, camera, director), the packing view and the GameUI prefab.
    /// Makes it the only scene in the build. The prefabs and assets must already exist (their own builders make them).
    /// </summary>
    public static class GameSceneBuilder
    {
        public const string ScenePath = "Assets/AzulonTask/Scenes/Gameplay.unity";
        public const string WorldPrefabPath = "Assets/AzulonTask/Prefabs/World/World.prefab";

        [MenuItem("Azulon Task/Build Game Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Load assets after NewScene: it unloads unreferenced assets.
            var config = Load<GameConfig>(ContentPaths.GameConfig);
            var look = Load<PackingLook>(PackingSandboxBuilder.LookPath);
            var worldPrefab = Load<GameObject>(WorldPrefabPath);
            var uiPrefab = Load<GameObject>(GameUiPrefabBuilder.PrefabPath);

            var context = new GameObject("Game Context").AddComponent<GameContext>();
            Set(context, "_config", config);

            var stage = new GameObject("Packing Stage").AddComponent<PackingStage>();

            var world = (GameObject)PrefabUtility.InstantiatePrefab(worldPrefab, scene);
            var director = world.GetComponentInChildren<DeliveryDirector>();
            Set(director, "_context", context);
            Set(director, "_stage", stage);
            Set(stage, "_camera", world.GetComponentInChildren<Camera>());

            var packing = new GameObject("Packing View").AddComponent<PackingView>();
            Set(packing, "_context", context);
            Set(packing, "_stage", stage);
            Set(packing, "_look", look);

            var ui = ((GameObject)PrefabUtility.InstantiatePrefab(uiPrefab, scene)).GetComponent<GameUI>();
            ui.SetSceneReferences(context, stage);
            EditorUtility.SetDirty(ui);

            world.GetComponentInChildren<WorldAtmosphere>().Apply();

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

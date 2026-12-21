using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AzulonTask.World.Editor
{
    /// <summary>
    /// Builds World.prefab: the endless street, the van, the sun, sky and fog, post-processing, the camera rig and the
    /// delivery director. A scene needs this prefab plus a GameContext and a PackingStage.
    /// </summary>
    internal static class WorldPrefabBuilder
    {
        private static readonly string[] Houses =
            { "a", "b", "c", "d", "e", "f", "g", "h", "i", "j", "k", "l", "m", "n" };

        private static readonly string[] Backdrop =
        {
            "building-skyscraper-a", "building-skyscraper-b", "building-skyscraper-c", "building-skyscraper-d", "building-skyscraper-e",
            "low-detail-building-a", "low-detail-building-b", "low-detail-building-c", "low-detail-building-d", "low-detail-building-e",
            "low-detail-building-f", "low-detail-building-g", "low-detail-building-h", "low-detail-building-i",
        };

        private static readonly string[] Cars = { "sedan", "suv", "taxi", "police", "van", "delivery", "truck" };

        [MenuItem("Azulon Task/World/Rebuild World Assets")]
        public static void BuildAll()
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var folder in new[] { WorldPaths.Materials, WorldPaths.Rendering, WorldPaths.Prefabs, WorldPaths.Sandbox, "Assets/AzulonTask/Scenes" })
                    System.IO.Directory.CreateDirectory(folder);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh();
            var van = VanPrefabBuilder.Build();
            Build(van);
            AssetDatabase.SaveAssets();
        }

        private static void Build(GameObject vanPrefab)
        {
            var root = new GameObject("World");

            // Street.
            var street = new GameObject("Street").AddComponent<StreetGenerator>();
            street.transform.SetParent(root.transform, false);
            var streetObject = new SerializedObject(street);
            SetArray(streetObject, "_houses", Houses.Select(h => Model($"City/building-{h}")).ToArray());
            SetArray(streetObject, "_backdrop", Backdrop.Select(b => Model($"City/{b}")).ToArray());
            SetArray(streetObject, "_parkedCars", Cars.Select(c => Model($"Vehicles/{c}")).Where(c => c).ToArray());
            streetObject.FindProperty("_buildingFrontYaw").floatValue = 180f;
            SetArray(streetObject, "_facades", new Object[]
            {
                WorldLookBuilder.Facade("City_FacadeWhite", "colormap.png"),
                WorldLookBuilder.Facade("City_FacadePeach", "variation-a.png"),
                WorldLookBuilder.Facade("City_FacadePeach", "variation-a.png"),
                WorldLookBuilder.Facade("City_FacadeBrick", "variation-b.png"),
            });
            Set(streetObject, "_asphalt", WorldLookBuilder.Lit("Street_Asphalt", new Color(0.3f, 0.31f, 0.35f), 0.05f));
            Set(streetObject, "_marking", WorldLookBuilder.Lit("Street_Marking", new Color(0.97f, 0.93f, 0.82f), 0.1f));
            Set(streetObject, "_curb", WorldLookBuilder.Lit("Street_Curb", new Color(0.7f, 0.69f, 0.68f), 0.1f));
            Set(streetObject, "_sidewalk", WorldLookBuilder.Lit("Street_Sidewalk", new Color(0.79f, 0.75f, 0.69f), 0.08f));
            Set(streetObject, "_sidewalkAlt", WorldLookBuilder.Lit("Street_SidewalkAlt", new Color(0.75f, 0.71f, 0.65f), 0.08f));
            Set(streetObject, "_yard", WorldLookBuilder.Lit("Street_Yard", new Color(0.8f, 0.66f, 0.52f), 0.08f));
            Set(streetObject, "_ground", WorldLookBuilder.Lit("Street_Ground", new Color(0.56f, 0.66f, 0.45f), 0.02f));
            Set(streetObject, "_hedge", WorldLookBuilder.Lit("Street_Hedge", new Color(0.33f, 0.56f, 0.31f), 0.05f));
            Set(streetObject, "_soil", WorldLookBuilder.Lit("Street_Soil", new Color(0.38f, 0.28f, 0.21f), 0.02f));
            Set(streetObject, "_trunk", WorldLookBuilder.Lit("Street_Trunk", new Color(0.47f, 0.33f, 0.24f), 0.05f));
            SetArray(streetObject, "_leaves", new Object[]
            {
                WorldLookBuilder.Lit("Street_LeavesGreen", new Color(0.42f, 0.67f, 0.33f), 0.05f),
                WorldLookBuilder.Lit("Street_LeavesLime", new Color(0.58f, 0.74f, 0.31f), 0.05f),
                WorldLookBuilder.Lit("Street_LeavesAutumn", new Color(0.93f, 0.62f, 0.3f), 0.05f),
            });
            Set(streetObject, "_lampPole", WorldLookBuilder.Lit("Street_LampPole", new Color(0.24f, 0.26f, 0.31f), 0.3f));
            Set(streetObject, "_lampGlow", WorldLookBuilder.Lit("Street_LampGlow", new Color(1f, 0.9f, 0.7f), 0.5f, null, new Color(1.6f, 1.25f, 0.8f)));
            streetObject.ApplyModifiedPropertiesWithoutUndo();

            // Van, facing down the street (+X).
            var van = (GameObject)PrefabUtility.InstantiatePrefab(vanPrefab, root.transform);
            van.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            // Sun, sky, fog, post-processing.
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root.transform, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.82f, 0.6f);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.transform.localRotation = Quaternion.Euler(46f, 136f, 0f);
            sun.gameObject.AddComponent<UniversalAdditionalLightData>();

            var atmosphere = new GameObject("Atmosphere").AddComponent<WorldAtmosphere>();
            atmosphere.transform.SetParent(root.transform, false);
            var atmosphereObject = new SerializedObject(atmosphere);
            Set(atmosphereObject, "_sun", sun);
            Set(atmosphereObject, "_skybox", WorldLookBuilder.Sky());
            atmosphereObject.ApplyModifiedPropertiesWithoutUndo();

            var volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.transform.SetParent(root.transform, false);
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = WorldLookBuilder.VolumeProfile();

            // Camera rig.
            var rig = new GameObject("Camera Rig").AddComponent<CameraRig>();
            rig.transform.SetParent(root.transform, false);
            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.transform.SetParent(rig.transform, false);
            camera.tag = "MainCamera";
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 400f;
            camera.fieldOfView = 45f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.gameObject.AddComponent<AudioListener>();
            var cameraData = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality = AntialiasingQuality.High;
            var rigObject = new SerializedObject(rig);
            Set(rigObject, "_camera", camera);
            rigObject.ApplyModifiedPropertiesWithoutUndo();

            // Director.
            var director = new GameObject("Delivery Director").AddComponent<DeliveryDirector>();
            director.transform.SetParent(root.transform, false);
            var directorObject = new SerializedObject(director);
            Set(directorObject, "_van", van.GetComponent<DeliveryVan>());
            Set(directorObject, "_street", street);
            Set(directorObject, "_cameraRig", rig);
            directorObject.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, WorldPaths.WorldPrefab);
            Object.DestroyImmediate(root);
        }

        private static GameObject Model(string path) => AssetDatabase.LoadAssetAtPath<GameObject>($"{WorldPaths.Kenney}/{path}.fbx");

        private static void Set(SerializedObject target, string property, Object value) =>
            target.FindProperty(property).objectReferenceValue = value;

        private static void SetArray(SerializedObject target, string property, Object[] values)
        {
            var array = target.FindProperty(property);
            array.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AzulonTask.World.Editor
{
    /// <summary>
    /// Builds Van.prefab: the Kenney flatbed with a cargo box on the bed, a body pivot that leans and squashes,
    /// wheels outside the body, and an exhaust.
    /// </summary>
    internal static class VanPrefabBuilder
    {
        private const float ModelScale = 1.25f;
        // Measured on delivery-flat.fbx (unscaled): bed top y = 0.5, cab back at z = 0.44, wheel radius 0.3.
        private const float BedTop = 0.5f;
        private const float CabBack = 0.42f;
        private const float WheelRadius = 0.3f;
        // The box floor sits above the wheel tops (0.75 m). A thin base sits just above the tyres and a subframe
        // between the rear wheels (inner faces at x = ±0.47 m) fills the gap down to the bed.
        private const float BedGap = 0.25f;
        private const float FloorThickness = 0.3f;

        public static GameObject Build()
        {
            var wall = WorldLookBuilder.Lit("Van_BoxWall", new Color(0.92f, 0.88f, 0.8f), 0.25f);
            var floor = WorldLookBuilder.Lit("Van_BoxFloor", new Color(0.74f, 0.56f, 0.38f), 0.1f);
            var lid = WorldLookBuilder.Lit("Van_BoxLid", new Color(0.86f, 0.33f, 0.22f), 0.35f);
            var trim = WorldLookBuilder.Lit("Van_BoxTrim", new Color(0.24f, 0.26f, 0.33f), 0.25f);
            var stripe = WorldLookBuilder.Lit("Van_BoxStripe", new Color(0.95f, 0.62f, 0.2f), 0.3f);

            var root = new GameObject("Van");
            var van = root.AddComponent<DeliveryVan>();

            var wheelsRoot = new GameObject("Wheels").transform;
            wheelsRoot.SetParent(root.transform, false);
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"{WorldPaths.Kenney}/Vehicles/delivery-flat.fbx");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Model";
            model.transform.SetParent(body, false);
            model.transform.localScale = Vector3.one * ModelScale;

            var wheels = new List<Transform>();
            foreach (Transform child in model.transform)
            {
                if (child.name.StartsWith("wheel"))
                    wheels.Add(child);
            }

            foreach (var wheel in wheels)
                wheel.SetParent(wheelsRoot, true);

            // Cargo box on the bed, front wall against the cab.
            var boxRoot = new GameObject("Cargo Box").transform;
            boxRoot.SetParent(body, false);
            boxRoot.localPosition = new Vector3(0f, BedTop * ModelScale + BedGap, CabBack * ModelScale);
            var box = boxRoot.gameObject.AddComponent<VanCargoBox>();
            var bay = boxRoot.gameObject.AddComponent<CargoBay>();
            var origin = new GameObject("Origin").transform;
            origin.SetParent(boxRoot, false);

            var parts = new Dictionary<string, Object>
            {
                ["_origin"] = origin,
                ["_floor"] = Cube(boxRoot, "Floor", floor),
                ["_base"] = Cube(boxRoot, "Base", trim),
                ["_subframe"] = Cube(boxRoot, "Subframe", trim),
                ["_wallLeft"] = Cube(boxRoot, "Wall Left", wall),
                ["_wallRight"] = Cube(boxRoot, "Wall Right", wall),
                ["_wallFront"] = Cube(boxRoot, "Wall Front", wall),
            };
            var tailgateHinge = new GameObject("Tailgate Hinge").transform;
            tailgateHinge.SetParent(boxRoot, false);
            parts["_tailgateHinge"] = tailgateHinge;
            parts["_tailgate"] = Cube(tailgateHinge, "Tailgate", wall);
            var lidHinge = new GameObject("Lid Hinge").transform;
            lidHinge.SetParent(boxRoot, false);
            parts["_lidHinge"] = lidHinge;
            parts["_lid"] = Cube(lidHinge, "Lid", lid);
            parts["_lidLining"] = Cube(lidHinge, "Lid Lining", wall);

            var posts = new Object[4];
            for (var i = 0; i < posts.Length; i++)
                posts[i] = Cube(boxRoot, $"Post {i}", trim);
            var stripes = new Object[] { Cube(boxRoot, "Stripe Left", stripe), Cube(boxRoot, "Stripe Right", stripe) };

            var boxObject = new SerializedObject(box);
            foreach (var pair in parts)
                boxObject.FindProperty(pair.Key).objectReferenceValue = pair.Value;
            SetArray(boxObject.FindProperty("_posts"), posts);
            SetArray(boxObject.FindProperty("_stripes"), stripes);
            boxObject.FindProperty("_floorThickness").floatValue = FloorThickness;
            // The tailgate folds down flat while packing; shut, it would hide half the floor from the packing camera.
            boxObject.FindProperty("_tailgateOpenAngle").floatValue = 90f;
            boxObject.ApplyModifiedPropertiesWithoutUndo();

            var bayObject = new SerializedObject(bay);
            bayObject.FindProperty("_origin").objectReferenceValue = origin;
            bayObject.ApplyModifiedPropertiesWithoutUndo();
            box.SetCells(new Vector3Int(3, 2, 4), CargoBay.DefaultCellSize);

            var exhaust = Exhaust(root.transform, new Vector3(-0.55f, 0.32f, -1.62f * ModelScale));

            var vanObject = new SerializedObject(van);
            vanObject.FindProperty("_body").objectReferenceValue = body;
            SetArray(vanObject.FindProperty("_wheels"), wheels.ConvertAll(w => (Object)w).ToArray());
            vanObject.FindProperty("_wheelRadius").floatValue = WheelRadius * ModelScale;
            vanObject.FindProperty("_cargoBox").objectReferenceValue = box;
            vanObject.FindProperty("_cargoBay").objectReferenceValue = bay;
            vanObject.FindProperty("_exhaust").objectReferenceValue = exhaust;
            vanObject.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, WorldPaths.VanPrefab);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Transform Cube(Transform parent, string name, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.transform.SetParent(parent, false);
            cube.GetComponent<MeshRenderer>().sharedMaterial = material;
            return cube.transform;
        }

        private static void SetArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static ParticleSystem Exhaust(Transform parent, Vector3 position)
        {
            var go = new GameObject("Exhaust");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(-12f, 180f, 0f);
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.92f, 0.92f, 0.92f, 0.6f);
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;

            var emission = particles.emission;
            emission.rateOverTime = 3f;

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.03f;

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 2.2f));

            var color = particles.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.85f, 0.88f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.1f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = WorldLookBuilder.Puff();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return particles;
        }
    }
}

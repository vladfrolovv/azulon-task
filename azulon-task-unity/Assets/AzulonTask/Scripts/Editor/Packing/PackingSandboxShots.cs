using System.Collections.Generic;
using System.IO;
using System.Linq;
using AzulonTask.Cargo;
using AzulonTask.Packing;
using AzulonTask.Progress;
using AzulonTask.Game;
using AzulonTask.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AzulonTask.Editor.Packing
{
    public static class PackingSandboxShots
    {
        private static string ShotFolder => System.Environment.GetEnvironmentVariable("PACKING_SHOTS_DIR") is { Length: > 0 } folder ? folder : "Temp/Shots";
        private const int Width = 1600;
        private const int Height = 900;

        [MenuItem("Azulon Task/Packing/Render Sandbox Shots")]
        public static void Render()
        {
            Directory.CreateDirectory(ShotFolder);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(PackingSandboxBuilder.ScenePath);
            var view = Object.FindAnyObjectByType<PackingView>();
            var stage = Object.FindAnyObjectByType<PackingStageView>();
            var camera = stage.Camera;
            var look = AssetDatabase.LoadAssetAtPath<PackingLook>(PackingSandboxBuilder.LookPath);
            var config = new SerializedObject(Object.FindAnyObjectByType<App.GameController>()).FindProperty("_config").objectReferenceValue as GameConfig;

            var model = CreateSession(config, out var seed);
            Debug.Log($"SHOTS seed {seed}, pile: {string.Join(", ", model.Pile.Select(item => item.Definition.Id))}");

            var previousMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            try
            {
                view.Bind(model, stage, look);
                view.DropPendingItems();
                Simulate(4f);
                model.BeginPacking();
                view.FinishAnimations();

                View(camera, PackingSandboxBuilder.OverviewCamera);
                Shoot(camera, "01_pile_settled");

                var controller = view.Controller;
                var bay = stage.CargoBay;

                var hoverTarget = PileView(view, "loungeSofa") ?? view.Items.First();
                controller.Hover(RayTo(camera, hoverTarget.FootprintCentre + Vector3.up * 0.15f));
                Debug.Log($"SHOTS hover: {(controller.Hovered ? controller.Hovered.Definition.Id : "nothing")}");
                view.FinishAnimations();
                Shoot(camera, "02_hover");
                controller.ClearHover();

                var sofa = PileView(view, "loungeSofa") ?? view.Items.First(item => item.State == PackingItemState.Pile);
                controller.Grab(sofa, RayTo(camera, sofa.FootprintCentre));
                controller.MoveTo(RayToColumn(camera, bay, model, sofa, new Vector2Int(0, 0), false));
                controller.SnapToTarget();
                controller.SimulateSway(new Vector3(-1.5f, 0f, 0.6f));
                View(camera, PackingSandboxBuilder.PackingCamera);
                Shoot(camera, "03_green_ghost");
                View(camera, PackingSandboxBuilder.OverviewCamera);
                Shoot(camera, "03b_green_ghost_overview");
                controller.Release();
                view.FinishAnimations();

                LoadAnywhere(view, camera, model, bay, "cardboardBoxClosed", "loungeChair", "desk");
                var red = PileView(view, "washer") ?? PileView(view, "bathtub") ?? view.Items.First(item => item.State == PackingItemState.Pile);
                var stackColumn = RefusedColumn(model, red);
                Debug.Log($"SHOTS red ghost: {red.Definition.Id} over {stackColumn}: {model.PreviewLoad(red.Definition, stackColumn, false).Reason}");
                controller.Grab(red, RayTo(camera, red.FootprintCentre));
                controller.MoveTo(RayToColumn(camera, bay, model, red, stackColumn, false));
                controller.SnapToTarget();
                View(camera, PackingSandboxBuilder.PackingCamera);
                Shoot(camera, "04_red_ghost");
                controller.Release();
                view.FinishAnimations();
                Simulate(2f);

                LoadAnywhere(view, camera, model, bay, null, null, null, null);
                view.FinishAnimations();
                Simulate(2f);
                Shoot(camera, "05_half_packed");
                View(camera, PackingSandboxBuilder.OverviewCamera);
                Shoot(camera, "05b_half_packed_overview");

                var buried = model.Cargo.Items.FirstOrDefault(item => model.Cargo.HasItemsOnTop(item));
                if (buried != null)
                {
                    var buriedView = view.Find(buried);
                    Physics.SyncTransforms();
                    var grabbed = controller.Press(RayToVisiblePart(camera, buriedView));
                    Debug.Log($"SHOTS blocked press on {buried.Definition.Id}: hovered {(controller.Hovered ? controller.Hovered.Definition.Id : "nothing")}, grabbed {grabbed}");
                    View(camera, PackingSandboxBuilder.PackingCamera);
                    Shoot(camera, "06_blocked");
                }

                Debug.Log($"SHOTS done: {model.Cargo.Items.Count} items in van, fill {model.Cargo.FillRatio:P0}");
                PackingSandboxChecks.Run(view, model, camera);
            }
            finally
            {
                Physics.simulationMode = previousMode;
            }
        }

        private static GameModel CreateSession(GameConfig config, out int seed)
        {
            for (seed = 1; seed < 200; seed++)
            {
                var model = new GameModel(config, new MemoryProgressStorage(), seed);
                model.StartHouse();
                var ids = model.Pile.Select(item => item.Definition.Id).ToList();
                if (ids.Contains("loungeSofa") && (ids.Contains("washer") || ids.Contains("bathtub")))
                    return model;
            }

            var fallback = new GameModel(config, new MemoryProgressStorage(), 1);
            fallback.StartHouse();
            return fallback;
        }

        private static void LoadAnywhere(PackingView view, Camera camera, GameModel model, CargoBayView bay, params string[] ids)
        {
            foreach (var id in ids)
            {
                var item = id != null
                    ? PileView(view, id)
                    : view.Items.Where(candidate => candidate.State == PackingItemState.Pile).OrderByDescending(candidate => candidate.Definition.CellCount).FirstOrDefault(candidate => FindSpot(model, candidate, out _, out _));
                if (item == null || !FindSpot(model, item, out var column, out var rotated))
                    continue;

                view.Controller.Grab(item, RayTo(camera, item.FootprintCentre));
                if (rotated)
                    view.Controller.Rotate();
                view.Controller.MoveTo(RayToColumn(camera, bay, model, item, column, rotated));
                view.Controller.Release();
                view.FinishAnimations();
            }
        }

        private static bool FindSpot(GameModel model, PackingItemView item, out Vector2Int column, out bool rotated)
        {
            var best = int.MaxValue;
            column = default;
            rotated = false;
            foreach (var turn in new[] { false, true })
            for (var z = 0; z < model.Cargo.Size.z; z++)
            for (var x = 0; x < model.Cargo.Size.x; x++)
            {
                var result = model.PreviewLoad(item.Definition, new Vector2Int(x, z), turn);
                if (!result.IsValid)
                    continue;
                var score = result.Origin.y * 100 + z * 10 + x;
                if (score >= best)
                    continue;
                best = score;
                column = new Vector2Int(x, z);
                rotated = turn;
            }

            return best != int.MaxValue;
        }

        private static PackingItemView PileView(PackingView view, string id)
        {
            return view.Items.FirstOrDefault(item => item.State == PackingItemState.Pile && item.Definition.Id == id);
        }

        private static Vector2Int RefusedColumn(GameModel model, PackingItemView item)
        {
            var fallback = Vector2Int.zero;
            for (var z = 0; z < model.Cargo.Size.z; z++)
            for (var x = 0; x < model.Cargo.Size.x; x++)
            {
                var result = model.PreviewLoad(item.Definition, new Vector2Int(x, z), false);
                if (result.IsValid)
                    continue;
                if (result.Reason.Contains("heavy"))
                    return new Vector2Int(x, z);
                fallback = new Vector2Int(x, z);
            }

            return fallback;
        }

        internal static Ray RayToColumn(Camera camera, CargoBayView bay, GameModel model, PackingItemView item, Vector2Int column, bool rotated)
        {
            var size = CargoModel.RotatedSize(item.Definition.Size, rotated);
            var look = AssetDatabase.LoadAssetAtPath<PackingLook>(PackingSandboxBuilder.LookPath);
            var cell = new Vector3(column.x + size.x * 0.5f, model.Cargo.Size.y + look.CarryHeight / bay.CellSize, column.y + size.z * 0.5f);
            return RayTo(camera, bay.CellToWorld(cell));
        }

        internal static Ray RayToVisiblePart(Camera camera, PackingItemView item)
        {
            var collider = item.GetComponentInChildren<Collider>();
            var bounds = collider.bounds;
            for (var i = 0; i < 200; i++)
            {
                var point = new Vector3(
                    Mathf.Lerp(bounds.min.x, bounds.max.x, Random.value),
                    Mathf.Lerp(bounds.min.y, bounds.max.y, Random.value),
                    Mathf.Lerp(bounds.min.z, bounds.max.z, Random.value));
                var ray = RayTo(camera, point);
                if (Physics.Raycast(ray, out var hit) && hit.collider.GetComponentInParent<PackingItemView>() == item)
                    return ray;
            }

            return RayTo(camera, bounds.center);
        }

        internal static Ray RayTo(Camera camera, Vector3 point)
        {
            var origin = camera.transform.position;
            return new Ray(origin, (point - origin).normalized);
        }

        internal static void Simulate(float seconds)
        {
            for (var t = 0f; t < seconds; t += 0.02f)
                Physics.Simulate(0.02f);
        }

        private static void View(Camera camera, (Vector3 position, Vector3 target) pose)
        {
            PackingSandboxBuilder.PlaceCamera(camera, pose);
            foreach (var billboard in Object.FindObjectsByType<Feel.BillboardView>(FindObjectsInactive.Include))
                billboard.Face();
        }

        private static bool _warmedUp;

        private static void Shoot(Camera camera, string name)
        {
            if (!_warmedUp)
            {
                _warmedUp = true;
                Shoot(camera, "warmup");
                File.Delete($"{ShotFolder}/packing_warmup.png");
            }

            var target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
            target.antiAliasing = 4;
            var previous = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = previous;

            var active = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            texture.Apply();
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);

            File.WriteAllBytes($"{ShotFolder}/packing_{name}.png", texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }
    }
}

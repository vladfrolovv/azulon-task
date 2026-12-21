using System.Collections.Generic;
using System.IO;
using System.Linq;
using AzulonTask.Cargo;
using AzulonTask.Packing;
using AzulonTask.Progress;
using AzulonTask.Session;
using AzulonTask.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AzulonTask.Editor.Packing
{
    /// <summary>
    /// Renders the packing sandbox at a few moments into PNGs under Temp/Shots, for checking the look without Play mode.
    /// Drives the view by hand: binds a session, steps physics, grabs and drops items through <see cref="PackingHand"/>.
    /// </summary>
    public static class PackingSandboxShots
    {
        // Unity empties Temp/ when it quits, so batch runs can point this elsewhere with PACKING_SHOTS_DIR.
        private static string ShotFolder => System.Environment.GetEnvironmentVariable("PACKING_SHOTS_DIR") is { Length: > 0 } folder ? folder : "Temp/Shots";
        private const int Width = 1600;
        private const int Height = 900;

        [MenuItem("Azulon Task/Packing/Render Sandbox Shots")]
        public static void Render()
        {
            Directory.CreateDirectory(ShotFolder);
            // Without this the first frames render with placeholder shaders.
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(PackingSandboxBuilder.ScenePath);
            var view = Object.FindAnyObjectByType<PackingView>();
            var stage = Object.FindAnyObjectByType<PackingStage>();
            var camera = stage.Camera;
            var look = AssetDatabase.LoadAssetAtPath<PackingLook>(PackingSandboxBuilder.LookPath);
            var config = new SerializedObject(Object.FindAnyObjectByType<App.GameContext>()).FindProperty("_config").objectReferenceValue as GameConfig;

            var session = CreateSession(config, out var seed);
            Debug.Log($"SHOTS seed {seed}, pile: {string.Join(", ", session.Pile.Select(item => item.Definition.Id))}");

            var previousMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            try
            {
                view.Bind(session, stage, look);
                view.DropPendingItems();
                Simulate(4f);
                session.BeginPacking();
                view.FinishAnimations();

                View(camera, PackingSandboxBuilder.OverviewCamera);
                Shoot(camera, "01_pile_settled");

                var hand = view.Hand;
                var bay = stage.CargoBay;

                // Hover highlight on a pile item.
                var hoverTarget = PileView(view, "loungeSofa") ?? view.Items.First();
                hand.Hover(RayTo(camera, hoverTarget.FootprintCentre + Vector3.up * 0.15f));
                Debug.Log($"SHOTS hover: {(hand.Hovered ? hand.Hovered.Definition.Id : "nothing")}");
                view.FinishAnimations();
                Shoot(camera, "02_hover");
                hand.ClearHover();

                // Held over the van with a green ghost.
                var sofa = PileView(view, "loungeSofa") ?? view.Items.First(item => item.State == PackingItemState.Pile);
                hand.Grab(sofa, RayTo(camera, sofa.FootprintCentre));
                hand.MoveTo(RayToColumn(camera, bay, session, sofa, new Vector2Int(0, 0), false));
                hand.SnapToTarget();
                hand.SimulateSway(new Vector3(-1.5f, 0f, 0.6f));
                View(camera, PackingSandboxBuilder.PackingCamera);
                Shoot(camera, "03_green_ghost");
                View(camera, PackingSandboxBuilder.OverviewCamera);
                Shoot(camera, "03b_green_ghost_overview");
                hand.Release();
                view.FinishAnimations();

                // Fill a few spots, then hold a heavy item over a stack for a red ghost.
                LoadAnywhere(view, camera, session, bay, "cardboardBoxClosed", "loungeChair", "desk");
                var red = PileView(view, "washer") ?? PileView(view, "bathtub") ?? view.Items.First(item => item.State == PackingItemState.Pile);
                var stackColumn = RefusedColumn(session, red);
                Debug.Log($"SHOTS red ghost: {red.Definition.Id} over {stackColumn}: {session.PreviewLoad(red.Definition, stackColumn, false).Reason}");
                hand.Grab(red, RayTo(camera, red.FootprintCentre));
                hand.MoveTo(RayToColumn(camera, bay, session, red, stackColumn, false));
                hand.SnapToTarget();
                View(camera, PackingSandboxBuilder.PackingCamera);
                Shoot(camera, "04_red_ghost");
                hand.Release();
                view.FinishAnimations();
                Simulate(2f);

                LoadAnywhere(view, camera, session, bay, null, null, null, null);
                view.FinishAnimations();
                Simulate(2f);
                Shoot(camera, "05_half_packed");
                View(camera, PackingSandboxBuilder.OverviewCamera);
                Shoot(camera, "05b_half_packed_overview");

                // An item with something on top: the refusal label.
                var buried = session.Cargo.Items.FirstOrDefault(item => session.Cargo.HasItemsOnTop(item));
                if (buried != null)
                {
                    var buriedView = view.Find(buried);
                    Physics.SyncTransforms();
                    var grabbed = hand.Press(RayToVisiblePart(camera, buriedView));
                    Debug.Log($"SHOTS blocked press on {buried.Definition.Id}: hovered {(hand.Hovered ? hand.Hovered.Definition.Id : "nothing")}, grabbed {grabbed}");
                    View(camera, PackingSandboxBuilder.PackingCamera);
                    Shoot(camera, "06_blocked");
                }

                Debug.Log($"SHOTS done: {session.Cargo.Items.Count} items in van, fill {session.Cargo.FillRatio:P0}");
                PackingSandboxChecks.Run(view, session, camera);
            }
            finally
            {
                Physics.simulationMode = previousMode;
            }
        }

        private static GameSession CreateSession(GameConfig config, out int seed)
        {
            // Find a seed whose pile has a sofa and a heavy item, so every shot has what it needs.
            for (seed = 1; seed < 200; seed++)
            {
                var session = new GameSession(config, new MemoryProgressStorage(), seed);
                session.StartHouse();
                var ids = session.Pile.Select(item => item.Definition.Id).ToList();
                if (ids.Contains("loungeSofa") && (ids.Contains("washer") || ids.Contains("bathtub")))
                    return session;
            }

            var fallback = new GameSession(config, new MemoryProgressStorage(), 1);
            fallback.StartHouse();
            return fallback;
        }

        private static void LoadAnywhere(PackingView view, Camera camera, GameSession session, CargoBay bay, params string[] ids)
        {
            foreach (var id in ids)
            {
                var item = id != null
                    ? PileView(view, id)
                    : view.Items.Where(candidate => candidate.State == PackingItemState.Pile).OrderByDescending(candidate => candidate.Definition.CellCount).FirstOrDefault(candidate => FindSpot(session, candidate, out _, out _));
                if (item == null || !FindSpot(session, item, out var column, out var rotated))
                    continue;

                view.Hand.Grab(item, RayTo(camera, item.FootprintCentre));
                if (rotated)
                    view.Hand.Rotate();
                view.Hand.MoveTo(RayToColumn(camera, bay, session, item, column, rotated));
                view.Hand.Release();
                view.FinishAnimations();
            }
        }

        /// <summary>The lowest allowed spot, back to front.</summary>
        private static bool FindSpot(GameSession session, PackingItem item, out Vector2Int column, out bool rotated)
        {
            var best = int.MaxValue;
            column = default;
            rotated = false;
            foreach (var turn in new[] { false, true })
            for (var z = 0; z < session.Cargo.Size.z; z++)
            for (var x = 0; x < session.Cargo.Size.x; x++)
            {
                var result = session.PreviewLoad(item.Definition, new Vector2Int(x, z), turn);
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

        private static PackingItem PileView(PackingView view, string id)
        {
            return view.Items.FirstOrDefault(item => item.State == PackingItemState.Pile && item.Definition.Id == id);
        }

        /// <summary>A column where the item is refused for a rule reason (not size), to show a red ghost with a clear reason.</summary>
        private static Vector2Int RefusedColumn(GameSession session, PackingItem item)
        {
            var fallback = Vector2Int.zero;
            for (var z = 0; z < session.Cargo.Size.z; z++)
            for (var x = 0; x < session.Cargo.Size.x; x++)
            {
                var result = session.PreviewLoad(item.Definition, new Vector2Int(x, z), false);
                if (result.IsValid)
                    continue;
                if (result.Reason.Contains("heavy"))
                    return new Vector2Int(x, z);
                fallback = new Vector2Int(x, z);
            }

            return fallback;
        }

        /// <summary>A pointer ray that puts the item's footprint centre over the middle of the given column.</summary>
        internal static Ray RayToColumn(Camera camera, CargoBay bay, GameSession session, PackingItem item, Vector2Int column, bool rotated)
        {
            var size = CargoGrid.RotatedSize(item.Definition.Size, rotated);
            var look = AssetDatabase.LoadAssetAtPath<PackingLook>(PackingSandboxBuilder.LookPath);
            var cell = new Vector3(column.x + size.x * 0.5f, session.Cargo.Size.y + look.CarryHeight / bay.CellSize, column.y + size.z * 0.5f);
            return RayTo(camera, bay.CellToWorld(cell));
        }

        /// <summary>A ray that hits the item itself rather than what rests on it.</summary>
        internal static Ray RayToVisiblePart(Camera camera, PackingItem item)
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
                if (Physics.Raycast(ray, out var hit) && hit.collider.GetComponentInParent<PackingItem>() == item)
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

        /// <summary>Moves the camera and turns labels to it (their LateUpdate doesn't run outside Play mode).</summary>
        private static void View(Camera camera, (Vector3 position, Vector3 target) pose)
        {
            PackingSandboxBuilder.PlaceCamera(camera, pose);
            foreach (var billboard in Object.FindObjectsByType<Feel.Billboard>(FindObjectsInactive.Include))
                billboard.Face();
        }

        private static bool _warmedUp;

        private static void Shoot(Camera camera, string name)
        {
            if (!_warmedUp)
            {
                // The very first render in a batch run comes out unlit; render once and throw it away.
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

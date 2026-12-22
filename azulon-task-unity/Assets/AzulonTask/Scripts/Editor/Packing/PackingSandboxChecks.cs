using System.Linq;
using AzulonTask.Cargo;
using AzulonTask.Packing;
using AzulonTask.Game;
using UnityEngine;

namespace AzulonTask.Editor.Packing
{
    internal static class PackingSandboxChecks
    {
        public static void Run(PackingView view, GameModel model, Camera camera)
        {
            var controller = view.Controller;
            var bay = view.Stage.CargoBay;
            Physics.SyncTransforms();

            var free = model.Cargo.Items.FirstOrDefault(placed => model.Cargo.CanRemove(placed).IsAllowed && FreeColumn(model, placed, out _));
            if (free == null)
            {
                Log(false, "move: no free item with a free spot");
            }
            else
            {
                FreeColumn(model, free, out var target);
                var visual = view.Find(free);
                var pressed = controller.Press(PackingSandboxShots.RayToVisiblePart(camera, visual));
                controller.MoveTo(PackingSandboxShots.RayToColumn(camera, bay, model, visual, target, free.Rotated));
                controller.Release();
                view.FinishAnimations();
                var moved = visual.Placed;
                Log(pressed && moved != free && view.Find(moved) == visual && moved.Origin.x == target.x && moved.Origin.z == target.y && OnPose(visual, bay),
                    $"move: {free} -> {moved}, same visual {view.Find(moved) == visual}, on pose {OnPose(visual, bay)}");

                Physics.SyncTransforms();
                var own = new Vector2Int(moved.Origin.x, moved.Origin.z);
                controller.Press(PackingSandboxShots.RayToVisiblePart(camera, visual));
                controller.MoveTo(PackingSandboxShots.RayToColumn(camera, bay, model, visual, own, moved.Rotated));
                var previewOk = controller.TryGetPreview(out var preview) && preview.IsValid;
                controller.Release();
                view.FinishAnimations();
                Log(previewOk && visual.Placed.Origin == moved.Origin, $"drop on own cells: preview valid {previewOk}, back at {visual.Placed?.Origin}");

                Physics.SyncTransforms();
                var cargoBefore = model.Cargo.Items.Count;
                var pileBefore = model.Pile.Count;
                controller.Press(PackingSandboxShots.RayToVisiblePart(camera, visual));
                controller.MoveTo(PackingSandboxShots.RayTo(camera, view.Pile.Centre + new Vector3(6f, 1.5f, 3f)));
                controller.Release();
                view.FinishAnimations();
                PackingSandboxShots.Simulate(2f);
                Log(model.Cargo.Items.Count == cargoBefore - 1 && model.Pile.Count == pileBefore + 1 && visual.PileItem != null && view.Find(visual.PileItem) == visual,
                    $"unload: cargo {cargoBefore}->{model.Cargo.Items.Count}, pile {pileBefore}->{model.Pile.Count}, same visual {visual.PileItem != null && view.Find(visual.PileItem) == visual}, near pile {view.Pile.IsNear(visual.FootprintCentre, 2f)}");
            }

            var riders = model.Cargo.Items.Select(view.Find).ToList();
            model.Depart();
            var riding = riders.All(item => item != null && item.State == PackingItemState.Riding && item.transform.parent == bay.transform);
            Log(riding && riders.Count > 0, $"depart: {riders.Count} visuals riding with the van: {riding}");
            model.CompleteDeparture();
            model.StartHouse();
            view.DropPendingItems();
            var gone = riders.All(item => item == null);
            var pileVisuals = view.Items.Count();
            Log(gone && pileVisuals == model.Pile.Count, $"next house: riders destroyed {gone}, pile visuals {pileVisuals} for {model.Pile.Count} pile items");
        }

        private static bool FreeColumn(GameModel model, PlacedItemModel placed, out Vector2Int column)
        {
            var others = new CargoModel(model.Cargo.Size);
            foreach (var item in model.Cargo.Items)
            {
                if (item != placed)
                    others.Place(new PlacementResult(item.Definition, item.Origin, item.Rotated, true, null));
            }

            for (var z = 0; z < model.Cargo.Size.z; z++)
            for (var x = 0; x < model.Cargo.Size.x; x++)
            {
                column = new Vector2Int(x, z);
                if ((x != placed.Origin.x || z != placed.Origin.z) && others.Evaluate(placed.Definition, column, placed.Rotated).IsValid)
                    return true;
            }

            column = default;
            return false;
        }

        private static bool OnPose(PackingItemView item, World.CargoBayView bay)
        {
            var pose = bay.ItemPose(item.Placed);
            return item.State == PackingItemState.InVan && Vector3.Distance(item.transform.position, pose.position) < 0.001f && Quaternion.Angle(item.transform.rotation, pose.rotation) < 0.1f;
        }

        private static void Log(bool ok, string message) => Debug.Log($"CHECK {(ok ? "ok  " : "FAIL")} {message}");
    }
}

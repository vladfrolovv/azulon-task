using System.Linq;
using AzulonTask.Cargo;
using AzulonTask.Packing;
using AzulonTask.Session;
using UnityEngine;

namespace AzulonTask.Editor.Packing
{
    /// <summary>
    /// Smoke checks of the paths the shots don't show: moving inside the van, unloading, and delivery.
    /// Logs one "CHECK" line per result; runs at the end of <see cref="PackingSandboxShots.Render"/>.
    /// </summary>
    internal static class PackingSandboxChecks
    {
        public static void Run(PackingView view, GameSession session, Camera camera)
        {
            var hand = view.Hand;
            var bay = view.Stage.CargoBay;
            Physics.SyncTransforms();

            // Move inside the van: same visual, new cells, exactly on its pose.
            var free = session.Cargo.Items.FirstOrDefault(placed => session.Cargo.CanRemove(placed).IsAllowed && FreeColumn(session, placed, out _));
            if (free == null)
            {
                Log(false, "move: no free item with a free spot");
            }
            else
            {
                FreeColumn(session, free, out var target);
                var visual = view.Find(free);
                var pressed = hand.Press(PackingSandboxShots.RayToVisiblePart(camera, visual));
                hand.MoveTo(PackingSandboxShots.RayToColumn(camera, bay, session, visual, target, free.Rotated));
                hand.Release();
                view.FinishAnimations();
                var moved = visual.Placed;
                Log(pressed && moved != free && view.Find(moved) == visual && moved.Origin.x == target.x && moved.Origin.z == target.y && OnPose(visual, bay),
                    $"move: {free} -> {moved}, same visual {view.Find(moved) == visual}, on pose {OnPose(visual, bay)}");

                // Drop it back over its own cells: the preview must ignore the item itself.
                Physics.SyncTransforms();
                var own = new Vector2Int(moved.Origin.x, moved.Origin.z);
                hand.Press(PackingSandboxShots.RayToVisiblePart(camera, visual));
                hand.MoveTo(PackingSandboxShots.RayToColumn(camera, bay, session, visual, own, moved.Rotated));
                var previewOk = hand.TryGetPreview(out var preview) && preview.IsValid;
                hand.Release();
                view.FinishAnimations();
                Log(previewOk && visual.Placed.Origin == moved.Origin, $"drop on own cells: preview valid {previewOk}, back at {visual.Placed?.Origin}");

                // Unload: drag far outside the van.
                Physics.SyncTransforms();
                var cargoBefore = session.Cargo.Items.Count;
                var pileBefore = session.Pile.Count;
                hand.Press(PackingSandboxShots.RayToVisiblePart(camera, visual));
                hand.MoveTo(PackingSandboxShots.RayTo(camera, view.Pile.Centre + new Vector3(6f, 1.5f, 3f)));
                hand.Release();
                view.FinishAnimations();
                PackingSandboxShots.Simulate(2f);
                Log(session.Cargo.Items.Count == cargoBefore - 1 && session.Pile.Count == pileBefore + 1 && visual.PileItem != null && view.Find(visual.PileItem) == visual,
                    $"unload: cargo {cargoBefore}->{session.Cargo.Items.Count}, pile {pileBefore}->{session.Pile.Count}, same visual {visual.PileItem != null && view.Find(visual.PileItem) == visual}, near pile {view.Pile.IsNear(visual.FootprintCentre, 2f)}");
            }

            // Delivery: visuals ride with the van, then go away when the next house starts.
            var riders = session.Cargo.Items.Select(view.Find).ToList();
            session.Depart();
            var riding = riders.All(item => item != null && item.State == PackingItemState.Riding && item.transform.parent == bay.transform);
            Log(riding && riders.Count > 0, $"depart: {riders.Count} visuals riding with the van: {riding}");
            session.CompleteDeparture();
            session.StartHouse();
            view.DropPendingItems();
            var gone = riders.All(item => item == null);
            var pileVisuals = view.Items.Count();
            Log(gone && pileVisuals == session.Pile.Count, $"next house: riders destroyed {gone}, pile visuals {pileVisuals} for {session.Pile.Count} pile items");
        }

        /// <summary>A column, other than its own, where the item could go if lifted.</summary>
        private static bool FreeColumn(GameSession session, PlacedItem placed, out Vector2Int column)
        {
            var others = new CargoGrid(session.Cargo.Size);
            foreach (var item in session.Cargo.Items)
            {
                if (item != placed)
                    others.Place(new PlacementResult(item.Definition, item.Origin, item.Rotated, true, null));
            }

            for (var z = 0; z < session.Cargo.Size.z; z++)
            for (var x = 0; x < session.Cargo.Size.x; x++)
            {
                column = new Vector2Int(x, z);
                if ((x != placed.Origin.x || z != placed.Origin.z) && others.Evaluate(placed.Definition, column, placed.Rotated).IsValid)
                    return true;
            }

            column = default;
            return false;
        }

        private static bool OnPose(PackingItem item, World.CargoBay bay)
        {
            var pose = bay.ItemPose(item.Placed);
            return item.State == PackingItemState.InVan && Vector3.Distance(item.transform.position, pose.position) < 0.001f && Quaternion.Angle(item.transform.rotation, pose.rotation) < 0.1f;
        }

        private static void Log(bool ok, string message) => Debug.Log($"CHECK {(ok ? "ok  " : "FAIL")} {message}");
    }
}

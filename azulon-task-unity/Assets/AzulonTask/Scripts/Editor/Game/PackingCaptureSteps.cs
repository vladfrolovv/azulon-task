using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AzulonTask.Packing;
using AzulonTask.Session;
using AzulonTask.World;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AzulonTask.Editor.Game
{
    /// <summary>
    /// Packing part of the headless playtest (<see cref="GameSceneCapture"/>): drives the real <see cref="PackingHand"/>
    /// with camera rays (hover, drag over the van, drop, take out again) and logs numbers that prove the packing feel:
    /// how calm a new pile is, the worst frame while it spawns, whether an unloaded item falls at once under a still
    /// pointer, and whether loaded items stay put in the van while it drives. All lines start with "PLAYTEST packing".
    /// </summary>
    internal static class PackingCaptureSteps
    {
        private static float _worstFrame;
        private static readonly Dictionary<PackingItem, Vector3> RideStart = new();

        /// <summary>Starts recording the worst frame time (call right before a new pile spawns).</summary>
        public static void WatchFrames()
        {
            _worstFrame = 0f;
            _gridOutsidePacking = 0f;
            UnityEditor.EditorApplication.update -= Sample;
            UnityEditor.EditorApplication.update += Sample;
        }

        public static void LogFrames(string label)
        {
            UnityEditor.EditorApplication.update -= Sample;
            Debug.Log($"PLAYTEST packing {label}: worst frame {_worstFrame * 1000f:F0} ms, grid shown outside Packing for {_gridOutsidePacking:F2} s");
        }

        private static float _gridOutsidePacking;

        private static void Sample()
        {
            _worstFrame = Mathf.Max(_worstFrame, Time.unscaledDeltaTime);
            var view = Object.FindAnyObjectByType<PackingView>();
            if (view != null && view.Session != null && view.Session.Phase != GamePhase.Packing && GridShown(view))
                _gridOutsidePacking += Time.unscaledDeltaTime;
        }

        private static bool GridShown(PackingView view)
        {
            var grid = view.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == "Cargo Grid");
            return grid != null && grid.enabled && grid.gameObject.activeInHierarchy;
        }

        /// <summary>Logs how calm the pile is: fastest item, and pairs of items whose colliders overlap.</summary>
        public static void LogPile(string label)
        {
            var view = Object.FindAnyObjectByType<PackingView>();
            var pile = view.Items.Where(item => item.State == PackingItemState.Pile).ToList();
            var fastest = pile.Count == 0 ? 0f : pile.Max(item => item.Rigidbody.linearVelocity.magnitude);
            var overlaps = 0;
            for (var i = 0; i < pile.Count; i++)
            for (var j = i + 1; j < pile.Count; j++)
            {
                foreach (var a in pile[i].GetComponentsInChildren<Collider>())
                foreach (var b in pile[j].GetComponentsInChildren<Collider>())
                {
                    if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out var depth) && depth > 0.02f)
                        overlaps++;
                }
            }

            var spread = pile.Count == 0 ? 0f : pile.Max(item => Vector3.Distance(item.FootprintCentre, view.Pile.Centre));
            var camera = view.Stage.Camera;
            var offScreen = pile.Count(item =>
            {
                var p = camera.WorldToViewportPoint(item.FootprintCentre);
                return p.z <= 0f || p.x < 0f || p.x > 1f || p.y < 0f || p.y > 1f;
            });
            var underPanel = pile.Count(item => camera.WorldToViewportPoint(item.FootprintCentre).x > 0.74f);
            Debug.Log($"PLAYTEST packing {label}: {pile.Count} items, fastest {fastest:F2} m/s, overlapping pairs {overlaps}, farthest {spread:F2} m from the pile centre (radius {view.Pile.Radius:F1}), off screen {offScreen}, in the right quarter {underPanel}");
        }

        /// <summary>Hover, drag over the van, drop in, take out again with a still pointer. Shots on the way.</summary>
        public static IEnumerator Interact(Camera camera, Action<string> shot)
        {
            var view = Object.FindAnyObjectByType<PackingView>();
            var stage = Object.FindAnyObjectByType<PackingStage>();
            var session = view.Session;
            var hand = view.Hand;
            view.ReadInput = false;

            ProbeScreenCentre(camera);

            // Hover a mid-sized pile item.
            var target = view.Items.Where(item => item.State == PackingItemState.Pile)
                .OrderBy(item => Mathf.Abs(item.Definition.CellCount - 2)).FirstOrDefault();
            if (target == null)
            {
                Debug.LogError("PLAYTEST packing: no pile item to hover");
                yield break;
            }

            var onItem = RayTo(camera, target.FootprintCentre + Vector3.up * 0.15f);
            hand.Hover(onItem);
            yield return 0.4f;
            Debug.Log($"PLAYTEST packing hover {target.Definition.Id}: hovered={hand.Hovered == target}");
            shot("packing_hover");

            // Grab and hold it over the van: the ghost and the lit cells must sit on the cells under the pointer.
            if (!hand.Press(onItem))
                Debug.LogError("PLAYTEST packing: press did not grab");
            var bay = stage.CargoBay;
            var size = session.Cargo.Size;
            var aim = bay.CellToWorld(new Vector3(1f, size.y, size.z * 0.5f));
            for (var i = 0; i < 20; i++)
            {
                hand.Point(RayTo(camera, aim));
                yield return null;
            }

            var ghost = view.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Placement Ghost");
            hand.TryGetPreview(out var before);
            // Jump the pointer to another column and read the ghost in the same frame: it must already be there.
            hand.Point(RayTo(camera, bay.CellToWorld(new Vector3(size.x - 1f, size.y, size.z - 1.5f))));
            hand.TryGetPreview(out var preview);
            var expected = bay.ItemPose(preview).position;
            var ghostError = ghost != null ? Vector3.Distance(ghost.position, expected) : -1f;
            Debug.Log($"PLAYTEST packing preview {target.Definition.Id}: column {before.Origin} -> {preview.Origin}, valid {preview.IsValid}, ghost off its new cells in the same frame by {ghostError:F3} m");
            yield return 0.3f;
            shot("packing_drag_over_van");

            hand.Release();
            yield return 0.8f;
            Debug.Log($"PLAYTEST packing drop: {target.Definition.Id} is {target.State}");
            shot("packing_dropped_in_van");

            // Take it out again and let go beside the van with the pointer held still on the item.
            if (target.State == PackingItemState.InVan)
            {
                hand.Press(RayTo(camera, target.FootprintCentre + Vector3.up * 0.1f));
                var outside = view.Pile.Centre + Vector3.up * 1.2f;
                var ray = RayTo(camera, outside);
                for (var i = 0; i < 40; i++)
                {
                    hand.Point(ray);
                    yield return null;
                }

                hand.Release();
                var heights = new List<string> { $"{Height(target):F2}" };
                var start = Time.time;
                var next = 0.2f;
                var everHovered = false;
                while (Time.time - start < 1.6f)
                {
                    // A real pointer stays on the item it just let go of: aim at it every frame, so it is hovered all the way down.
                    hand.Point(RayTo(camera, target.FootprintCentre + Vector3.up * 0.1f));
                    everHovered |= hand.Hovered == target;
                    if (Time.time - start >= next)
                    {
                        heights.Add($"{Height(target):F2}");
                        next += 0.2f;
                    }

                    yield return null;
                }

                Debug.Log($"PLAYTEST packing unload under a still pointer: state {target.State}, kinematic {target.Rigidbody.isKinematic}, hovered during the fall {everHovered}, height above ground every 0.2 s: {string.Join(" ", heights)} m");
                hand.ClearHover();
            }

            var pick = HoverPick(camera, shot);
            while (pick.MoveNext())
                yield return pick.Current;
            var cells = PointerCells(camera, shot);
            while (cells.MoveNext())
                yield return cells.Current;
            view.ReadInput = true;
        }

        /// <summary>
        /// Samples screen points over the pile. Counts the points where the old pick (nearest cell-sized collider) names
        /// another item than the drawn model, hovers one such point and checks the hand chose the drawn item.
        /// </summary>
        private static IEnumerator HoverPick(Camera camera, Action<string> shot)
        {
            var view = Object.FindAnyObjectByType<PackingView>();
            var hand = view.Hand;
            var pile = view.Items.Where(i => i.State == PackingItemState.Pile).ToList();
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var item in pile)
            {
                var p = camera.WorldToScreenPoint(item.FootprintCentre);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }

            int samples = 0, onItems = 0, mismatches = 0, handRight = 0;
            Vector2? example = null;
            string exampleText = null;
            for (var x = min.x; x <= max.x; x += 8f)
            for (var y = min.y; y <= max.y; y += 8f)
            {
                var ray = camera.ScreenPointToRay(new Vector2(x, y));
                samples++;
                PackingItem old = null;
                if (Physics.Raycast(ray, out var hit, 500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    old = hit.collider.GetComponentInParent<PackingItem>();
                var drawn = ItemPicker.Pick(ray, i => i.State == PackingItemState.Pile);
                if (drawn != null)
                    onItems++;
                if (old != null && old != drawn)
                {
                    mismatches++;
                    if (drawn != null && example == null)
                    {
                        example = new Vector2(x, y);
                        exampleText = $"old pick {old.Definition.Id}, drawn item {drawn.Definition.Id}";
                    }
                }

                hand.Hover(ray);
                if (hand.Hovered == drawn)
                    handRight++;
            }

            hand.ClearHover();
            Debug.Log($"PLAYTEST packing hover pick: {samples} points, {onItems} on a drawn item, {mismatches} where the cell box picked another item (or empty box space), hand hovered the drawn item at {handRight}/{samples}");
            if (example != null)
            {
                hand.Hover(camera.ScreenPointToRay(example.Value));
                yield return 0.3f;
                Debug.Log($"PLAYTEST packing hover pick example at {example.Value}: {exampleText}, hand hovers {hand.Hovered?.Definition.Id}");
                shot("packing_hover_pick");
                hand.ClearHover();
            }
        }

        /// <summary>
        /// Holds a one-cell item and points straight at single cells of the van (floor or stack top). The landing column
        /// must be the cell under the pointer. Also counts what the old pick (column under the carry plane) would give.
        /// </summary>
        private static IEnumerator PointerCells(Camera camera, Action<string> shot)
        {
            var view = Object.FindAnyObjectByType<PackingView>();
            var hand = view.Hand;
            var bay = view.Stage.CargoBay;
            var session = view.Session;
            var item = view.Items.FirstOrDefault(i => i.State == PackingItemState.Pile && i.Definition.CellCount == 1);
            if (item == null)
            {
                Debug.Log("PLAYTEST packing pointer cells: no one-cell item on the pile, skipped");
                yield break;
            }

            hand.Press(RayTo(camera, item.FootprintCentre + Vector3.up * 0.05f));
            if (hand.Held != item)
            {
                Debug.LogError("PLAYTEST packing pointer cells: could not grab");
                yield break;
            }

            var size = session.Cargo.Size;
            var carryHeight = size.y * bay.CellSize + view.Look.CarryHeight;
            int tried = 0, matched = 0, oldMatched = 0;
            for (var x = 0; x < size.x; x++)
            for (var z = 0; z < size.z; z++)
            {
                var top = 0;
                for (var yy = size.y - 1; yy >= 0; yy--)
                {
                    if (session.Cargo.GetAt(new Vector3Int(x, yy, z)) != null)
                    {
                        top = yy + 1;
                        break;
                    }
                }

                var ray = RayTo(camera, bay.CellToWorld(new Vector3(x + 0.5f, top, z + 0.5f)));
                hand.Point(ray);
                tried++;
                if (hand.TryGetPreview(out var preview) && preview.Origin.x == x && preview.Origin.z == z)
                    matched++;
                var plane = new Plane(bay.Origin.up, bay.Origin.position + bay.Origin.up * carryHeight);
                if (plane.Raycast(ray, out var distance) && bay.TryGetColumn(ray.GetPoint(distance), Vector3Int.one, size, out var oldColumn) && oldColumn == new Vector2Int(x, z))
                    oldMatched++;
            }

            Debug.Log($"PLAYTEST packing pointer cells: landing cell = cell under the pointer at {matched}/{tried}; the old carry-plane pick got {oldMatched}/{tried}");

            // A shot with the pointer on the far corner cell; the item must hang right over it.
            var corner = bay.CellToWorld(new Vector3(size.x - 0.5f, 0f, size.z - 0.5f));
            for (var i = 0; i < 25; i++)
            {
                hand.Point(RayTo(camera, corner));
                yield return null;
            }

            hand.TryGetPreview(out var shown);
            Debug.Log($"PLAYTEST packing pointer cells shot: pointer on cell ({size.x - 1}, {size.z - 1}), landing column {shown.Origin}, held item centre {bay.Origin.InverseTransformPoint(item.FootprintCentre) / bay.CellSize} (cells)");
            yield return 0.3f;
            shot("packing_pointer_cell");
            hand.Release();
            yield return 0.8f;
        }

        /// <summary>Remembers where every loaded item sits inside the van (call right after Deliver).</summary>
        private static PackingItem _control;

        /// <summary>
        /// Remembers where every loaded item sits inside the van (call right after Deliver). With
        /// <paramref name="control"/>, one item gets the old setting (interpolation on its kinematic body) to show the cause.
        /// </summary>
        public static void RecordRide(bool control = false)
        {
            RideStart.Clear();
            _control = null;
            var bay = Object.FindAnyObjectByType<PackingStage>().CargoBay;
            foreach (var item in Object.FindObjectsByType<PackingItem>(FindObjectsSortMode.None))
            {
                if (item.State == PackingItemState.Riding)
                    RideStart[item] = bay.Origin.InverseTransformPoint(item.transform.position);
            }

            if (control && RideStart.Count > 0)
            {
                _control = RideStart.Keys.First();
                _control.Rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            }
        }

        /// <summary>Logs how far the loaded items drifted from their spots in the van while it drives.</summary>
        public static void LogRide(string label)
        {
            var bay = Object.FindAnyObjectByType<PackingStage>().CargoBay;
            var worst = 0f;
            var control = -1f;
            foreach (var pair in RideStart)
            {
                if (pair.Key == null)
                    continue;
                var drift = Vector3.Distance(pair.Key.transform.position, bay.Origin.TransformPoint(pair.Value));
                if (pair.Key == _control)
                    control = drift;
                else
                    worst = Mathf.Max(worst, drift);
            }

            var controlText = _control != null ? $"; control item with interpolation on drifted {control:F3} m" : "";
            var gridShown = GridShown(Object.FindAnyObjectByType<PackingView>());
            Debug.Log($"PLAYTEST packing {label}: grid shown {gridShown}, {RideStart.Count} items riding, worst drift from their van spot {worst:F3} m{controlText}");
        }

        /// <summary>Holds a pile item over a column that already has an item in it (landing on top), shoots, then lets go.</summary>
        public static IEnumerator StackPreview(Camera camera, Action<string> shot)
        {
            var view = Object.FindAnyObjectByType<PackingView>();
            var bay = view.Stage.CargoBay;
            var session = view.Session;
            var hand = view.Hand;
            var below = session.Cargo.Items.FirstOrDefault();
            var item = view.Items.FirstOrDefault(i => i.State == PackingItemState.Pile && i.Definition.Size.x * i.Definition.Size.z == 1);
            if (below == null || item == null)
                yield break;

            view.ReadInput = false;
            hand.Press(RayTo(camera, item.FootprintCentre + Vector3.up * 0.1f));
            var size = session.Cargo.Size;
            var aim = bay.CellToWorld(new Vector3(below.Origin.x + 0.5f, size.y, below.Origin.z + 0.5f));
            for (var i = 0; i < 20; i++)
            {
                hand.Point(RayTo(camera, aim));
                yield return null;
            }

            hand.TryGetPreview(out var preview);
            Debug.Log($"PLAYTEST packing stack preview {item.Definition.Id} over {below.Definition.Id}: lands at level {preview.Origin.y}, valid {preview.IsValid}, reason '{preview.Reason}'");
            yield return 0.3f;
            shot("packing_stack_preview");
            hand.Release();
            yield return 1f;
            view.ReadInput = true;
        }

        /// <summary>Times the work of spawning and laying out a new pile (call right after pressing Next house).</summary>
        public static void TimePileSpawn(System.Diagnostics.Stopwatch click)
        {
            var view = Object.FindAnyObjectByType<PackingView>();
            var layout = System.Diagnostics.Stopwatch.StartNew();
            view.DropPendingItems();
            Debug.Log($"PLAYTEST packing pile spawn: Next house click {click.ElapsedMilliseconds} ms, laying out the pile {layout.ElapsedMilliseconds} ms");
        }

        /// <summary>Names every UI graphic and renderer drawn at the screen centre (the "white square" hunt).</summary>
        private static void ProbeScreenCentre(Camera camera)
        {
            var centre = new Vector2(camera.pixelWidth * 0.5f, camera.pixelHeight * 0.5f);
            foreach (var graphic in Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None))
            {
                if (!graphic.isActiveAndEnabled || graphic.color.a < 0.05f)
                    continue;
                var canvas = graphic.canvas;
                var eye = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                if (RectTransformUtility.RectangleContainsScreenPoint(graphic.rectTransform, centre, eye))
                    Debug.Log($"PLAYTEST packing centre UI: {Path(graphic.transform)} ({graphic.GetType().Name}, rect {graphic.rectTransform.rect.size})");
            }

            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    continue;
                var bounds = renderer.bounds;
                var a = camera.WorldToScreenPoint(bounds.min);
                var b = camera.WorldToScreenPoint(bounds.max);
                if (a.z <= 0f || b.z <= 0f)
                    continue;
                var rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                if (rect.Contains(centre) && rect.width < 60f && rect.height < 60f)
                    Debug.Log($"PLAYTEST packing centre renderer: {Path(renderer.transform)} ({renderer.GetType().Name}, {rect.width:F0}x{rect.height:F0} px)");
            }
        }

        /// <summary>Height of the item's lowest point above the ground under it.</summary>
        private static float Height(PackingItem item)
        {
            var bottom = item.GetComponentsInChildren<Collider>().Select(c => c.bounds.min.y).DefaultIfEmpty(item.transform.position.y).Min();
            var origin = item.FootprintCentre + Vector3.up * 0.01f;
            var hits = Physics.RaycastAll(new Vector3(origin.x, bottom + 0.05f, origin.z), Vector3.down, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var ground = hits.Where(hit => hit.collider.GetComponentInParent<PackingItem>() == null).Select(hit => hit.point.y).DefaultIfEmpty(bottom).Max();
            return bottom - ground;
        }

        private static string Path(Transform transform) => transform.parent == null ? transform.name : $"{Path(transform.parent)}/{transform.name}";

        private static Ray RayTo(Camera camera, Vector3 point) => new(camera.transform.position, (point - camera.transform.position).normalized);
    }
}

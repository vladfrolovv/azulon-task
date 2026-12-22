using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AzulonTask.Packing;
using AzulonTask.Game;
using AzulonTask.World;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AzulonTask.Editor.Game
{
    internal static class PackingCaptureSteps
    {
        private static float _worstFrame;
        private static readonly Dictionary<PackingItemView, Vector3> RideStart = new();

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
            if (view != null && view.Model != null && view.Model.Phase != GamePhase.Packing && GridShown(view))
                _gridOutsidePacking += Time.unscaledDeltaTime;
        }

        private static bool GridShown(PackingView view)
        {
            var grid = view.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == "Cargo Grid");
            return grid != null && grid.enabled && grid.gameObject.activeInHierarchy;
        }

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

        public static IEnumerator Interact(Camera camera, Action<string> shot)
        {
            var view = Object.FindAnyObjectByType<PackingView>();
            var stage = Object.FindAnyObjectByType<PackingStageView>();
            var model = view.Model;
            var controller = view.Controller;
            view.ReadInput = false;

            ProbeScreenCentre(camera);

            var target = view.Items.Where(item => item.State == PackingItemState.Pile)
                .OrderBy(item => Mathf.Abs(item.Definition.CellCount - 2)).FirstOrDefault();
            if (target == null)
            {
                Debug.LogError("PLAYTEST packing: no pile item to hover");
                yield break;
            }

            var onItem = RayTo(camera, target.FootprintCentre + Vector3.up * 0.15f);
            controller.Hover(onItem);
            yield return 0.4f;
            Debug.Log($"PLAYTEST packing hover {target.Definition.Id}: hovered={controller.Hovered == target}");
            shot("packing_hover");

            if (!controller.Press(onItem))
                Debug.LogError("PLAYTEST packing: press did not grab");
            var bay = stage.CargoBay;
            var size = model.Cargo.Size;
            var aim = bay.CellToWorld(new Vector3(1f, size.y, size.z * 0.5f));
            for (var i = 0; i < 20; i++)
            {
                controller.Point(RayTo(camera, aim));
                yield return null;
            }

            var ghost = view.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Placement Ghost");
            controller.TryGetPreview(out var before);
            controller.Point(RayTo(camera, bay.CellToWorld(new Vector3(size.x - 1f, size.y, size.z - 1.5f))));
            controller.TryGetPreview(out var preview);
            var expected = bay.ItemPose(preview).position;
            var ghostError = ghost != null ? Vector3.Distance(ghost.position, expected) : -1f;
            Debug.Log($"PLAYTEST packing preview {target.Definition.Id}: column {before.Origin} -> {preview.Origin}, valid {preview.IsValid}, ghost off its new cells in the same frame by {ghostError:F3} m");
            yield return 0.3f;
            shot("packing_drag_over_van");

            controller.Release();
            yield return 0.8f;
            Debug.Log($"PLAYTEST packing drop: {target.Definition.Id} is {target.State}");
            shot("packing_dropped_in_van");

            if (target.State == PackingItemState.InVan)
            {
                controller.Press(RayTo(camera, target.FootprintCentre + Vector3.up * 0.1f));
                var outside = view.Pile.Centre + Vector3.up * 1.2f;
                var ray = RayTo(camera, outside);
                for (var i = 0; i < 40; i++)
                {
                    controller.Point(ray);
                    yield return null;
                }

                controller.Release();
                var heights = new List<string> { $"{Height(target):F2}" };
                var start = Time.time;
                var next = 0.2f;
                var everHovered = false;
                while (Time.time - start < 1.6f)
                {
                    controller.Point(RayTo(camera, target.FootprintCentre + Vector3.up * 0.1f));
                    everHovered |= controller.Hovered == target;
                    if (Time.time - start >= next)
                    {
                        heights.Add($"{Height(target):F2}");
                        next += 0.2f;
                    }

                    yield return null;
                }

                Debug.Log($"PLAYTEST packing unload under a still pointer: state {target.State}, kinematic {target.Rigidbody.isKinematic}, hovered during the fall {everHovered}, height above ground every 0.2 s: {string.Join(" ", heights)} m");
                controller.ClearHover();
            }

            var pick = HoverPick(camera, shot);
            while (pick.MoveNext())
                yield return pick.Current;
            var cells = PointerCells(camera, shot);
            while (cells.MoveNext())
                yield return cells.Current;
            view.ReadInput = true;
        }

        private static IEnumerator HoverPick(Camera camera, Action<string> shot)
        {
            var view = Object.FindAnyObjectByType<PackingView>();
            var controller = view.Controller;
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
                PackingItemView old = null;
                if (Physics.Raycast(ray, out var hit, 500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    old = hit.collider.GetComponentInParent<PackingItemView>();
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

                controller.Hover(ray);
                if (controller.Hovered == drawn)
                    handRight++;
            }

            controller.ClearHover();
            Debug.Log($"PLAYTEST packing hover pick: {samples} points, {onItems} on a drawn item, {mismatches} where the cell box picked another item (or empty box space), hand hovered the drawn item at {handRight}/{samples}");
            if (example != null)
            {
                controller.Hover(camera.ScreenPointToRay(example.Value));
                yield return 0.3f;
                Debug.Log($"PLAYTEST packing hover pick example at {example.Value}: {exampleText}, hand hovers {controller.Hovered?.Definition.Id}");
                shot("packing_hover_pick");
                controller.ClearHover();
            }
        }

        private static IEnumerator PointerCells(Camera camera, Action<string> shot)
        {
            var view = Object.FindAnyObjectByType<PackingView>();
            var controller = view.Controller;
            var bay = view.Stage.CargoBay;
            var model = view.Model;
            var item = view.Items.FirstOrDefault(i => i.State == PackingItemState.Pile && i.Definition.CellCount == 1);
            if (item == null)
            {
                Debug.Log("PLAYTEST packing pointer cells: no one-cell item on the pile, skipped");
                yield break;
            }

            controller.Press(RayTo(camera, item.FootprintCentre + Vector3.up * 0.05f));
            if (controller.Held != item)
            {
                Debug.LogError("PLAYTEST packing pointer cells: could not grab");
                yield break;
            }

            var size = model.Cargo.Size;
            var carryHeight = size.y * bay.CellSize + view.Look.CarryHeight;
            int tried = 0, matched = 0, oldMatched = 0;
            for (var x = 0; x < size.x; x++)
            for (var z = 0; z < size.z; z++)
            {
                var top = 0;
                for (var yy = size.y - 1; yy >= 0; yy--)
                {
                    if (model.Cargo.GetAt(new Vector3Int(x, yy, z)) != null)
                    {
                        top = yy + 1;
                        break;
                    }
                }

                var ray = RayTo(camera, bay.CellToWorld(new Vector3(x + 0.5f, top, z + 0.5f)));
                controller.Point(ray);
                tried++;
                if (controller.TryGetPreview(out var preview) && preview.Origin.x == x && preview.Origin.z == z)
                    matched++;
                var plane = new Plane(bay.Origin.up, bay.Origin.position + bay.Origin.up * carryHeight);
                if (plane.Raycast(ray, out var distance) && bay.TryGetColumn(ray.GetPoint(distance), Vector3Int.one, size, out var oldColumn) && oldColumn == new Vector2Int(x, z))
                    oldMatched++;
            }

            Debug.Log($"PLAYTEST packing pointer cells: landing cell = cell under the pointer at {matched}/{tried}; the old carry-plane pick got {oldMatched}/{tried}");

            var corner = bay.CellToWorld(new Vector3(size.x - 0.5f, 0f, size.z - 0.5f));
            for (var i = 0; i < 25; i++)
            {
                controller.Point(RayTo(camera, corner));
                yield return null;
            }

            controller.TryGetPreview(out var shown);
            Debug.Log($"PLAYTEST packing pointer cells shot: pointer on cell ({size.x - 1}, {size.z - 1}), landing column {shown.Origin}, held item centre {bay.Origin.InverseTransformPoint(item.FootprintCentre) / bay.CellSize} (cells)");
            yield return 0.3f;
            shot("packing_pointer_cell");
            controller.Release();
            yield return 0.8f;
        }

        private static PackingItemView _control;

        public static void RecordRide(bool control = false)
        {
            RideStart.Clear();
            _control = null;
            var bay = Object.FindAnyObjectByType<PackingStageView>().CargoBay;
            foreach (var item in Object.FindObjectsByType<PackingItemView>(FindObjectsSortMode.None))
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

        public static void LogRide(string label)
        {
            var bay = Object.FindAnyObjectByType<PackingStageView>().CargoBay;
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

        public static IEnumerator StackPreview(Camera camera, Action<string> shot)
        {
            var view = Object.FindAnyObjectByType<PackingView>();
            var bay = view.Stage.CargoBay;
            var model = view.Model;
            var controller = view.Controller;
            var below = model.Cargo.Items.FirstOrDefault();
            var item = view.Items.FirstOrDefault(i => i.State == PackingItemState.Pile && i.Definition.Size.x * i.Definition.Size.z == 1);
            if (below == null || item == null)
                yield break;

            view.ReadInput = false;
            controller.Press(RayTo(camera, item.FootprintCentre + Vector3.up * 0.1f));
            var size = model.Cargo.Size;
            var aim = bay.CellToWorld(new Vector3(below.Origin.x + 0.5f, size.y, below.Origin.z + 0.5f));
            for (var i = 0; i < 20; i++)
            {
                controller.Point(RayTo(camera, aim));
                yield return null;
            }

            controller.TryGetPreview(out var preview);
            Debug.Log($"PLAYTEST packing stack preview {item.Definition.Id} over {below.Definition.Id}: lands at level {preview.Origin.y}, valid {preview.IsValid}, reason '{preview.Reason}'");
            yield return 0.3f;
            shot("packing_stack_preview");
            controller.Release();
            yield return 1f;
            view.ReadInput = true;
        }

        public static void TimePileSpawn(System.Diagnostics.Stopwatch click)
        {
            var view = Object.FindAnyObjectByType<PackingView>();
            var layout = System.Diagnostics.Stopwatch.StartNew();
            view.DropPendingItems();
            Debug.Log($"PLAYTEST packing pile spawn: Next house click {click.ElapsedMilliseconds} ms, laying out the pile {layout.ElapsedMilliseconds} ms");
        }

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

        private static float Height(PackingItemView item)
        {
            var bottom = item.GetComponentsInChildren<Collider>().Select(c => c.bounds.min.y).DefaultIfEmpty(item.transform.position.y).Min();
            var origin = item.FootprintCentre + Vector3.up * 0.01f;
            var hits = Physics.RaycastAll(new Vector3(origin.x, bottom + 0.05f, origin.z), Vector3.down, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var ground = hits.Where(hit => hit.collider.GetComponentInParent<PackingItemView>() == null).Select(hit => hit.point.y).DefaultIfEmpty(bottom).Max();
            return bottom - ground;
        }

        private static string Path(Transform transform) => transform.parent == null ? transform.name : $"{Path(transform.parent)}/{transform.name}";

        private static Ray RayTo(Camera camera, Vector3 point) => new(camera.transform.position, (point - camera.transform.position).normalized);
    }
}

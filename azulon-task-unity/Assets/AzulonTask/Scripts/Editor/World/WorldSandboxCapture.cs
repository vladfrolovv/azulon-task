using System;
using System.Collections;
using System.Collections.Generic;
using AzulonTask.App;
using AzulonTask.Items;
using AzulonTask.Progress;
using AzulonTask.Session;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AzulonTask.World.Editor
{
    /// <summary>
    /// Batch-mode check of the world view: builds the sandbox, enters Play mode, plays the whole loop
    /// (arrive, pack, depart, summary, upgrades, next houses) and saves PNGs of each moment to Logs/Shots.
    /// It stands in for the packing view and the UI: drops furniture on the pile, loads a few items, presses Deliver.
    /// Run: Unity -batchmode -projectPath ... -executeMethod AzulonTask.World.Editor.WorldSandboxCapture.Run (no -quit).
    /// </summary>
    [InitializeOnLoad]
    internal static class WorldSandboxCapture
    {
        private const string ActiveKey = "AzulonTask.World.Capture.Active";
        private const double TimeoutSeconds = 420;

        private static readonly Dictionary<string, string> Furniture = new()
        {
            ["Cardboard box"] = "cardboardBoxClosed",
            ["Armchair"] = "loungeChair",
            ["Sofa"] = "loungeSofa",
            ["Fridge"] = "kitchenFridge",
            ["Coffee table"] = "tableCoffee",
            ["Washer"] = "washer",
            ["Television"] = "televisionModern",
            ["Floor lamp"] = "lampRoundFloor",
        };

        private static bool _hooked;
        private static IEnumerator _script;
        private static readonly Stack<IEnumerator> Stack = new();
        private static float _waitUntil;
        private static Func<bool> _waitFor;
        private static float _waitForDeadline;
        private static readonly Dictionary<PileItem, GameObject> PileVisuals = new();
        private static readonly List<GameObject> CargoVisuals = new();
        private static GameSession _session;
        private static PackingStage _stage;
        private static DeliveryVan _van;
        private static Camera _camera;
        private static int _failures;

        static WorldSandboxCapture()
        {
            if (SessionState.GetBool(ActiveKey, false))
                Hook();
        }

        public static void Run()
        {
            WorldSandboxBuilder.Build();
            EditorSceneManager.OpenScene(WorldPaths.SandboxScene);
            SessionState.SetBool(ActiveKey, true);
            Hook();
            EditorApplication.isPlaying = true;
        }

        private static void Hook()
        {
            if (_hooked)
                return;
            _hooked = true;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup > TimeoutSeconds)
            {
                Debug.LogError("CAPTURE timed out");
                Finish(2);
                return;
            }

            if (!EditorApplication.isPlaying)
                return;

            try
            {
                _script ??= Script();
                if (_waitFor != null)
                {
                    if (!_waitFor())
                    {
                        if (Time.time < _waitForDeadline)
                            return;
                        Debug.LogError("CAPTURE wait timed out");
                        _failures++;
                    }

                    _waitFor = null;
                }

                if (Time.time < _waitUntil)
                    return;

                if (!_script.MoveNext())
                {
                    Finish(_failures > 0 ? 1 : 0);
                    return;
                }

                switch (_script.Current)
                {
                    case float seconds:
                        _waitUntil = Time.time + seconds;
                        break;
                    case Func<bool> condition:
                        _waitFor = condition;
                        _waitForDeadline = Time.time + 30f;
                        break;
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish(1);
            }
        }

        private static void Finish(int code)
        {
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.update -= Tick;
            Debug.Log($"CAPTURE finished with code {code}, failures {_failures}");
            EditorApplication.Exit(code);
        }

        private static IEnumerator Script()
        {
            Time.captureFramerate = 30;
            // Compile shaders before drawing, so the first shots do not show placeholder colours.
            ShaderUtil.allowAsyncCompilation = false;
            yield return null;

            var context = Object.FindAnyObjectByType<GameContext>();
            _session = context.Session;
            _stage = Object.FindAnyObjectByType<PackingStage>();
            _van = Object.FindAnyObjectByType<DeliveryVan>();
            _camera = _stage.Camera;
            _session.PhaseChanged += phase => Debug.Log($"CAPTURE phase {phase} at t={Time.time:F2} house {_session.HouseNumber}");
            _session.Delivered += receipt => Debug.Log($"CAPTURE delivered {receipt.Lines.Count} items for {receipt.Total}");
            _session.PileReset += ClearPile;
            _session.PileItemAdded += SpawnPileItem;
            _session.PileItemRemoved += item =>
            {
                if (PileVisuals.Remove(item, out var visual))
                    Object.Destroy(visual);
            };
            foreach (var item in _session.Pile)
                SpawnPileItem(item);

            yield return 0.3f;
            Shot("01_start_chase");
            yield return 1.6f;
            Shot("02_arriving_drive");
            yield return (Func<bool>)(() => _van.CargoBox.Openness > 0.35f);
            Shot("03_lid_opening");
            yield return WaitPhase(GamePhase.Packing);
            yield return 1f;
            CheckOriginAtRest();
            MeasureFloor("level 0");
            CheckWheelsClearOfBox();
            Shot("04_packing_house1_empty");
            CloseUp("05_closeup_open_empty");

            LoadSome(5);
            yield return 0.3f;
            Shot("06_packing_house1_loaded");
            CloseUp("07_closeup_open_loaded");

            _session.Depart();
            yield return 0.3f;
            Shot("08_departing_lid_closing");
            yield return 1.6f;
            Shot("09_departing_drive");
            yield return WaitPhase(GamePhase.Summary);
            yield return 2.4f;
            Shot("10_summary_overview");
            ClearCargo();

            _session.Wallet.Add(3000);
            Debug.Log($"CAPTURE upgrade bought: {_session.TryBuyUpgrade()} size {_session.Cargo.Size}");
            yield return 0.3f;
            Shot("11_upgrade_growing");
            yield return 1.5f;
            Shot("12_upgraded_level1");
            Debug.Log($"CAPTURE upgrade bought: {_session.TryBuyUpgrade()} size {_session.Cargo.Size}");
            yield return 1.6f;
            Shot("13_upgraded_level2");

            // Buy and leave at once: the grow animation must not leave the box at an in-between size.
            Debug.Log($"CAPTURE upgrade bought: {_session.TryBuyUpgrade()} size {_session.Cargo.Size}");
            _session.StartHouse();
            yield return 1.5f;
            Shot("15_house2_arriving");
            yield return WaitPhase(GamePhase.Packing);
            CheckBoxMatchesCargo();
            yield return 1f;
            CheckOriginAtRest();
            MeasureFloor("max level");
            Shot("16_packing_house2_max_empty");
            LoadSome(7);
            yield return 0.3f;
            Shot("17_packing_house2_max_loaded");
            _session.Depart();
            yield return WaitPhase(GamePhase.Summary);
            ClearCargo();
            yield return 2f;
            CloseUp("14_closeup_closed_max");

            for (var house = 3; house <= 5; house++)
            {
                _session.StartHouse();
                yield return WaitPhase(GamePhase.Packing);
                yield return 1f;
                if (house == 5)
                {
                    Shot("18_packing_house5_recycled");
                    Aerial("19_street_aerial");
                }

                _session.Depart();
                yield return WaitPhase(GamePhase.Summary);
            }

            Debug.Log($"CAPTURE loop done: houses delivered {_session.HousesDelivered}, coins {_session.Wallet.Coins}");
        }

        private static Func<bool> WaitPhase(GamePhase phase) => () => _session.Phase == phase;

        private static void Shot(string name)
        {
            var path = WorldShots.Render(_camera, name);
            Debug.Log($"CAPTURE shot {path} phase {_session.Phase}");
        }

        private static void CloseUp(string name)
        {
            var reach = 1.4f + _van.CargoBox.InnerSize.magnitude;
            ShotFrom(name, _van.CargoBox.InnerCenter + new Vector3(-0.9f, 0.9f, 0.75f) * reach, _van.CargoBox.InnerCenter, 40f);
        }

        private static void Aerial(string name) =>
            ShotFrom(name, _van.transform.position + new Vector3(-22f, 26f, 20f), _van.transform.position + new Vector3(14f, 0f, -2f), 45f);

        private static void ShotFrom(string name, Vector3 position, Vector3 target, float fov)
        {
            var transform = _camera.transform;
            var (oldPosition, oldRotation, oldFov) = (transform.position, transform.rotation, _camera.fieldOfView);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
            _camera.fieldOfView = fov;
            Shot(name);
            transform.SetPositionAndRotation(oldPosition, oldRotation);
            _camera.fieldOfView = oldFov;
        }

        /// <summary>
        /// The wheels sit outside the body, so nothing keeps them out of the box but its layout. Lays the box out at
        /// every size of the real upgrade track and fails if a wheel's bounds overlap any box part. Checked with the
        /// wheels unturned: a tyre is round, so spinning does not raise it, but its box-shaped bounds would grow.
        /// </summary>
        private static void CheckWheelsClearOfBox()
        {
            var track = AssetDatabase.LoadAssetAtPath<VanUpgradeTrack>("Assets/AzulonTask/Content/Settings/VanUpgradeTrack.asset");
            var box = _van.CargoBox;
            var keep = box.InnerSize;
            var wheels = new List<Renderer>();
            var spins = new List<(Transform wheel, Quaternion rotation)>();
            foreach (var renderer in _van.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.name.StartsWith("wheel") || renderer.GetComponentInParent<VanCargoBox>())
                    continue;
                wheels.Add(renderer);
                spins.Add((renderer.transform, renderer.transform.localRotation));
                renderer.transform.localRotation = Quaternion.identity;
            }

            var clashes = 0;
            foreach (var level in track.Levels)
            {
                box.SetCells(level.Size, _van.CargoBay.CellSize);
                foreach (var part in box.GetComponentsInChildren<MeshRenderer>())
                foreach (var wheel in wheels)
                {
                    if (!part.bounds.Intersects(wheel.bounds))
                        continue;
                    clashes++;
                    Debug.LogWarning($"CAPTURE wheel {wheel.name} touches box part {part.name} at size {level.Size}: wheel {wheel.bounds.min:F3}..{wheel.bounds.max:F3}, part {part.bounds.min:F3}..{part.bounds.max:F3}");
                }
            }

            foreach (var (wheel, rotation) in spins)
                wheel.localRotation = rotation;
            box.SetInnerSize(keep);
            Debug.Log($"CAPTURE wheels clear of the box at {track.Levels.Count} sizes: {clashes == 0} ({wheels.Count} wheels)");
            if (clashes > 0 || wheels.Count == 0)
                _failures++;
        }

        private static void CheckBoxMatchesCargo()
        {
            var expected = (Vector3)_session.Cargo.Size * _van.CargoBay.CellSize;
            var ok = (_van.CargoBox.InnerSize - expected).sqrMagnitude < 1e-6f;
            Debug.Log($"CAPTURE box matches cargo: {ok} box {_van.CargoBox.InnerSize:F3} cargo {expected:F3}");
            if (!ok)
                _failures++;
        }

        /// <summary>
        /// Share of cargo floor cells (and of one-cell-high tops) that the packing camera sees past the box walls,
        /// tailgate and lid. Fails the run below 90%.
        /// </summary>
        private static void MeasureFloor(string label)
        {
            var temp = new List<Collider>();
            foreach (var renderer in _van.CargoBox.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.name is not ("Floor" or "Base" or "Subframe"))
                    temp.Add(renderer.gameObject.AddComponent<BoxCollider>());
            }

            Physics.SyncTransforms();
            var floor = Visible(temp, 0f);
            Debug.Log($"CAPTURE floor {label}: {floor:P0} of floor cells visible, {Visible(temp, 1f):P0} of one-cell tops");
            if (floor < 0.9f)
                _failures++;
            foreach (var collider in temp)
                Object.DestroyImmediate(collider);
        }

        private static float Visible(List<Collider> blockers, float cellHeight)
        {
            var bay = _van.CargoBay;
            var size = _session.Cargo.Size;
            var origin = _camera.transform.position;
            var seen = 0;
            for (var x = 0; x < size.x; x++)
            for (var z = 0; z < size.z; z++)
            {
                var point = bay.CellToWorld(new Vector3(x + 0.5f, cellHeight + 0.02f, z + 0.5f));
                var direction = point - origin;
                var blocked = false;
                foreach (var hit in Physics.RaycastAll(origin, direction.normalized, direction.magnitude - 0.01f))
                {
                    if (blockers.Contains(hit.collider))
                        blocked = true;
                }

                if (!blocked)
                    seen++;
            }

            return (float)seen / (size.x * size.z);
        }

        /// <summary>The grid mapping is exact only when the van body is at rest; packing must start that way.</summary>
        private static void CheckOriginAtRest()
        {
            var bay = _van.CargoBay;
            var scale = bay.Origin.lossyScale;
            var ok = Mathf.Abs(scale.x - 1f) < 1e-3f && Mathf.Abs(scale.y - 1f) < 1e-3f && Mathf.Abs(scale.z - 1f) < 1e-3f &&
                     Vector3.Angle(bay.Origin.up, Vector3.up) < 0.05f;
            Debug.Log($"CAPTURE origin at rest: {ok} scale {scale:F4} pos {bay.Origin.position:F3}");
            if (!ok)
                _failures++;
        }

        private static void LoadSome(int count)
        {
            var bay = _van.CargoBay;
            var loaded = 0;
            foreach (var item in new List<PileItem>(_session.Pile))
            {
                if (loaded >= count)
                    break;
                if (!TryLoadAnywhere(item, out var placed))
                    continue;
                loaded++;
                var visual = ItemVisual(placed.Definition);
                visual.transform.SetParent(bay.Origin, true);
                var pose = bay.ItemPose(placed);
                visual.transform.SetPositionAndRotation(pose.position, pose.rotation);
                CargoVisuals.Add(visual);
            }

            Debug.Log($"CAPTURE loaded {loaded} items, fill {_session.Cargo.Items.Count}");
        }

        private static bool TryLoadAnywhere(PileItem item, out Cargo.PlacedItem placed)
        {
            var size = _session.Cargo.Size;
            foreach (var rotated in new[] { false, true })
            for (var z = 0; z < size.z; z++)
            for (var x = 0; x < size.x; x++)
            {
                if (_session.TryLoad(item, new Vector2Int(x, z), rotated, out placed))
                    return true;
            }

            placed = null;
            return false;
        }

        private static void ClearCargo()
        {
            foreach (var visual in CargoVisuals)
                Object.Destroy(visual);
            CargoVisuals.Clear();
        }

        private static void ClearPile()
        {
            foreach (var visual in PileVisuals.Values)
                Object.Destroy(visual);
            PileVisuals.Clear();
        }

        private static void SpawnPileItem(PileItem item)
        {
            var center = _stage.PileCenter;
            if (!center)
                return;
            var visual = ItemVisual(item.Definition);
            var angle = UnityEngine.Random.value * Mathf.PI * 2f;
            var radius = Mathf.Sqrt(UnityEngine.Random.value) * _stage.PileRadius * 0.7f;
            visual.transform.position = center.position + new Vector3(Mathf.Cos(angle) * radius, 0.4f + PileVisuals.Count * 0.45f, Mathf.Sin(angle) * radius);
            visual.transform.rotation = Quaternion.Euler(UnityEngine.Random.Range(-25f, 25f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-25f, 25f));
            var bounds = visual.GetComponent<BoxCollider>();
            bounds.enabled = true;
            var body = visual.AddComponent<Rigidbody>();
            body.mass = item.Definition.CellCount;
            PileVisuals[item] = visual;
        }

        /// <summary>A furniture model fitted into the item's cells, pivot at its bottom-left-back corner.</summary>
        private static GameObject ItemVisual(ItemDefinition definition)
        {
            var root = new GameObject(definition.Id);
            var cells = (Vector3)definition.Size * CargoBay.DefaultCellSize;
            var name = Furniture.TryGetValue(definition.Id, out var file) ? file : "cardboardBoxClosed";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{WorldPaths.Kenney}/Furniture/{name}.fbx");
            var bounds = ModelFootprint.Get(prefab);
            var scale = Mathf.Min(cells.x / bounds.size.x, cells.y / bounds.size.y, cells.z / bounds.size.z) * 0.94f;
            var model = Object.Instantiate(prefab, root.transform);
            model.transform.localScale = Vector3.one * scale;
            var size = bounds.size * scale;
            model.transform.localPosition = -bounds.min * scale + new Vector3((cells.x - size.x) * 0.5f, 0f, (cells.z - size.z) * 0.5f);
            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(cells.x * 0.5f, size.y * 0.5f, cells.z * 0.5f);
            collider.size = new Vector3(size.x, size.y, size.z);
            collider.enabled = false;
            return root;
        }
    }
}

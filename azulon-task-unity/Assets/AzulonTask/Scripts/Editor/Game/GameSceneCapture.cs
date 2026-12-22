using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using AzulonTask.App;
using AzulonTask.Packing;
using AzulonTask.Game;
using AzulonTask.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AzulonTask.Editor.Game
{
    [InitializeOnLoad]
    internal static class GameSceneCapture
    {
        private const string ActiveKey = "AzulonTask.Game.Capture.Active";
        private const double TimeoutSeconds = 480;

        private static bool _hooked;
        private static IEnumerator _script;
        private static float _waitUntil;
        private static Func<bool> _waitFor;
        private static float _waitForDeadline;
        private static GameModel _model;
        private static Camera _camera;
        private static Canvas _canvas;
        private static PackingStageView _stage;
        private static global::AzulonTask.UI.GameUiController _ui;
        private static int _failures;
        private static int _shot;

        private static string ShotsDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/Shots/Game"));

        static GameSceneCapture()
        {
            if (SessionState.GetBool(ActiveKey, false))
                Hook();
        }

        public static void Run()
        {
            GameSceneBuilder.Build();
            EditorSceneManager.OpenScene(GameSceneBuilder.ScenePath);
            var context = new SerializedObject(Object.FindAnyObjectByType<GameController>());
            context.FindProperty("_saveProgress").boolValue = false;
            context.ApplyModifiedPropertiesWithoutUndo();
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
            Application.logMessageReceived += OnLog;
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            if (stackTrace.Contains("UnityEditor.Search"))
                return;
            if (type is LogType.Error or LogType.Exception or LogType.Assert && !message.StartsWith("PLAYTEST"))
                _failures++;
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup > TimeoutSeconds)
            {
                Debug.LogError("PLAYTEST timed out");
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
                        Debug.LogError("PLAYTEST wait timed out");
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
                        _waitForDeadline = Time.time + 40f;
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
            Application.logMessageReceived -= OnLog;
            Debug.Log($"PLAYTEST finished with code {code}, failures {_failures}");
            EditorApplication.Exit(code);
        }

        private static IEnumerator Script()
        {
            ShaderUtil.allowAsyncCompilation = false;
            Directory.CreateDirectory(ShotsDir);
            yield return null;

            _model = Object.FindAnyObjectByType<GameController>().Model;
            _stage = Object.FindAnyObjectByType<PackingStageView>();
            _camera = _stage.Camera;
            _ui = Object.FindAnyObjectByType<global::AzulonTask.UI.GameUiController>();
            _canvas = _ui.GetComponent<Canvas>();
            _model.PhaseChanged += phase => Debug.Log($"PLAYTEST phase {phase} t={Time.time:F1} house {_model.HouseNumber}");
            _model.Delivered += receipt => Debug.Log($"PLAYTEST delivered {receipt.Lines.Count} items for {receipt.Total}");

            PackingCaptureSteps.WatchFrames();
            yield return 1f;
            Shot("arriving");

            for (var house = 1; house <= 3; house++)
            {
                yield return (Func<bool>)(() => _model.Phase == GamePhase.Packing);
                yield return 1.5f;
                Shot($"house{house}_pile");
                PackingCaptureSteps.LogFrames($"house{house} start");
                PackingCaptureSteps.LogPile($"house{house} pile");
                if (house == 1)
                {
                    var steps = PackingCaptureSteps.Interact(_camera, Shot);
                    while (steps.MoveNext())
                        yield return steps.Current;
                }

                var loaded = LoadSome(house == 1 ? 4 : 8);
                Debug.Log($"PLAYTEST house {house}: pile {_model.Pile.Count}, loaded {loaded}, cargo {_model.Cargo.Items.Count}");
                yield return 1.5f;
                Shot($"house{house}_loaded");
                if (house == 1)
                {
                    var stack = PackingCaptureSteps.StackPreview(_camera, Shot);
                    while (stack.MoveNext())
                        yield return stack.Current;
                }

                var hoverShot = 0;
                foreach (var target in HoverTargets())
                {
                    _ui.ItemCard.PointerOverride = _camera.WorldToScreenPoint(target.FootprintCentre);
                    _stage.RaiseHoverChanged(target.Definition);
                    yield return 0.6f;
                    CheckTooltipClear(target);
                    Shot($"house{house}_tooltip{++hoverShot}");
                    _stage.RaiseHoverChanged(null);
                    yield return 0.3f;
                }

                _ui.ItemCard.PointerOverride = null;

                Press("Deliver");
                PackingCaptureSteps.RecordRide(control: house == 2);
                yield return 1f;
                Shot($"house{house}_departing");
                yield return 1.2f;
                PackingCaptureSteps.LogRide($"house{house} driving");
                if (house == 1)
                    Shot($"house{house}_driving");
                yield return (Func<bool>)(() => _model.Phase == GamePhase.Summary);
                yield return Shown("NextHouse");
                yield return 0.5f;
                Shot($"house{house}_receipt");

                if (house == 2)
                {
                    if (!_model.HasNextUpgrade)
                    {
                        Debug.LogWarning("PLAYTEST van is already fully upgraded (saved progress); skipping Buy");
                    }
                    else
                    {
                        _model.Wallet.Add(_model.NextUpgrade.Price + 100);
                        var before = _model.Cargo.Size;
                        yield return Shown("Buy");
                        Shot("house2_upgrade_offer");
                        Press("Buy");
                        yield return 1.5f;
                        Debug.Log($"PLAYTEST upgrade {before} -> {_model.Cargo.Size}");
                        if (_model.Cargo.Size == before)
                        {
                            Debug.LogError("PLAYTEST upgrade did not change the van");
                            _failures++;
                        }

                        Shot("house2_upgraded");
                    }
                }

                if (house < 3)
                {
                    PackingCaptureSteps.WatchFrames();
                    var click = System.Diagnostics.Stopwatch.StartNew();
                    Press("NextHouse");
                    click.Stop();
                    PackingCaptureSteps.TimePileSpawn(click);
                }
            }

            Debug.Log($"PLAYTEST done: houses {_model.HousesDelivered}, coins {_model.Wallet.Coins}");
        }

        private static List<PackingItemView> HoverTargets()
        {
            var pile = new List<PackingItemView>();
            foreach (var item in Object.FindObjectsByType<PackingItemView>(FindObjectsSortMode.None))
            {
                if (item.State == PackingItemState.Pile && _camera.WorldToViewportPoint(item.FootprintCentre).z > 0f)
                    pile.Add(item);
            }

            var targets = new List<PackingItemView>();
            if (pile.Count == 0)
                return targets;
            pile.Sort((a, b) => b.Definition.Rules.Count.CompareTo(a.Definition.Rules.Count));
            targets.Add(pile[0]);
            var corner = new Vector2(Screen.width, 0f);
            pile.Sort((a, b) => Vector2.Distance(_camera.WorldToScreenPoint(a.FootprintCentre), corner)
                .CompareTo(Vector2.Distance(_camera.WorldToScreenPoint(b.FootprintCentre), corner)));
            if (pile[0] != targets[0])
                targets.Add(pile[0]);
            return targets;
        }

        private static void CheckTooltipClear(PackingItemView target)
        {
            var card = _ui.ItemCard.Panel;
            if (!card.gameObject.activeInHierarchy)
            {
                Debug.LogError("PLAYTEST tooltip is not shown on hover");
                _failures++;
                return;
            }

            var corners = new Vector3[4];
            card.GetWorldCorners(corners);
            var cardRect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);

            var renderers = target.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
            var itemRect = ScreenRect(bounds.min, bounds.max, false);
            var vanRect = ScreenRect(Vector3.zero, _model.Cargo.Size, true);

            Debug.Log($"PLAYTEST tooltip {cardRect} item {target.Definition.Id} {itemRect} van {vanRect} screen {Screen.width}x{Screen.height}");
            if (cardRect.Overlaps(itemRect))
            {
                Debug.LogError("PLAYTEST tooltip covers the hovered item");
                _failures++;
            }

            if (cardRect.Overlaps(vanRect))
            {
                Debug.LogError("PLAYTEST tooltip covers the van");
                _failures++;
            }
        }

        private static Rect ScreenRect(Vector3 min, Vector3 max, bool cells)
        {
            var lo = new Vector2(float.MaxValue, float.MaxValue);
            var hi = new Vector2(float.MinValue, float.MinValue);
            for (var i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                var world = cells ? _stage.CargoBay.CellToWorld(corner) : corner;
                var screen = (Vector2)_camera.WorldToScreenPoint(world);
                lo = Vector2.Min(lo, screen);
                hi = Vector2.Max(hi, screen);
            }

            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }

        private static Func<bool> Shown(string name) => () => Find(name) != null;

        private static Button Find(string name)
        {
            foreach (var button in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (button.name == name && button.IsInteractable())
                    return button;
            }

            return null;
        }

        private static int LoadSome(int count)
        {
            var loaded = 0;
            foreach (var item in new List<PileItemModel>(_model.Pile))
            {
                if (loaded >= count)
                    break;
                if (TryLoadAnywhere(item))
                    loaded++;
            }

            return loaded;
        }

        private static bool TryLoadAnywhere(PileItemModel item)
        {
            var size = _model.Cargo.Size;
            foreach (var rotated in new[] { false, true })
            for (var z = 0; z < size.z; z++)
            for (var x = 0; x < size.x; x++)
            {
                if (_model.TryLoad(item, new Vector2Int(x, z), rotated, out _))
                    return true;
            }

            return false;
        }

        private static void Press(string name)
        {
            var button = Find(name);
            if (button == null)
            {
                Debug.LogError($"PLAYTEST no active button {name} (phase {_model.Phase})");
                return;
            }

            button.onClick.Invoke();
            Debug.Log($"PLAYTEST pressed {name}");
        }

        private static void Shot(string name)
        {
            var (mode, worldCamera, distance) = (_canvas.renderMode, _canvas.worldCamera, _canvas.planeDistance);
            var height = Mathf.RoundToInt(1600f * Screen.height / Mathf.Max(1, Screen.width));
            var target = new RenderTexture(1600, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _camera.targetTexture = target;
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _camera;
            _canvas.planeDistance = _camera.nearClipPlane + 0.05f;
            Canvas.ForceUpdateCanvases();
            _camera.Render();

            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;

            _camera.targetTexture = null;
            (_canvas.renderMode, _canvas.worldCamera, _canvas.planeDistance) = (mode, worldCamera, distance);
            var path = Path.Combine(ShotsDir, $"{++_shot:00}_{name}.png");
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            target.Release();
            Object.DestroyImmediate(target);
            Debug.Log($"PLAYTEST shot {path}");
        }
    }
}

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using AzulonTask.App;
using AzulonTask.Cargo;
using AzulonTask.Economy;
using AzulonTask.Items;
using AzulonTask.Items.Rules;
using AzulonTask.Packing;
using AzulonTask.Game;
using AzulonTask.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace AzulonTask.Editor.Game
{
    [InitializeOnLoad]
    internal static class GameVideoCapture
    {
        private const string ActiveKey = "AzulonTask.Game.Video.Active";
        private const string OutKey = "AzulonTask.Game.Video.Out";
        private const string FfmpegKey = "AzulonTask.Game.Video.Ffmpeg";
        private const string SeedKey = "AzulonTask.Game.Video.Seed";
        private const string LayoutKey = "AzulonTask.Game.Video.Layout";
        private const string SecondsKey = "AzulonTask.Game.Video.Seconds";
        private const int Width = 3840;
        private const int Height = 2160;
        private const int Fps = 60;
        private const int UiLayer = 5;
        private const int DefaultSeed = 664;
        private const double TimeoutSeconds = 3600;

        private const float Px = Height / 1080f;

        private static bool _hooked;
        private static bool _installed;
        private static bool _finished;
        private static int _lastFrame = -1;
        private static int _renders;
        private static readonly Stack<IEnumerator> Script = new();

        private static GameModel _model;
        private static PackingStageView _stage;
        private static PackingView _view;
        private static Camera _camera;
        private static Camera _uiCamera;
        private static Canvas _canvas;
        private static DeliveryController _director;
        private static global::AzulonTask.UI.GameUiController _ui;
        private static RenderTexture _target;
        private static RenderTexture _resolved;
        private static VideoHand _hand;
        private static ItemModel _tooltip;
        private static int _tooltipHidden = 99;
        private static Vector2 _tooltipAt;
        private static bool? _carryTurn;

        private static Process _ffmpeg;
        private static Thread _writer;
        private static readonly BlockingCollection<byte[]> Frames = new(12);
        private static readonly ConcurrentBag<byte[]> Spare = new();
        private static volatile string _writerError;
        private static bool _recording;
        private static long _framesWritten;
        private static long _framesLost;
        private static int _seed;
        private static int _layout;
        private static float _maxSeconds;
        private static StreamWriter _beats;

        static GameVideoCapture()
        {
            if (SessionState.GetBool(ActiveKey, false))
                Hook();
        }

        public static void Run()
        {
            var output = Path.GetFullPath(Argument("-videoOut", Path.Combine(Application.dataPath, "../Logs/Video/gameplay.mp4")));
            SessionState.SetString(OutKey, output);
            SessionState.SetString(FfmpegKey, Argument("-ffmpeg", File.Exists("/opt/homebrew/bin/ffmpeg") ? "/opt/homebrew/bin/ffmpeg" : "ffmpeg"));
            SessionState.SetInt(SeedKey, int.Parse(Argument("-videoSeed", DefaultSeed.ToString())));
            SessionState.SetInt(LayoutKey, int.Parse(Argument("-videoLayout", "1")));
            SessionState.SetFloat(SecondsKey, float.Parse(Argument("-videoSeconds", "0")));

            GameSceneBuilder.Build();
            EditorSceneManager.OpenScene(GameSceneBuilder.ScenePath);
            var context = new SerializedObject(Object.FindAnyObjectByType<GameController>());
            context.FindProperty("_saveProgress").boolValue = false;
            context.FindProperty("_seed").intValue = SessionState.GetInt(SeedKey, DefaultSeed);
            context.ApplyModifiedPropertiesWithoutUndo();
            StageForVideo(Object.FindAnyObjectByType<DeliveryController>());

            PlayModeWindow.SetCustomRenderingResolution(Width, Height, "Video");
            SessionState.SetBool(ActiveKey, true);
            Hook();
            EditorApplication.isPlaying = true;
        }

        public static void FindSeeds()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(Content.ContentPaths.GameConfig);
            var found = new List<(float score, string text)>();
            for (var seed = 1; seed <= 4000; seed++)
            {
                var generator = new PileGenerator(config.Catalogue, config.Pile, seed);
                var small = config.VanUpgrades.Get(0).Size;
                var first = LoadPlan.Solve(small, generator.Generate(small, 0), config.Payout, 6000);
                if (first == null || first.Steps.Count > 9 || first.Steps.Count < 7 || !first.HasHeavyLowItem)
                    continue;
                if (first.Pay < config.VanUpgrades.Get(1).Price + config.VanUpgrades.Get(2).Price)
                    continue;
                var big = config.VanUpgrades.Get(2).Size;
                var second = LoadPlan.Solve(big, generator.Generate(big, 1), config.Payout, 6000);
                if (second == null || second.Steps.Count > 15)
                    continue;
                var kinds = first.Steps.Concat(second.Steps).Select(s => s.Item).Distinct().Count();
                found.Add((kinds * 2f - second.Steps.Count, $"SEED {seed}: pay {first.Pay}, kinds {kinds}\n  1: {first}\n  2: {second}"));
            }

            Debug.Log($"SEEDS {found.Count}\n" + string.Join("\n", found.OrderByDescending(f => f.score).Take(15).Select(f => f.text)));
            EditorApplication.Exit(0);
        }

        private static void StageForVideo(DeliveryController director)
        {
            var serialized = new SerializedObject(director);
            serialized.FindProperty("_driveSpeed").floatValue = 6f;
            serialized.FindProperty("_settleDelay").floatValue = 0.12f;
            serialized.FindProperty("_toPackingBlend").floatValue = 1.15f;
            serialized.FindProperty("_toOverviewBlend").floatValue = 0f;
            serialized.FindProperty("_packingMargin").vector2Value = new Vector2(0.06f, 0.07f);
            serialized.FindProperty("_packingScreenShift").vector2Value = new Vector2(0.06f, -0.05f);
            serialized.FindProperty("_overviewOffset").vector3Value = new Vector3(7.4f, 3.9f, 6.3f);
            serialized.FindProperty("_overviewLook").vector3Value = new Vector3(-2.7f, 1.25f, 2.7f);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static string Argument(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, name);
            return index >= 0 && index < args.Length - 1 ? args[index + 1] : fallback;
        }

        private static void Hook()
        {
            if (_hooked)
                return;
            _hooked = true;
            EditorApplication.update += Watch;
            RenderPipelineManager.endCameraRendering += OnCameraRendered;
        }

        private static void Watch()
        {
            if (EditorApplication.timeSinceStartup > TimeoutSeconds)
            {
                Debug.LogError("VIDEO timed out");
                Finish(2);
                return;
            }

            if (!EditorApplication.isPlaying || _installed)
                return;
            _installed = true;
            Time.captureFramerate = Fps;
            Time.fixedDeltaTime = 1f / (Fps * 2);

            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var systems = loop.subSystemList.ToList();
            systems.Insert(0, new PlayerLoopSystem { type = typeof(GameVideoCapture), updateDelegate = Step });
            loop.subSystemList = systems.ToArray();
            PlayerLoop.SetPlayerLoop(loop);
        }

        private static void OnCameraRendered(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera)
                _renders++;
        }

        private static void Step()
        {
            if (_finished || !EditorApplication.isPlaying || Time.frameCount == _lastFrame)
                return;

            try
            {
                if (_recording)
                {
                    if (Time.frameCount != _lastFrame + 1 || _renders != 1)
                    {
                        _framesLost++;
                        Debug.LogError($"VIDEO frame {Time.frameCount} after {_lastFrame}: rendered {_renders} times");
                    }

                    WriteFrame();
                }

                _lastFrame = Time.frameCount;
                _renders = 0;
                Advance();
                if (_ui)
                {
                    _ui.Tick(Time.deltaTime);
                    PlaceTooltip();
                    _hand?.Tick(Time.deltaTime);
                }

                if (_maxSeconds > 0f && _framesWritten > _maxSeconds * Fps)
                    Finish(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish(1);
            }
        }

        private static void Advance()
        {
            if (Script.Count == 0)
                Script.Push(Play());
            while (true)
            {
                if (Script.Peek().MoveNext())
                {
                    if (Script.Peek().Current is not IEnumerator nested)
                        return;
                    Script.Push(nested);
                    continue;
                }

                Script.Pop();
                if (Script.Count > 0)
                    continue;
                Finish(0);
                return;
            }
        }

        private static IEnumerator Wait(float seconds)
        {
            for (var frames = Mathf.RoundToInt(seconds * Fps); frames > 0; frames--)
                yield return null;
        }

        private static IEnumerator Until(Func<bool> condition, string what)
        {
            for (var frames = 0; !condition(); frames++)
            {
                if (frames > 40 * Fps)
                    throw new TimeoutException($"Waited too long for {what}");
                yield return null;
            }
        }

        private static IEnumerator Play()
        {
            Setup();
            var van = _camera.transform;
            var start = van.position.x;
            yield return Until(() => van.position.x - start > 4.6f, "the van to drive");
            StartRecording();
            Beat("start");

            yield return House(1, new Pace(0.46f, 0.62f, 0.13f, 0.05f), showRefusal: true);
            yield return Deliver();

            yield return Until(() => Find("Buy") != null, "the upgrade button");
            yield return Wait(0.35f);
            for (var i = 0; i < 2 && _model.CanBuyUpgrade; i++)
            {
                yield return Click("Buy", 0.6f);
                Beat($"bought {_model.CurrentCargoLevel.Name}");
                yield return Wait(0.95f);
            }

            SetDirector("_toChaseBlend", 0f);
            yield return Click("NextHouse", 0.5f);
            _hand.Hide();
            SetDirector("_toChaseBlend", 1.1f);
            LayOut(_layout + 1);

            yield return House(2, new Pace(0.32f, 0.44f, 0.06f, 0.02f), showRefusal: false);
            yield return Deliver();
            yield return Wait(1.9f);
            Beat("end");
            Debug.Log($"VIDEO done: houses {_model.HousesDelivered}, coins {_model.Wallet.Coins}, last grade {_model.LastReceipt.Grade}");
        }

        private static void Setup()
        {
            ShaderUtil.allowAsyncCompilation = false;
            _seed = SessionState.GetInt(SeedKey, DefaultSeed);
            _layout = SessionState.GetInt(LayoutKey, 1);
            _maxSeconds = SessionState.GetFloat(SecondsKey, 0f);
            _model = Object.FindAnyObjectByType<GameController>().Model;
            _stage = Object.FindAnyObjectByType<PackingStageView>();
            _view = Object.FindAnyObjectByType<PackingView>();
            _director = Object.FindAnyObjectByType<DeliveryController>();
            _camera = _stage.Camera;
            _ui = Object.FindAnyObjectByType<global::AzulonTask.UI.GameUiController>();
            _canvas = _ui.GetComponent<Canvas>();
            _view.ReadInput = false;
            _ui.enabled = false;

            QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, "PC"));
            var pipeline = new SerializedObject(GraphicsSettings.currentRenderPipeline);
            pipeline.FindProperty("m_MSAA").intValue = 4;
            pipeline.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
            pipeline.ApplyModifiedPropertiesWithoutUndo();

            _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _camera.targetTexture = _target;
            _camera.allowMSAA = true;
            _resolved = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32);

            _uiCamera = BuildUiCamera();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _uiCamera;
            _canvas.planeDistance = 1f;
            foreach (var child in _canvas.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = UiLayer;
            _hand = new VideoHand(_canvas, _uiCamera, new Vector2(Width * 0.62f, Height * 0.42f));
            LayOut(_layout);
            Debug.Log($"VIDEO screen {Screen.width}x{Screen.height}, camera {_camera.pixelWidth}x{_camera.pixelHeight}, " +
                      $"canvas scale {_canvas.scaleFactor}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
        }

        private static Camera BuildUiCamera()
        {
            var baseData = _camera.GetComponent("UniversalAdditionalCameraData");
            var camera = new GameObject("Video UI Camera").AddComponent<Camera>();
            camera.cullingMask = 1 << UiLayer;
            camera.clearFlags = CameraClearFlags.Depth;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 10f;
            camera.targetTexture = _target;
            _camera.cullingMask &= ~(1 << UiLayer);
            var overlay = new SerializedObject(camera.gameObject.AddComponent(baseData.GetType()));
            overlay.FindProperty("m_CameraType").intValue = 1;
            overlay.FindProperty("m_RenderPostProcessing").boolValue = false;
            overlay.ApplyModifiedPropertiesWithoutUndo();
            var stack = new SerializedObject(baseData);
            var cameras = stack.FindProperty("m_Cameras");
            cameras.arraySize = 1;
            cameras.GetArrayElementAtIndex(0).objectReferenceValue = camera;
            stack.ApplyModifiedPropertiesWithoutUndo();
            return camera;
        }

        private static void LayOut(int layout)
        {
            UnityEngine.Random.InitState(layout);
            var pile = _view.Items.Where(i => i.State == PackingItemState.Pile).ToList();
            if (pile.Count > 0)
                _view.Pile.Settle(pile, _stage.CargoBay.CellSize);
        }

        private static void SetDirector(string field, float value) =>
            typeof(DeliveryController).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_director, value);

        private readonly struct Pace
        {
            public readonly float Reach;
            public readonly float Carry;
            public readonly float Settle;
            public readonly float After;

            public Pace(float reach, float carry, float settle, float after)
            {
                Reach = reach;
                Carry = carry;
                Settle = settle;
                After = after;
            }
        }

        private static IEnumerator House(int number, Pace pace, bool showRefusal)
        {
            yield return Until(() => _model.Phase == GamePhase.Packing, "packing");
            Beat($"house {number} packing");
            var plan = LoadPlan.Solve(_model.Cargo.Size, _model.Pile.Select(p => p.Definition).ToList(), _ui.Context.Config.Payout, 6000)
                       ?? throw new InvalidOperationException("No full load for this pile: pick another seed");
            Debug.Log($"VIDEO plan {number}: {plan}");
            _hand.Show();
            yield return Wait(0.12f);

            var moves = OrderMoves(plan, showRefusal) ?? throw new InvalidOperationException("No order of drops keeps every spot in view");
            var first = true;
            foreach (var move in moves)
            {
                var step = move.Step;
                var dropAt = move.DropAt;
                var refuseAt = move.RefuseAt;
                var item = FindInPile(step.Item, out var grabAt);
                yield return MoveTo(grabAt, pace.Reach);
                if (first && number == 1)
                {
                    _tooltip = step.Item;
                    _ui.ItemCard.Show(step.Item);
                    yield return Wait(0.75f);
                    _tooltip = null;
                    first = false;
                }

                if (!_view.Controller.Press(Ray(_hand.Position)) || _view.Controller.Held != item)
                {
                    Debug.LogWarning($"VIDEO grabbed {_view.Controller.Held} instead of {item}");
                    _view.Controller.Cancel();
                    _view.Controller.Grab(item, Ray(_hand.Position));
                }

                _hand.Grab();
                Beat($"grab {step.Item.Id}");
                yield return Wait(0.05f);

                if (refuseAt.HasValue)
                {
                    yield return MoveTo(refuseAt.Value, pace.Carry, step.Rotated);
                    Beat("refused");
                    yield return Wait(0.45f);
                    yield return MoveTo(refuseAt.Value + new Vector2(16f, -12f) * Px, 0.3f);
                    yield return Wait(0.4f);
                    Beat("refused end");
                }

                _carryTurn = step.Rotated;
                yield return MoveTo(dropAt, refuseAt.HasValue ? 0.5f : pace.Carry, step.Rotated);
                _carryTurn = null;
                yield return Wait(pace.Settle);
                var onSpot = _view.Controller.TryGetPreview(out var preview) && preview.IsValid && preview.Origin == step.Origin && preview.Rotated == step.Rotated;
                if (!onSpot)
                    Debug.LogError($"VIDEO {step} would land at {preview.Origin} valid {preview.IsValid} rotated {preview.Rotated}");
                _view.Controller.Release();
                _hand.Open();
                Beat($"drop {step}");
                yield return Wait(pace.After);
            }
        }

        private sealed class Move
        {
            public LoadPlan.Step Step;
            public Vector2 DropAt;
            public Vector2? RefuseAt;
        }

        private static List<Move> OrderMoves(LoadPlan plan, bool showRefusal)
        {
            var moves = new List<Move>();
            var left = new List<LoadPlan.Step>(plan.Steps);
            while (left.Count > 0)
            {
                Move found = null;
                foreach (var step in left.OrderByDescending(s => showRefusal && s.IsHeavyLow).ThenByDescending(s => s.Origin.y * 1.1f - s.Origin.z - s.Size.z * 0.5f - s.Origin.x * 0.1f))
                {
                    var cargo = new CargoModel(_model.Cargo.Size);
                    var stands = true;
                    foreach (var other in left.Where(s => s != step))
                    {
                        stands &= other.CanDropNow(cargo);
                        if (!stands)
                            break;
                        cargo.Place(cargo.Evaluate(other.Item, new Vector2Int(other.Origin.x, other.Origin.z), other.Rotated));
                    }

                    if (!stands || !step.CanDropNow(cargo) || !TryAim(cargo, step.Item, step.Rotated, p => p.IsValid && p.Origin == step.Origin,
                            step.Origin + (Vector3)step.Size * 0.5f, out var dropAt))
                        continue;
                    Vector2? refuseAt = null;
                    if (showRefusal && step.IsHeavyLow)
                    {
                        if (!TryAim(cargo, step.Item, step.Rotated, p => !p.IsValid && p.Origin.y > 0 && p.Origin.y + p.Size.y <= cargo.Size.y,
                                new Vector3(cargo.Size.x, 0f, cargo.Size.z * 0.5f), out var bad) || bad.x < Width * 0.2f)
                            continue;
                        refuseAt = bad;
                        showRefusal = false;
                    }

                    found = new Move { Step = step, DropAt = dropAt, RefuseAt = refuseAt };
                    break;
                }

                if (found == null)
                {
                    Debug.LogError("VIDEO cannot aim at any of: " + string.Join(", ", left));
                    return null;
                }

                left.Remove(found.Step);
                moves.Insert(0, found);
            }

            return moves;
        }

        private static PackingItemView FindInPile(ItemModel definition, out Vector2 at)
        {
            var items = _view.Items.Where(i => i.State == PackingItemState.Pile && i.Definition == definition)
                .OrderBy(i => Vector2.Distance(Project(i.FootprintCentre), _hand.Position)).ToList();
            foreach (var item in items)
            {
                var height = definition.Size.y * _stage.CargoBay.CellSize;
                foreach (var share in new[] { 0.45f, 0.6f, 0.3f, 0.15f, 0.75f, 0.9f, 0.02f })
                foreach (var side in new[] { 0f, -26f, 26f, -50f, 50f })
                {
                    at = Project(item.FootprintCentre + Vector3.up * (height * share)) + new Vector2(side * Px, 0f);
                    if (at.x < Width * 0.02f || at.x > Width * 0.98f || at.y < Height * 0.02f || at.y > Height * 0.9f)
                        continue;
                    if (ItemPicker.Pick(Ray(at), i => i.State is PackingItemState.Pile or PackingItemState.InVan) == item)
                        return item;
                }
            }

            Debug.LogWarning($"VIDEO {definition.Id} is not in clear view");
            at = Project(items[0].FootprintCentre);
            return items[0];
        }

        private static bool TryAim(CargoModel cargo, ItemModel definition, bool rotated, Func<PlacementResult, bool> wanted, Vector3 nearCell, out Vector2 at)
        {
            var bay = _stage.CargoBay;
            var size = CargoModel.RotatedSize(definition.Size, rotated);
            var best = float.MaxValue;
            at = default;

            bool Lands(Vector2 screen, out PlacementResult result, out Vector3 hit) =>
                TryPreview(cargo, definition, rotated, screen, out result, out hit) && wanted(result);

            for (var x = 0.25f; x < cargo.Size.x; x += 0.25f)
            for (var z = 0.25f; z < cargo.Size.z; z += 0.25f)
            for (var y = 0; y < cargo.Size.y; y++)
            {
                var screen = Project(bay.CellToWorld(new Vector3(x, y, z)));
                if (!Lands(screen, out var result, out var hit))
                    continue;
                var middle = new Vector2(result.Origin.x + size.x * 0.5f, result.Origin.z + size.z * 0.5f);
                var distance = Vector2.Distance(new Vector2(hit.x, hit.z), middle) + 0.5f * Vector2.Distance(middle, new Vector2(nearCell.x, nearCell.z));
                if (distance >= best)
                    continue;
                var room = 7f * Px;
                if (!Lands(screen + Vector2.left * room, out _, out _) || !Lands(screen + Vector2.right * room, out _, out _)
                    || !Lands(screen + Vector2.up * room, out _, out _) || !Lands(screen + Vector2.down * room, out _, out _))
                    continue;
                best = distance;
                at = screen;
            }

            return best < float.MaxValue;
        }

        private static bool TryPreview(CargoModel cargo, ItemModel definition, bool rotated, Vector2 screen, out PlacementResult result, out Vector3 hit)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var ray = typeof(PackingController).GetField("_ray", hidden)!;
            var point = typeof(PackingController).GetMethod("TryPointIntoVan", hidden)!;
            var keep = ray.GetValue(_view.Controller);
            ray.SetValue(_view.Controller, Ray(screen));
            var arguments = new object[] { _stage.CargoBay, cargo, null };
            var over = (bool)point.Invoke(_view.Controller, arguments);
            ray.SetValue(_view.Controller, keep);
            result = default;
            hit = (Vector3)arguments[2];
            if (!over)
                return false;
            var size = CargoModel.RotatedSize(definition.Size, rotated);
            result = cargo.Evaluate(definition, new Vector2Int(
                Mathf.Clamp(Mathf.RoundToInt(hit.x - size.x * 0.5f), 0, Mathf.Max(0, cargo.Size.x - size.x)),
                Mathf.Clamp(Mathf.RoundToInt(hit.z - size.z * 0.5f), 0, Mathf.Max(0, cargo.Size.z - size.z))), rotated);
            return true;
        }

        private static float ChooseBend(Vector2 to, bool? rotated)
        {
            const float natural = 0.09f;
            var held = _view.Controller.Held;
            if (held == null || !rotated.HasValue)
                return natural;
            var best = natural;
            var fewest = int.MaxValue;
            foreach (var bend in new[] { natural, 0f, 0.16f, -natural, 0.24f, -0.16f, 0.32f, -0.24f, -0.32f })
            {
                var refused = 0;
                for (var i = 1; i < 40; i++)
                    if (TryPreview(_model.Cargo, held.Definition, rotated.Value, VideoHand.PathPoint(_hand.Position, to, bend, i / 40f), out var result, out _) && !result.IsValid)
                        refused++;
                if (refused >= fewest)
                    continue;
                fewest = refused;
                best = bend;
            }

            return best;
        }

        private static IEnumerator MoveTo(Vector2 to, float seconds, bool? rotated = null)
        {
            var distance = Vector2.Distance(_hand.Position, to) / Px;
            seconds *= Mathf.Lerp(0.72f, 1.2f, Mathf.InverseLerp(60f, 1000f, distance));
            var frames = Mathf.Max(6, Mathf.RoundToInt(seconds * Fps));
            _hand.Glide(to, frames, ChooseBend(to, rotated));
            for (var frame = 1; frame <= frames; frame++)
            {
                yield return null;
                if (rotated.HasValue && frame == Mathf.RoundToInt(frames * 0.35f) && HeldRotated != rotated.Value)
                    _view.Controller.Rotate();
            }
        }

        private static bool HeldRotated =>
            (bool)typeof(PackingController).GetField("_rotated", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_view.Controller);

        private static IEnumerator Deliver()
        {
            yield return Wait(0.3f);
            Beat("deliver");
            yield return Click("Deliver", 0.55f);
            _hand.Hide();
            Beat("departing");
            yield return Until(() => _model.Phase == GamePhase.Summary, "the summary");
            Beat("summary");
            yield return Until(() => Find("NextHouse") != null, "the next house button");
            Beat("receipt done");
        }

        private static IEnumerator Click(string name, float seconds)
        {
            _view.Controller.ClearHover();
            var button = Find(name);
            if (button == null)
                throw new InvalidOperationException($"No active button {name}");
            _hand.Show();
            var rect = (RectTransform)button.transform;
            var centre = RectTransformUtility.WorldToScreenPoint(_uiCamera, rect.TransformPoint(rect.rect.center + new Vector2(rect.rect.width * 0.12f, -rect.rect.height * 0.1f)));
            yield return MoveTo(centre, seconds);
            _hand.Press();
            var scale = rect.localScale;
            yield return Wait(0.05f);
            rect.localScale = scale * 0.95f;
            yield return Wait(0.07f);
            rect.localScale = scale;
            button.onClick.Invoke();
        }

        private static Button Find(string name) => Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .FirstOrDefault(b => b.name == name && b.IsInteractable());

        private static Ray Ray(Vector2 screen) => _camera.ScreenPointToRay(screen);

        private static Vector2 Project(Vector3 world) => _camera.WorldToScreenPoint(world);

        private static void PlaceTooltip()
        {
            var card = _ui.ItemCard;
            var panel = card.Panel;
            if (_tooltip == null)
            {
                card.Hide();
                panel.anchoredPosition = ++_tooltipHidden > 8 ? Vector2.one * -5000f : _tooltipAt;
                return;
            }

            _tooltipHidden = 0;
            var pointer = _hand.Position / _canvas.scaleFactor;
            var size = panel.rect.size;
            const float gap = 105f;
            var x = pointer.x + gap + size.x < Width / _canvas.scaleFactor - 24f ? pointer.x + gap : pointer.x - gap - size.x;
            panel.anchoredPosition = _tooltipAt = new Vector2(x, pointer.y - size.y * 0.3f);
        }

        private sealed class VideoHand
        {
            private const int Poses = 9;
            private const int TextureSize = 256;
            private readonly Canvas _canvas;
            private readonly Camera _camera;
            private readonly RectTransform _rect;
            private readonly RawImage _image;
            private readonly Texture2D[] _poses = new Texture2D[Poses];

            private Vector2 _from;
            private Vector2 _to;
            private Vector2 _startVelocity;
            private Vector2 _bend;
            private Vector2 _velocity;
            private Vector2 _base;
            private int _frames = 1;
            private int _frame = 1;
            private float _closed;
            private float _closedGoal;
            private float _press;
            private float _alpha;
            private float _alphaGoal;
            private float _time;
            private float _tilt;

            public VideoHand(Canvas canvas, Camera camera, Vector2 position)
            {
                _canvas = canvas;
                _camera = camera;
                Position = _base = _from = _to = position;
                for (var i = 0; i < Poses; i++)
                    _poses[i] = Draw(i / (Poses - 1f));
                var go = new GameObject("Video Hand", typeof(RectTransform), typeof(RawImage)) { layer = UiLayer };
                _rect = (RectTransform)go.transform;
                _rect.SetParent(canvas.transform, false);
                _rect.sizeDelta = Vector2.one * 78f;
                _rect.pivot = new Vector2(0.47f, 0.7f);
                _image = go.GetComponent<RawImage>();
                _image.raycastTarget = false;
                Apply();
            }

            public Vector2 Position { get; private set; }

            public void Show() => _alphaGoal = 1f;
            public void Hide() => _alphaGoal = 0f;
            public void Grab() => (_closedGoal, _press) = (1f, 1f);
            public void Open() => _closedGoal = 0f;
            public void Press() => _press = 1f;

            public void Glide(Vector2 to, int frames, float bend)
            {
                _from = _base;
                _to = to;
                _startVelocity = _velocity * frames;
                _frames = frames;
                _frame = 0;
                _bend = Bend(_from, to, bend);
            }

            public static Vector2 PathPoint(Vector2 from, Vector2 to, float bend, float t) =>
                from + (to - from) * Reach(t) + Bend(from, to, bend) * Bow(t);

            private static Vector2 Bend(Vector2 from, Vector2 to, float bend)
            {
                var way = to - from;
                var side = new Vector2(-way.y, way.x).normalized;
                if (side.y < 0f)
                    side = -side;
                return side * (way.magnitude * bend);
            }

            private static float Reach(float t) => t * t * t * (10f - 15f * t + 6f * t * t);

            private static float Bow(float t) => 16f * t * t * (1f - t) * (1f - t);

            public void Tick(float deltaTime)
            {
                var before = _base;
                if (_frame < _frames)
                {
                    _frame++;
                    var t = _frame / (float)_frames;
                    var carry = t - t * t * t * (6f - 8f * t + 3f * t * t);
                    _base = _from + (_to - _from) * Reach(t) + _startVelocity * carry + _bend * Bow(t);
                }

                _velocity = _base - before;
                _time += deltaTime;
                var drift = new Vector2(Mathf.PerlinNoise(_time * 0.9f, 3.1f) - 0.5f, Mathf.PerlinNoise(7.7f, _time * 0.8f) - 0.5f) * (7f * Px);
                Position = _base + drift;

                _closed = Mathf.MoveTowards(_closed, _closedGoal, deltaTime / 0.09f);
                _press = Mathf.MoveTowards(_press, 0f, deltaTime / 0.2f);
                _alpha = Mathf.MoveTowards(_alpha, _alphaGoal, deltaTime / 0.18f);
                var lean = Mathf.Clamp(-_velocity.x / Px * 0.55f, -11f, 11f);
                _tilt = Mathf.Lerp(_tilt, lean, 1f - Mathf.Exp(-9f * deltaTime));
                Apply();
                Feed();
            }

            private void Feed()
            {
                if (_view == null || _view.Controller == null)
                    return;
                GameVideoCapture._ui.ItemCard.PointerOverride = Position;
                if (_model.Phase != GamePhase.Packing || _alphaGoal <= 0f)
                    return;
                if (_view.Controller.IsHolding)
                {
                    if (_carryTurn is not { } turn || !TryPreview(_model.Cargo, _view.Controller.Held.Definition, turn, Position, out var landing, out _) || landing.IsValid)
                        _view.Controller.Point(Ray(Position));
                }
                else if (!OverButton())
                    _view.Controller.Point(Ray(Position));
                else
                    _view.Controller.ClearHover();
            }

            private bool OverButton()
            {
                var panel = GameVideoCapture._ui.Packing.Panel;
                return panel != null && RectTransformUtility.RectangleContainsScreenPoint(panel, Position, _camera);
            }

            private void Apply()
            {
                var canvasRect = (RectTransform)_canvas.transform;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Position, _camera, out var local))
                    _rect.localPosition = new Vector3(local.x, local.y, 0f);
                _image.texture = _poses[Mathf.RoundToInt(_closed * (Poses - 1))];
                _image.color = new Color(1f, 1f, 1f, _alpha);
                _rect.localScale = Vector3.one * ((1f - 0.13f * Mathf.Sin(_press * Mathf.PI)) * Mathf.Lerp(0.7f, 1f, _alpha));
                _rect.localRotation = Quaternion.Euler(0f, 0f, 10f + _tilt);
                _rect.SetAsLastSibling();
            }

            private static Texture2D Draw(float closed)
            {
                var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color[TextureSize * TextureSize];
                var ink = new Color(0.17f, 0.14f, 0.22f);
                for (var y = 0; y < TextureSize; y++)
                for (var x = 0; x < TextureSize; x++)
                {
                    var p = new Vector2((x + 0.5f) / TextureSize, (y + 0.5f) / TextureSize);
                    const float soft = 0.006f;
                    const float line = 0.03f;
                    var d = Shape(p, closed);
                    var fill = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-soft, soft, d));
                    var body = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(line - soft, line + soft, d));
                    var shadow = 0.28f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.075f, Shape(p + new Vector2(-0.012f, 0.03f), closed))));
                    var white = Color.Lerp(new Color(0.86f, 0.87f, 0.93f), Color.white, Mathf.InverseLerp(0.12f, 0.45f, p.y));
                    var colour = Color.Lerp(ink, white, fill);
                    var alpha = body + shadow * (1f - body);
                    colour = Color.Lerp(ink, colour, alpha > 0f ? body / alpha : 0f);
                    colour.a = alpha;
                    pixels[y * TextureSize + x] = colour;
                }

                texture.SetPixels(pixels);
                texture.Apply(true);
                return texture;
            }

            private static float Shape(Vector2 p, float closed)
            {
                var palm = Box(p - new Vector2(0.52f, 0.36f), new Vector2(0.185f, 0.16f), 0.13f);
                var d = palm;
                for (var i = 0; i < 4; i++)
                {
                    var foot = new Vector2(0.375f + i * 0.097f, 0.42f);
                    var spread = (i - 1.5f) * 0.02f;
                    var open = new Vector2(foot.x + spread, new[] { 0.79f, 0.86f, 0.82f, 0.71f }[i]);
                    var shut = new Vector2(foot.x, new[] { 0.545f, 0.575f, 0.565f, 0.52f }[i]);
                    d = Mathf.Min(d, Capsule(p, foot, Vector2.Lerp(open, shut, closed), 0.043f));
                }

                var thumb = Vector2.Lerp(new Vector2(0.17f, 0.52f), new Vector2(0.29f, 0.47f), closed);
                return Mathf.Min(d, Capsule(p, new Vector2(0.4f, 0.3f), thumb, 0.05f));
            }

            private static float Box(Vector2 p, Vector2 half, float radius)
            {
                var q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + Vector2.one * radius;
                return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
            }

            private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float radius)
            {
                var way = b - a;
                var t = Mathf.Clamp01(Vector2.Dot(p - a, way) / way.sqrMagnitude);
                return Vector2.Distance(p, a + way * t) - radius;
            }
        }

        private sealed class LoadPlan
        {
            public readonly List<Step> Steps;
            public readonly int Pay;

            private LoadPlan(List<Step> steps, int pay)
            {
                Steps = steps;
                Pay = pay;
            }

            public bool HasHeavyLowItem => Steps.Any(s => s.IsHeavyLow);

            public override string ToString() => $"{Steps.Count} items, pays {Pay}: " + string.Join(", ", Steps);

            public sealed class Step
            {
                public ItemModel Item;
                public Vector3Int Origin;
                public bool Rotated;
                public Vector3Int Size => CargoModel.RotatedSize(Item.Size, Rotated);
                public bool IsHeavyLow => Item.Size.y == 1 && Item.Rules.Any(r => r is HeavyRule);

                public bool CanDropNow(CargoModel cargo)
                {
                    var result = cargo.Evaluate(Item, new Vector2Int(Origin.x, Origin.z), Rotated);
                    if (!result.IsValid || result.Origin != Origin)
                        return false;
                    for (var x = Origin.x; x < Origin.x + Size.x && Origin.y > 0; x++)
                    for (var z = Origin.z; z < Origin.z + Size.z; z++)
                        if (cargo.GetAt(new Vector3Int(x, Origin.y - 1, z)) == null)
                            return false;
                    return true;
                }

                public override string ToString() => $"{Item.Id}@{Origin.x}{Origin.y}{Origin.z}{(Rotated ? "r" : "")}";
            }

            public static LoadPlan Solve(Vector3Int van, List<ItemModel> pile, PayoutSettings payout, int budget)
            {
                var kinds = pile.GroupBy(i => i).Select(g => (item: g.Key, count: g.Count())).OrderByDescending(k => k.item.CellCount).ThenByDescending(k => k.item.Value).ToList();
                var left = kinds.Select(k => k.count).ToArray();
                var full = (1UL << van.x * van.y * van.z) - 1UL;
                var steps = new List<Step>();
                var calculator = new PayoutCalculator(payout, _ => false);
                LoadPlan best = null;
                var bestScore = float.MinValue;

                void Search(ulong taken)
                {
                    if (budget-- <= 0)
                        return;
                    if (taken == full)
                    {
                        var cargo = new CargoModel(van);
                        foreach (var step in steps)
                            cargo.Place(cargo.Evaluate(step.Item, new Vector2Int(step.Origin.x, step.Origin.z), step.Rotated));
                        var pay = calculator.Calculate(cargo).Total;
                        var score = pay - 60f * steps.Count;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = new LoadPlan(steps.Select(s => new Step { Item = s.Item, Origin = s.Origin, Rotated = s.Rotated }).ToList(), pay);
                        }

                        return;
                    }

                    var bit = 0;
                    while ((taken >> bit & 1UL) != 0UL)
                        bit++;
                    var cell = new Vector3Int(bit % van.x, bit / (van.x * van.z), bit / van.x % van.z);
                    for (var k = 0; k < kinds.Count; k++)
                    {
                        var item = kinds[k].item;
                        if (left[k] == 0 || cell.y + item.Size.y > van.y)
                            continue;
                        if (cell.y > 0 && item.Rules.Any(r => r is HeavyRule))
                            continue;
                        if (cell.y + item.Size.y < van.y && item.Rules.Any(r => r is FragileRule))
                            continue;
                        for (var turn = 0; turn < (item.Size.x == item.Size.z ? 1 : 2); turn++)
                        {
                            var size = CargoModel.RotatedSize(item.Size, turn == 1);
                            if (cell.x + size.x > van.x || cell.z + size.z > van.z)
                                continue;
                            var mask = 0UL;
                            for (var x = 0; x < size.x; x++)
                            for (var y = 0; y < size.y; y++)
                            for (var z = 0; z < size.z; z++)
                                mask |= 1UL << (cell.x + x + van.x * (cell.z + z + van.z * (cell.y + y)));
                            if ((mask & taken) != 0UL)
                                continue;
                            left[k]--;
                            steps.Add(new Step { Item = item, Origin = cell, Rotated = turn == 1 });
                            Search(taken | mask);
                            steps.RemoveAt(steps.Count - 1);
                            left[k]++;
                        }
                    }
                }

                Search(0UL);
                return best;
            }
        }

        private static void StartRecording()
        {
            var output = SessionState.GetString(OutKey, "gameplay.mp4");
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            _beats = new StreamWriter(output + ".beats.txt") { AutoFlush = true };
            _ffmpeg = Process.Start(new ProcessStartInfo
            {
                FileName = SessionState.GetString(FfmpegKey, "ffmpeg"),
                Arguments = $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {Width}x{Height} -r {Fps} -i - " +
                            "-vf vflip,scale=out_color_matrix=bt709:out_range=tv,format=yuv420p " +
                            "-c:v libx264 -preset ultrafast -crf 8 -colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv " +
                            $"\"{output}\"",
                UseShellExecute = false,
                RedirectStandardInput = true,
                CreateNoWindow = true,
            });
            var stdin = _ffmpeg!.StandardInput.BaseStream;
            _writer = new Thread(() =>
            {
                try
                {
                    foreach (var frame in Frames.GetConsumingEnumerable())
                    {
                        stdin.Write(frame, 0, frame.Length);
                        Spare.Add(frame);
                    }

                    stdin.Close();
                }
                catch (Exception exception)
                {
                    _writerError = exception.Message;
                }
            }) { IsBackground = true };
            _writer.Start();
            _recording = true;
            Debug.Log($"VIDEO recording to {output}, seed {_seed}, layout {_layout}");
        }

        private static void WriteFrame()
        {
            if (_writerError != null)
                throw new IOException($"ffmpeg stopped: {_writerError}");
            Graphics.Blit(_target, _resolved);
            var request = AsyncGPUReadback.Request(_resolved, 0, TextureFormat.RGBA32);
            request.WaitForCompletion();
            if (request.hasError)
                throw new InvalidOperationException("GPU readback failed");
            var data = request.GetData<byte>();
            if (!Spare.TryTake(out var frame))
                frame = new byte[data.Length];
            data.CopyTo(frame);
            while (!Frames.TryAdd(frame, 1000))
            {
                if (_writerError != null || _ffmpeg.HasExited)
                    throw new IOException($"ffmpeg stopped: {_writerError}");
            }

            _framesWritten++;
        }

        private static void Beat(string what) => _beats?.WriteLine($"{_framesWritten}\t{_framesWritten / (float)Fps:F2}\t{what}");

        private static void Finish(int code)
        {
            if (_finished)
                return;
            _finished = true;
            _recording = false;
            Frames.CompleteAdding();
            _writer?.Join(60000);
            _ffmpeg?.WaitForExit(120000);
            _beats?.Dispose();
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.update -= Watch;
            if (_framesLost > 0)
                code = Mathf.Max(code, 3);
            Debug.Log($"VIDEO finished with code {code}, {_framesWritten} frames ({_framesWritten / (float)Fps:F1} s), {_framesLost} frames lost or rendered twice");
            EditorApplication.Exit(code);
        }
    }
}

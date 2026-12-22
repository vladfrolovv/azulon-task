using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AzulonTask.Editor.Game
{
    /// <summary>
    /// Builds the game for the web (WebGL), ready for a static host such as GitHub Pages.
    /// The web player gets the PC look (soft shadows, SSAO, full resolution) plus 4x MSAA, and a small download.
    /// Every project setting it needs is changed for the build only and put back afterwards.
    /// Batch: Unity -batchmode -buildTarget WebGL -executeMethod AzulonTask.Editor.Game.WebBuild.Run -webOut &lt;folder&gt;
    /// </summary>
    public static class WebBuild
    {
        private const string DefaultOut = "Builds/Web";
        private const string WebPlatform = "WebGL";
        private const string QualityName = "PC";
        private const string TempPostProcessPath = "Assets/AzulonTask/WebBuildPostProcess.asset";
        private const int MsaaSamples = 4;

        [MenuItem("Azulon Task/Build Web (WebGL)")]
        public static void BuildFromMenu() => Build(DefaultOut);

        /// <summary>Batch entry point; reads the output folder from -webOut and exits with 0 or 1.</summary>
        public static void Run()
        {
            var output = DefaultOut;
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
                if (args[i] == "-webOut")
                    output = args[i + 1];

            var ok = false;
            try { ok = Build(output); }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool Build(string output)
        {
            GameSceneBuilder.Build();

            var level = Array.IndexOf(QualitySettings.names, QualityName);
            var pipeline = QualitySettings.GetRenderPipelineAssetAt(level);
            var renderer = new SerializedObject(pipeline).FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue;
            var previousLevel = QualitySettings.GetQualityLevel();
            var previousCodeOptimization = CodeOptimization;

            var backup = new SettingsBackup(
                LoadProjectSettings("ProjectSettings/ProjectSettings.asset"),
                LoadProjectSettings("ProjectSettings/QualitySettings.asset"),
                pipeline,
                renderer);
            try
            {
                ApplyPlayerSettings();
                UseOnlyQualityLevel(level);
                ApplyLook(pipeline, renderer);
                AssetDatabase.SaveAssets();
                return BuildPlayer(output);
            }
            finally
            {
                CodeOptimization = previousCodeOptimization;
                QualitySettings.SetQualityLevel(previousLevel, false);
                backup.Restore();
                AssetDatabase.DeleteAsset(TempPostProcessPath);
                AssetDatabase.SaveAssets();
            }
        }

        private static bool BuildPlayer(string output)
        {
            if (Directory.Exists(output))
                Directory.Delete(output, true);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { GameSceneBuilder.ScenePath },
                locationPathName = output,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"WEBBUILD {summary.result}: {summary.totalSize / (1024 * 1024)} MB, {summary.totalErrors} errors, {summary.totalTime}");
            return summary.result == BuildResult.Succeeded;
        }

        private static void ApplyPlayerSettings()
        {
            PlayerSettings.productName = "Azulon Task";
            PlayerSettings.companyName = "Vlad Frolov";
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;

            // GitHub Pages sends no Content-Encoding header, so compressed files must unpack in the page.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "APPLICATION:Minimal";
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.dataCaching = true;

            // Small download: strip what the game never calls and compile for size.
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
            PlayerSettings.WebGL.wasm2023 = true;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
            CodeOptimization = "DiskSizeLTO";
        }

        /// <summary>Makes one quality level the web default and leaves the others, with their shader variants, out.</summary>
        private static void UseOnlyQualityLevel(int level)
        {
            for (var i = 0; i < QualitySettings.names.Length; i++)
            {
                if (i == level)
                    QualitySettings.TryIncludePlatformAt(WebPlatform, i, out _);
                else
                    QualitySettings.TryExcludePlatformAt(WebPlatform, i, out _);
            }

            var settings = new SerializedObject(LoadProjectSettings("ProjectSettings/QualitySettings.asset"));
            var defaults = settings.FindProperty("m_PerPlatformDefaultQuality");
            for (var i = 0; i < defaults.arraySize; i++)
            {
                var entry = defaults.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("first").stringValue == WebPlatform)
                    entry.FindPropertyRelative("second").intValue = level;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(level, false);
        }

        private static void ApplyLook(RenderPipelineAsset pipeline, Object renderer)
        {
            var asset = new SerializedObject(pipeline);
            asset.FindProperty("m_MSAA").intValue = MsaaSamples;
            // No material reads these copies; skipping them saves full-screen passes.
            asset.FindProperty("m_RequireOpaqueTexture").boolValue = false;
            asset.FindProperty("m_RequireDepthTexture").boolValue = false;
            // One sun and no lamps. The unused lamp-shadow code made the lit shader so big that a frame on a
            // high-density screen took 43 ms instead of 9 ms. For the same reason: plain Forward, not Forward+.
            asset.FindProperty("m_AdditionalLightsRenderingMode").intValue = 0;
            asset.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            asset.ApplyModifiedPropertiesWithoutUndo();

            var data = new SerializedObject(renderer);
            data.FindProperty("m_RenderingMode").intValue = 0;
            data.FindProperty("postProcessData").objectReferenceValue =
                CopyWithoutFilmGrain(data.FindProperty("postProcessData").objectReferenceValue);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The game uses no film grain, but the ten noise textures would add over 2 MB that cannot be compressed.</summary>
        private static Object CopyWithoutFilmGrain(Object postProcessData)
        {
            AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(postProcessData), TempPostProcessPath);
            var copy = AssetDatabase.LoadMainAssetAtPath(TempPostProcessPath);
            var serialized = new SerializedObject(copy);
            var grain = serialized.FindProperty("textures.filmGrainTex");
            for (var i = 0; i < grain.arraySize; i++)
                grain.GetArrayElementAtIndex(i).objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return copy;
        }

        private static Object LoadProjectSettings(string path) => AssetDatabase.LoadAllAssetsAtPath(path)[0];

        /// <summary>Emscripten optimisation mode. Its API lives in the web module, which may not be installed, so no direct reference.</summary>
        private static string CodeOptimization
        {
            get => CodeOptimizationProperty?.GetValue(null).ToString();
            set
            {
                var property = CodeOptimizationProperty;
                if (property != null && value != null)
                    property.SetValue(null, Enum.Parse(property.PropertyType, value));
            }
        }

        private static System.Reflection.PropertyInfo CodeOptimizationProperty =>
            Type.GetType("UnityEditor.WebGL.UserBuildSettings, UnityEditor.WebGL.Extensions")?.GetProperty("codeOptimization");

        /// <summary>Remembers serialized objects and writes the remembered state back on request.</summary>
        private sealed class SettingsBackup
        {
            private readonly List<(Object target, string json)> _states = new();

            public SettingsBackup(params Object[] targets)
            {
                foreach (var target in targets)
                    _states.Add((target, EditorJsonUtility.ToJson(target)));
            }

            public void Restore()
            {
                foreach (var (target, json) in _states)
                {
                    EditorJsonUtility.FromJsonOverwrite(json, target);
                    EditorUtility.SetDirty(target);
                }
            }
        }
    }
}

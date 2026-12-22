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
    public static class WebBuild
    {
        private const string DefaultOut = "Builds/Web";
        private const string WebPlatform = "WebGL";
        private const string QualityName = "PC";
        private const string TempPostProcessPath = "Assets/AzulonTask/WebBuildPostProcess.asset";
        private const int MsaaSamples = 4;

        [MenuItem("Azulon Task/Build Web (WebGL)")]
        public static void BuildFromMenu() => Build(DefaultOut);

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

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "APPLICATION:Minimal";
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.dataCaching = true;

            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
            PlayerSettings.WebGL.wasm2023 = true;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
            CodeOptimization = "DiskSizeLTO";
        }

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
            asset.FindProperty("m_RequireOpaqueTexture").boolValue = false;
            asset.FindProperty("m_RequireDepthTexture").boolValue = false;
            asset.FindProperty("m_AdditionalLightsRenderingMode").intValue = 0;
            asset.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            asset.ApplyModifiedPropertiesWithoutUndo();

            var data = new SerializedObject(renderer);
            data.FindProperty("m_RenderingMode").intValue = 0;
            data.FindProperty("postProcessData").objectReferenceValue =
                CopyWithoutFilmGrain(data.FindProperty("postProcessData").objectReferenceValue);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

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

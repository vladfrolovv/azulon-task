using UnityEditor;

namespace AzulonTask.Editor.UI
{
    /// <summary>
    /// Menu and batch-mode entry points for the UI. In batch mode run <see cref="PrepareAssets"/> once
    /// (it imports TMP resources, which needs a fresh domain), then <see cref="BuildAll"/>.
    /// </summary>
    public static class UiBuildMenu
    {
        [MenuItem("Azulon Task/UI/1. Prepare assets (sprites, fonts, theme)")]
        public static void PrepareAssets()
        {
            // The package import finishes after this method returns, so fonts are built on the next run.
            if (UiAssetsBuilder.ImportTmpEssentials())
            {
                UnityEngine.Debug.Log("[UI] Imported TMP Essential Resources. Run PrepareAssets again to build fonts and the theme.");
                return;
            }

            UiAssetsBuilder.ConfigureSprites();
            UiAssetsBuilder.BuildTheme();
        }

        [MenuItem("Azulon Task/UI/2. Build GameUI prefab")]
        public static void BuildPrefab() => GameUiPrefabBuilder.Build(UiAssetsBuilder.BuildTheme());

        [MenuItem("Azulon Task/UI/3. Build sandbox scene and capture screenshots")]
        public static void BuildSandboxAndCapture() => UiSandbox.BuildAndCapture();

        public static void BuildAll()
        {
            BuildPrefab();
            BuildSandboxAndCapture();
        }
    }
}

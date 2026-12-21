using System.IO;
using System.Linq;
using AzulonTask.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace AzulonTask.Editor.UI
{
    /// <summary>
    /// Prepares the UI's assets: sprite import settings (9-slice borders), TMP font assets from the Kenney fonts,
    /// and the <see cref="UiTheme"/> that ties them together. Safe to run again.
    /// </summary>
    public static class UiAssetsBuilder
    {
        public const string ArtRoot = "Assets/AzulonTask/Art/UI";
        public const string SpritesRoot = ArtRoot + "/Sprites";
        public const string FontsRoot = ArtRoot + "/Fonts";
        public const string AudioRoot = "Assets/AzulonTask/Audio/UI";
        public const string ThemePath = ArtRoot + "/UiTheme.asset";

        private const string Ascii =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";

        /// <summary>Extra symbols the body font carries; the heading font falls back to it for them.</summary>
        private const string Symbols = "\u00D7\u00B7\u2013\u2192\u2022";

        private const string LiberationSansPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";

        /// <summary>TMP shaders and settings ship as a package inside uGUI; the project needs them once. True if it started an import.</summary>
        public static bool ImportTmpEssentials()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
                return false;
            var package = Directory.GetDirectories("Library/PackageCache", "com.unity.ugui@*")
                .Select(dir => Path.Combine(dir, "Package Resources", "TMP Essential Resources.unitypackage"))
                .FirstOrDefault(File.Exists);
            if (package == null)
                throw new FileNotFoundException("TMP Essential Resources.unitypackage not found in the uGUI package");
            AssetDatabase.ImportPackage(package, false);
            return true;
        }

        public static void ConfigureSprites()
        {
            // Borders are in pixels of the 2x ("Double") Kenney sprites: left, bottom, right, top.
            Configure("ui_panel", new Vector4(22, 22, 22, 22));
            Configure("ui_rounded", new Vector4(24, 24, 24, 24));
            Configure("ui_button_depth", new Vector4(24, 34, 24, 24));
            Configure("button_yellow", new Vector4(24, 34, 24, 24));
            Configure("button_grey", new Vector4(24, 34, 24, 24));
            Configure("ui_bar", new Vector4(15, 15, 15, 15));
            foreach (var name in new[] { "ui_circle", "coin", "star", "star_outline", "divider", "icon_check", "icon_cross", "icon_arrow_up", "icon_play", "icon_rotate" })
                Configure(name, Vector4.zero);
        }

        /// <summary>A static SDF font asset (atlas baked now, so Play mode never rewrites it).</summary>
        public static TMP_FontAsset BuildFont(string fontPath, string assetName, string characters)
        {
            var path = $"{FontsRoot}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null)
                return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            var asset = TMP_FontAsset.CreateFontAsset(font, 72, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            asset.name = assetName;
            AssetDatabase.CreateAsset(asset, path);

            asset.TryAddCharacters(characters, out var missing);
            if (!string.IsNullOrEmpty(missing))
                Debug.LogWarning($"[UI] {assetName} has no glyphs for: {missing}");

            foreach (var texture in asset.atlasTextures)
            {
                texture.name = $"{assetName} Atlas";
                if (!AssetDatabase.Contains(texture))
                    AssetDatabase.AddObjectToAsset(texture, asset);
            }

            asset.material.name = $"{assetName} Material";
            if (!AssetDatabase.Contains(asset.material))
                AssetDatabase.AddObjectToAsset(asset.material, asset);

            // Static: the atlas is baked now, so playing the game never rewrites the asset.
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        public static UiTheme BuildTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<UiTheme>();
                AssetDatabase.CreateAsset(theme, ThemePath);
            }

            // Headings and numbers use the Kenney UI pack's font; descriptions use a plain sans for readability
            // (as in the pack's own sample). Symbols missing from the heading font (x-sign, dot) come from the body font.
            theme.BodyFont = BuildFont(LiberationSansPath, "Body SDF", Ascii + Symbols);
            theme.Font = BuildFont($"{FontsRoot}/Kenney Future.ttf", "KenneyFuture SDF", Ascii);
            theme.Font.fallbackFontAssetTable ??= new System.Collections.Generic.List<TMP_FontAsset>();
            if (!theme.Font.fallbackFontAssetTable.Contains(theme.BodyFont))
            {
                theme.Font.fallbackFontAssetTable.Add(theme.BodyFont);
                EditorUtility.SetDirty(theme.Font);
            }

            theme.Panel = Sprite("ui_panel");
            theme.Rounded = Sprite("ui_rounded");
            theme.ButtonDepth = Sprite("ui_button_depth");
            theme.Circle = Sprite("ui_circle");
            theme.Bar = Sprite("ui_bar");
            theme.Coin = Sprite("coin");
            theme.Star = Sprite("star");
            theme.Divider = Sprite("divider");
            theme.IconCheck = Sprite("icon_check");
            theme.IconCross = Sprite("icon_cross");
            theme.IconArrowUp = Sprite("icon_arrow_up");
            theme.IconPlay = Sprite("icon_play");
            theme.IconRotate = Sprite("icon_rotate");
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            return theme;
        }

        public static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesRoot}/{name}.png");

        public static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioRoot}/{name}.ogg");

        private static void Configure(string name, Vector4 border)
        {
            var path = $"{SpritesRoot}/{name}.png";
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                throw new FileNotFoundException(path);

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteBorder = border;
            settings.spritePixelsPerUnit = 100;
            settings.mipmapEnabled = false;
            settings.alphaIsTransparency = true;
            settings.filterMode = FilterMode.Bilinear;
            settings.wrapMode = TextureWrapMode.Clamp;
            importer.SetTextureSettings(settings);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }
}

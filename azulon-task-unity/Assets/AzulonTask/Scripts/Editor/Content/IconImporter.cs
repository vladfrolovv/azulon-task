using UnityEditor;

namespace AzulonTask.Editor.Content
{
    /// <summary>Imports every PNG under the item icons folder as a UI sprite, including icons added later.</summary>
    public sealed class IconImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(ContentPaths.Icons + "/"))
                Configure((TextureImporter)assetImporter);
        }

        [MenuItem("Azulon Task/Content/Reimport Item Icons As Sprites")]
        public static void ReimportAll()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ContentPaths.Icons }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is TextureImporter importer && !IsConfigured(importer))
                {
                    Configure(importer);
                    importer.SaveAndReimport();
                }
            }
        }

        private static bool IsConfigured(TextureImporter importer)
        {
            return importer.textureType == TextureImporterType.Sprite
                && importer.spriteImportMode == SpriteImportMode.Single
                && !importer.mipmapEnabled
                && importer.alphaIsTransparency;
        }

        private static void Configure(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}

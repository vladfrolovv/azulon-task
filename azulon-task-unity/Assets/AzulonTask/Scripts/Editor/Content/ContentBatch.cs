using UnityEditor;

namespace AzulonTask.Editor.Content
{
    /// <summary>Batch-mode entry points: <c>-executeMethod AzulonTask.Editor.Content.ContentBatch.BuildAll</c>.</summary>
    public static class ContentBatch
    {
        /// <summary>Creates missing starter content, rebakes every prefab, refreshes the catalogue, logs balance and renders the lineup.</summary>
        [MenuItem("Azulon Task/Content/Build All Content")]
        public static void BuildAll()
        {
            StarterContentSeed.CreateMissing();
            ItemPrefabBaker.RebakeAll();
            CatalogueCollector.Collect();
            AssetDatabase.SaveAssets();
            ContentBalanceReport.Log();
            ItemLineupRenderer.Render();
        }
    }
}

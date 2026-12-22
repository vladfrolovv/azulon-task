using UnityEditor;

namespace AzulonTask.Editor.Content
{
    public static class ContentBatch
    {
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

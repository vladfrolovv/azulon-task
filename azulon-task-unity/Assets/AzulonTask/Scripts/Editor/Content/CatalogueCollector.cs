using System.Collections.Generic;
using AzulonTask.Items;
using UnityEditor;
using UnityEngine;

namespace AzulonTask.Editor.Content
{
    public sealed class CatalogueCollector : AssetPostprocessor
    {
        public const string CataloguePath = ContentPaths.Settings + "/ItemCatalogue.asset";

        private static bool _queued;

        [MenuItem("Azulon Task/Content/Collect Items Into Catalogue")]
        public static CatalogueModel Collect()
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<CatalogueModel>(CataloguePath);
            if (catalogue == null)
            {
                ContentPaths.EnsureFolder(ContentPaths.Settings);
                catalogue = ScriptableObject.CreateInstance<CatalogueModel>();
                AssetDatabase.CreateAsset(catalogue, CataloguePath);
            }

            var items = FindAllItems();
            if (!SameList(catalogue.Items, items))
            {
                catalogue.SetItems(items);
                EditorUtility.SetDirty(catalogue);
                AssetDatabase.SaveAssetIfDirty(catalogue);
            }

            return catalogue;
        }

        public static List<ItemModel> FindAllItems()
        {
            var items = new List<ItemModel>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(ItemModel), new[] { ContentPaths.Content }))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemModel>(AssetDatabase.GUIDToAssetPath(guid));
                if (item != null)
                    items.Add(item);
            }

            items.Sort((a, b) => a.Rarity != b.Rarity
                ? a.Rarity.CompareTo(b.Rarity)
                : string.CompareOrdinal(a.DisplayName, b.DisplayName));
            return items;
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (_queued || !(TouchesItems(imported) || TouchesItems(deleted) || TouchesItems(moved)))
                return;

            _queued = true;
            EditorApplication.delayCall += () =>
            {
                _queued = false;
                if (AssetDatabase.LoadAssetAtPath<CatalogueModel>(CataloguePath) != null)
                    Collect();
            };
        }

        private static bool TouchesItems(string[] paths)
        {
            foreach (var path in paths)
            {
                if (path.EndsWith(".asset") && path != CataloguePath && path.StartsWith(ContentPaths.Content))
                    return true;
            }

            return false;
        }

        private static bool SameList(IReadOnlyList<ItemModel> a, List<ItemModel> b)
        {
            if (a.Count != b.Count)
                return false;
            for (var i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i])
                    return false;
            }

            return true;
        }
    }
}

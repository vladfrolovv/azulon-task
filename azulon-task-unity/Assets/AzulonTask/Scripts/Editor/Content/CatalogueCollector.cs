using System.Collections.Generic;
using AzulonTask.Items;
using UnityEditor;
using UnityEngine;

namespace AzulonTask.Editor.Content
{
    /// <summary>
    /// Fills the <see cref="ItemCatalogue"/> with every <see cref="ItemDefinition"/> in the project,
    /// so a new item asset needs no wiring. Runs by menu and on its own when item assets are added or removed.
    /// </summary>
    public sealed class CatalogueCollector : AssetPostprocessor
    {
        public const string CataloguePath = ContentPaths.Settings + "/ItemCatalogue.asset";

        private static bool _queued;

        [MenuItem("Azulon Task/Content/Collect Items Into Catalogue")]
        public static ItemCatalogue Collect()
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<ItemCatalogue>(CataloguePath);
            if (catalogue == null)
            {
                ContentPaths.EnsureFolder(ContentPaths.Settings);
                catalogue = ScriptableObject.CreateInstance<ItemCatalogue>();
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

        /// <summary>Every item asset in the content folder, ordered by rarity, then by name. Sandbox stand-ins elsewhere are left out.</summary>
        public static List<ItemDefinition> FindAllItems()
        {
            var items = new List<ItemDefinition>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(ItemDefinition), new[] { ContentPaths.Content }))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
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

            // Collect after the import finishes; loading assets inside the callback is not safe.
            _queued = true;
            EditorApplication.delayCall += () =>
            {
                _queued = false;
                if (AssetDatabase.LoadAssetAtPath<ItemCatalogue>(CataloguePath) != null)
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

        private static bool SameList(IReadOnlyList<ItemDefinition> a, List<ItemDefinition> b)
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

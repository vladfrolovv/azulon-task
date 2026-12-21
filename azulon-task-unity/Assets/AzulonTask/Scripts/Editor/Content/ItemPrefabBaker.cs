using System.IO;
using AzulonTask.Items;
using AzulonTask.World;
using UnityEditor;
using UnityEngine;

namespace AzulonTask.Editor.Content
{
    /// <summary>
    /// Builds item prefabs from models, following the item prefab contract:
    /// the root pivot sits at the bottom-left-back corner of the footprint, the model is a child centred in the footprint,
    /// and a box collider on the root matches the footprint, slightly inset. No Rigidbody: the packing view adds physics.
    /// </summary>
    public static class ItemPrefabBaker
    {
        private const string ModelChildName = "Model";

        [MenuItem("Azulon Task/Content/Rebake All Item Prefabs")]
        public static void RebakeAll()
        {
            var settings = ItemBakeSettings.LoadOrCreate();
            var count = 0;
            foreach (var recipe in settings.Recipes)
            {
                if (recipe.Item != null && recipe.Model != null)
                {
                    Bake(settings, recipe);
                    count++;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Content] Baked {count} item prefabs.");
        }

        [MenuItem("Azulon Task/Content/Create Item From Selected Model")]
        public static void CreateFromSelection()
        {
            foreach (var selected in Selection.gameObjects)
            {
                if (PrefabUtility.GetPrefabAssetType(selected) == PrefabAssetType.Model)
                    CreateItem(selected, selected.name, ItemBakeSettings.LoadOrCreate());
            }

            CatalogueCollector.Collect();
        }

        [MenuItem("Azulon Task/Content/Create Item From Selected Model", true)]
        private static bool CanCreateFromSelection()
        {
            foreach (var selected in Selection.gameObjects)
            {
                if (PrefabUtility.GetPrefabAssetType(selected) == PrefabAssetType.Model)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Makes a new item asset for a model: size measured from the model, icon found by file name, prefab baked.
        /// Name, description, rarity and value are left for the designer to fill in.
        /// </summary>
        public static ItemDefinition CreateItem(GameObject model, string id, ItemBakeSettings settings, float scaleMultiplier = 1f, float yaw = 0f)
        {
            ContentPaths.EnsureFolder(ContentPaths.Items);
            var path = $"{ContentPaths.Items}/{id}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(item, path);
            }

            var scale = settings.KitScaleFor(model) * scaleMultiplier;
            ItemAssetEditing.SetItemData(item, id, item.Rarity, item.Value, Footprint(MeasureModel(model, scale, yaw), settings.SizeTolerance));
            ItemAssetEditing.SetIcon(item, FindIcon(model));
            Bake(settings, settings.SetRecipe(item, model, scaleMultiplier, yaw));
            return item;
        }

        /// <summary>Size of the model's renderers in world units at the given scale.</summary>
        public static Vector3 MeasureModel(GameObject model, float scale, float yaw = 0f)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.transform.localScale *= scale;
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * instance.transform.localRotation;
            var size = RendererBounds(instance).size;
            Object.DestroyImmediate(instance);
            return size;
        }

        /// <summary>Cells needed for a size in world units. A model may poke out of a cell by the tolerance.</summary>
        public static Vector3Int Footprint(Vector3 worldSize, float tolerance)
        {
            var cells = worldSize / CargoBay.DefaultCellSize;
            return new Vector3Int(
                Mathf.Max(1, Mathf.CeilToInt(cells.x - tolerance)),
                Mathf.Max(1, Mathf.CeilToInt(cells.y - tolerance)),
                Mathf.Max(1, Mathf.CeilToInt(cells.z - tolerance)));
        }

        /// <summary>Builds (or rebuilds) the prefab for one recipe and links it to the item. Keeps the prefab's GUID.</summary>
        public static GameObject Bake(ItemBakeSettings settings, ItemBakeSettings.Recipe recipe)
        {
            var item = recipe.Item;
            var footprint = (Vector3)item.Size * CargoBay.DefaultCellSize;

            var root = new GameObject(item.Id);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(recipe.Model);
            model.name = ModelChildName;
            model.transform.SetParent(root.transform, false);
            model.transform.localScale *= settings.ScaleFor(recipe);
            model.transform.localRotation = Quaternion.Euler(0f, recipe.Yaw, 0f) * model.transform.localRotation;

            // Shrink the model if it is larger than its footprint (a size set smaller than the model needs).
            var bounds = RendererBounds(model);
            var fit = Mathf.Min(1f, footprint.x / bounds.size.x, footprint.y / bounds.size.y, footprint.z / bounds.size.z);
            if (fit < 1f)
            {
                model.transform.localScale *= fit;
                bounds = RendererBounds(model);
            }

            // Kenney pivots sit at corners or centres depending on the kit, so place the model by its measured bounds.
            var target = new Vector3(footprint.x * 0.5f, 0f, footprint.z * 0.5f);
            var offset = new Vector3(target.x - bounds.center.x, -bounds.min.y, target.z - bounds.center.z);
            model.transform.localPosition += offset;

            var collider = root.AddComponent<BoxCollider>();
            collider.center = footprint * 0.5f;
            collider.size = footprint - Vector3.one * (settings.ColliderInset * 2f);

            ContentPaths.EnsureFolder(settings.PrefabFolder);
            var path = $"{settings.PrefabFolder}/{item.Id}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);

            ItemAssetEditing.SetPrefab(item, prefab);
            return prefab;
        }

        /// <summary>World-space bounds of every renderer under a transform.</summary>
        public static Bounds RendererBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(go.transform.position, Vector3.zero);

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        /// <summary>Finds an icon sprite with the same file name as the model under the icons folder.</summary>
        public static Sprite FindIcon(GameObject model)
        {
            var name = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(model));
            foreach (var guid in AssetDatabase.FindAssets(name + " t:Sprite", new[] { ContentPaths.Icons }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == name)
                    return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }

            return null;
        }
    }
}

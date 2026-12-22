using System.IO;
using AzulonTask.Items;
using AzulonTask.World;
using UnityEditor;
using UnityEngine;

namespace AzulonTask.Editor.Content
{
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

        public static ItemModel CreateItem(GameObject model, string id, ItemBakeSettings settings, float scaleMultiplier = 1f, float yaw = 0f)
        {
            ContentPaths.EnsureFolder(ContentPaths.Items);
            var path = $"{ContentPaths.Items}/{id}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemModel>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemModel>();
                AssetDatabase.CreateAsset(item, path);
            }

            var scale = settings.KitScaleFor(model) * scaleMultiplier;
            ItemAssetEditing.SetItemData(item, id, item.Rarity, item.Value, Footprint(MeasureModel(model, scale, yaw), settings.SizeTolerance));
            ItemAssetEditing.SetIcon(item, FindIcon(model));
            Bake(settings, settings.SetRecipe(item, model, scaleMultiplier, yaw));
            return item;
        }

        public static Vector3 MeasureModel(GameObject model, float scale, float yaw = 0f)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.transform.localScale *= scale;
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * instance.transform.localRotation;
            var size = RendererBounds(instance).size;
            Object.DestroyImmediate(instance);
            return size;
        }

        public static Vector3Int Footprint(Vector3 worldSize, float tolerance)
        {
            var cells = worldSize / CargoBayView.DefaultCellSize;
            return new Vector3Int(
                Mathf.Max(1, Mathf.CeilToInt(cells.x - tolerance)),
                Mathf.Max(1, Mathf.CeilToInt(cells.y - tolerance)),
                Mathf.Max(1, Mathf.CeilToInt(cells.z - tolerance)));
        }

        public static GameObject Bake(ItemBakeSettings settings, ItemBakeSettings.Recipe recipe)
        {
            var item = recipe.Item;
            var footprint = (Vector3)item.Size * CargoBayView.DefaultCellSize;

            var root = new GameObject(item.Id);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(recipe.Model);
            model.name = ModelChildName;
            model.transform.SetParent(root.transform, false);
            model.transform.localScale *= settings.ScaleFor(recipe);
            model.transform.localRotation = Quaternion.Euler(0f, recipe.Yaw, 0f) * model.transform.localRotation;

            var bounds = RendererBounds(model);
            var fit = Mathf.Min(1f, footprint.x / bounds.size.x, footprint.y / bounds.size.y, footprint.z / bounds.size.z);
            if (fit < 1f)
            {
                model.transform.localScale *= fit;
                bounds = RendererBounds(model);
            }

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

using System;
using System.Collections.Generic;
using AzulonTask.Items;
using UnityEditor;
using UnityEngine;

namespace AzulonTask.Editor.Content
{
    [CreateAssetMenu(menuName = "Azulon Task/Editor/Item Bake Settings", fileName = "ItemBakeSettings")]
    public sealed class ItemBakeSettings : ScriptableObject
    {
        public const string DefaultPath = "Assets/AzulonTask/Content/Settings/ItemBakeSettings.asset";

        [Serializable]
        public struct KitScale
        {
            public string Folder;
            [Min(0.001f)] public float Scale;
        }

        [Serializable]
        public sealed class Recipe
        {
            public ItemModel Item;
            public GameObject Model;

            [Min(0.1f), Tooltip("Extra scale on top of the kit scale. Below 1 shrinks the model so it takes fewer cells.")]
            public float ScaleMultiplier = 1f;

            [Tooltip("Turn around Y, in degrees (multiples of 90), so the item's front faces -Z like the rest of the furniture.")]
            public float Yaw;
        }

        [SerializeField, Tooltip("Scale for models in folders not listed below.")]
        private float _defaultScale = 1f;

        [SerializeField] private List<KitScale> _kitScales = new()
        {
            new KitScale { Folder = "Assets/AzulonTask/Art/Kenney/Furniture", Scale = 0.1f },
            new KitScale { Folder = "Assets/AzulonTask/Art/Kenney/Shop", Scale = 1f },
            new KitScale { Folder = "Assets/AzulonTask/Art/Kenney/Arcade", Scale = 1f },
        };

        [SerializeField, Tooltip("How far the box collider sits inside the footprint on every side, in world units.")]
        private float _colliderInset = 0.02f;

        [SerializeField, Range(0f, 0.2f), Tooltip("A model may poke out of a cell by this fraction before it needs the next cell.")]
        private float _sizeTolerance = 0.04f;

        [SerializeField] private string _prefabFolder = "Assets/AzulonTask/Prefabs/Items";
        [SerializeField] private List<Recipe> _recipes = new();

        public float ColliderInset => _colliderInset;
        public float SizeTolerance => _sizeTolerance;
        public string PrefabFolder => _prefabFolder;
        public IReadOnlyList<Recipe> Recipes => _recipes;

        public float KitScaleFor(GameObject model)
        {
            var path = AssetDatabase.GetAssetPath(model);
            var best = _defaultScale;
            var bestLength = -1;
            foreach (var kit in _kitScales)
            {
                if (!string.IsNullOrEmpty(kit.Folder) && path.StartsWith(kit.Folder + "/", StringComparison.Ordinal) && kit.Folder.Length > bestLength)
                {
                    best = kit.Scale;
                    bestLength = kit.Folder.Length;
                }
            }

            return best;
        }

        public float ScaleFor(Recipe recipe) => KitScaleFor(recipe.Model) * recipe.ScaleMultiplier;

        public Recipe FindRecipe(ItemModel item) => _recipes.Find(recipe => recipe.Item == item);

        public Recipe SetRecipe(ItemModel item, GameObject model, float scaleMultiplier = 1f, float yaw = 0f)
        {
            var recipe = FindRecipe(item);
            if (recipe == null)
            {
                recipe = new Recipe { Item = item };
                _recipes.Add(recipe);
            }

            recipe.Model = model;
            recipe.ScaleMultiplier = scaleMultiplier;
            recipe.Yaw = yaw;
            EditorUtility.SetDirty(this);
            return recipe;
        }

        public static ItemBakeSettings LoadOrCreate()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(ItemBakeSettings)))
            {
                var found = AssetDatabase.LoadAssetAtPath<ItemBakeSettings>(AssetDatabase.GUIDToAssetPath(guid));
                if (found != null)
                    return found;
            }

            ContentPaths.EnsureFolder(System.IO.Path.GetDirectoryName(DefaultPath));
            var settings = CreateInstance<ItemBakeSettings>();
            AssetDatabase.CreateAsset(settings, DefaultPath);
            return settings;
        }
    }
}

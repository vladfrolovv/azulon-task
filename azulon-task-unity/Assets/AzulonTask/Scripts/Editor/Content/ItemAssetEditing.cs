using System.Collections.Generic;
using AzulonTask.Items;
using UnityEditor;
using UnityEngine;

namespace AzulonTask.Editor.Content
{
    public static class ItemAssetEditing
    {
        public static void SetText(Object asset, string displayName, string description)
        {
            var so = new SerializedObject(asset);
            so.FindProperty("_displayName").stringValue = displayName;
            so.FindProperty("_description").stringValue = description;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetItemData(ItemModel item, string id, Rarity rarity, int value, Vector3Int size)
        {
            var so = new SerializedObject(item);
            so.FindProperty("_id").stringValue = id;
            so.FindProperty("_rarity").enumValueIndex = (int)rarity;
            so.FindProperty("_value").intValue = value;
            so.FindProperty("_size").vector3IntValue = size;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetSize(ItemModel item, Vector3Int size) => SetObjectField(item, "_size", so => so.vector3IntValue = size);

        public static void SetIcon(ItemModel item, Sprite icon) => SetObjectField(item, "_icon", so => so.objectReferenceValue = icon);

        public static void SetPrefab(ItemModel item, GameObject prefab) => SetObjectField(item, "_prefab", so => so.objectReferenceValue = prefab);

        public static void AddRule(ItemModel item, ItemRule rule)
        {
            foreach (var existing in item.Rules)
            {
                if (existing == rule)
                    return;
            }

            var so = new SerializedObject(item);
            var rules = so.FindProperty("_rules");
            rules.arraySize++;
            rules.GetArrayElementAtIndex(rules.arraySize - 1).objectReferenceValue = rule;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetSetBonus(Object setRule, string setName, float bonus, IEnumerable<ItemModel> members)
        {
            var so = new SerializedObject(setRule);
            so.FindProperty("_setName").stringValue = setName;
            so.FindProperty("_bonus").floatValue = bonus;
            var list = so.FindProperty("_members");
            list.arraySize = 0;
            foreach (var member in members)
            {
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = member;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectField(Object asset, string field, System.Action<SerializedProperty> write)
        {
            var so = new SerializedObject(asset);
            write(so.FindProperty(field));
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.Items
{
    /// <summary>
    /// One kind of item in the game: what it is, how much space it takes in the van and what it is worth.
    /// Add a new item by creating a new asset (Create > Azulon Task > Item); no code changes are needed.
    /// </summary>
    [CreateAssetMenu(menuName = "Azulon Task/Item", fileName = "Item")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("Stable id used in save files. Defaults to the asset name.")]
        private string _id;

        [SerializeField] private string _displayName;
        [SerializeField, TextArea(2, 4)] private string _description;
        [SerializeField] private Sprite _icon;
        [SerializeField] private Rarity _rarity = Rarity.Common;

        [SerializeField, Min(0), Tooltip("Coins paid when this item is delivered, before rules and bonuses.")]
        private int _value = 10;

        [SerializeField, Tooltip("Cells taken in the van: x = width, y = height, z = depth.")]
        private Vector3Int _size = Vector3Int.one;

        [SerializeField, Tooltip("Visual shown in the world. Pivot at the bottom corner of its footprint, sized to its cells.")]
        private GameObject _prefab;

        [SerializeField, Tooltip("Behaviours of this item: placement limits and payout effects.")]
        private List<ItemRule> _rules = new();

        public string Id => string.IsNullOrEmpty(_id) ? name : _id;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? name : _displayName;
        public string Description => _description;
        public Sprite Icon => _icon;
        public Rarity Rarity => _rarity;
        public int Value => _value;
        public Vector3Int Size => _size;
        public int CellCount => _size.x * _size.y * _size.z;
        public GameObject Prefab => _prefab;
        public IReadOnlyList<ItemRule> Rules => _rules;

        /// <summary>Creates an item in code. Used by tests and editor tools.</summary>
        public static ItemDefinition Create(string id, Vector3Int size, int value, Rarity rarity = Rarity.Common, params ItemRule[] rules)
        {
            var item = CreateInstance<ItemDefinition>();
            item.name = id;
            item._id = id;
            item._displayName = id;
            item._size = size;
            item._value = value;
            item._rarity = rarity;
            item._rules = new List<ItemRule>(rules);
            return item;
        }

        private void OnValidate()
        {
            _size = Vector3Int.Max(_size, Vector3Int.one);
            _rules.RemoveAll(rule => rule == null);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.Items
{
    /// <summary>The collection: every item that exists in the game. The catalogue screen and the piles read from it.</summary>
    [CreateAssetMenu(menuName = "Azulon Task/Item Catalogue", fileName = "ItemCatalogue")]
    public sealed class ItemCatalogue : ScriptableObject
    {
        [SerializeField] private List<ItemDefinition> _items = new();

        public IReadOnlyList<ItemDefinition> Items => _items;

        public ItemDefinition FindById(string id) => _items.Find(item => item != null && item.Id == id);

        /// <summary>Replaces the list. Editor tools call this to collect every item asset automatically.</summary>
        public void SetItems(IEnumerable<ItemDefinition> items)
        {
            _items = new List<ItemDefinition>(items);
        }

        public static ItemCatalogue Create(params ItemDefinition[] items)
        {
            var catalogue = CreateInstance<ItemCatalogue>();
            catalogue.SetItems(items);
            return catalogue;
        }
    }
}

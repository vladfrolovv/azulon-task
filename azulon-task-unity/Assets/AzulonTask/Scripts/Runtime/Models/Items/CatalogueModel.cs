using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.Items
{
    [CreateAssetMenu(menuName = "Azulon Task/Item Catalogue", fileName = "ItemCatalogue")]
    public sealed class CatalogueModel : ScriptableObject
    {
        [SerializeField] private List<ItemModel> _items = new();

        public IReadOnlyList<ItemModel> Items => _items;

        public ItemModel FindById(string id) => _items.Find(item => item != null && item.Id == id);

        public void SetItems(IEnumerable<ItemModel> items)
        {
            _items = new List<ItemModel>(items);
        }

        public static CatalogueModel Create(params ItemModel[] items)
        {
            var catalogue = CreateInstance<CatalogueModel>();
            catalogue.SetItems(items);
            return catalogue;
        }
    }
}

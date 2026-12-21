using System.Collections.Generic;
using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.Session
{
    /// <summary>Picks the items for a house: more volume than the van holds, rarer items at later houses.</summary>
    public sealed class PileGenerator
    {
        private readonly ItemCatalogue _catalogue;
        private readonly PileSettings _settings;
        private readonly System.Random _random;

        public PileGenerator(ItemCatalogue catalogue, PileSettings settings, int seed)
        {
            _catalogue = catalogue;
            _settings = settings ? settings : PileSettings.Create();
            _random = new System.Random(seed);
        }

        public List<ItemDefinition> Generate(Vector3Int cargoSize, int houseIndex)
        {
            var candidates = new List<ItemDefinition>();
            foreach (var item in _catalogue.Items)
            {
                if (item != null && FitsVan(item.Size, cargoSize))
                    candidates.Add(item);
            }

            var pile = new List<ItemDefinition>();
            if (candidates.Count == 0)
                return pile;

            var targetCells = Mathf.CeilToInt(cargoSize.x * cargoSize.y * cargoSize.z * _settings.Overflow);
            var cells = 0;
            while (cells < targetCells && pile.Count < _settings.MaxItems)
            {
                var item = PickWeighted(candidates, houseIndex);
                pile.Add(item);
                cells += item.CellCount;
            }

            return pile;
        }

        private ItemDefinition PickWeighted(List<ItemDefinition> candidates, int houseIndex)
        {
            var total = 0f;
            foreach (var item in candidates)
                total += Weight(item, houseIndex);

            var roll = (float)_random.NextDouble() * total;
            foreach (var item in candidates)
            {
                roll -= Weight(item, houseIndex);
                if (roll <= 0f)
                    return item;
            }

            return candidates[candidates.Count - 1];
        }

        private float Weight(ItemDefinition item, int houseIndex)
        {
            var rarity = (int)item.Rarity;
            return _settings.RarityWeight(rarity) + rarity * houseIndex * _settings.RarityGrowthPerHouse;
        }

        private static bool FitsVan(Vector3Int item, Vector3Int van)
        {
            if (item.y > van.y)
                return false;
            return (item.x <= van.x && item.z <= van.z) || (item.z <= van.x && item.x <= van.z);
        }
    }
}

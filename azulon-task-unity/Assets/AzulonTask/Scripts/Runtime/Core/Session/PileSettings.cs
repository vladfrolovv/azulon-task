using UnityEngine;

namespace AzulonTask.Session
{
    /// <summary>Tunables for the pile of things outside each house.</summary>
    [CreateAssetMenu(menuName = "Azulon Task/Pile Settings", fileName = "PileSettings")]
    public sealed class PileSettings : ScriptableObject
    {
        [SerializeField, Range(1f, 3f), Tooltip("Pile volume compared to van volume. Above 1, not everything fits, so the player has to choose.")]
        private float _overflow = 1.5f;

        [SerializeField, Min(1)] private int _maxItems = 14;

        [SerializeField, Tooltip("Pick weight per rarity (Common, Uncommon, Rare, Epic) at the first house.")]
        private float[] _rarityWeights = { 60f, 25f, 10f, 3f };

        [SerializeField, Tooltip("Added to the rarer weights for every delivered house, so later houses get richer.")]
        private float _rarityGrowthPerHouse = 2f;

        public float Overflow => _overflow;
        public int MaxItems => _maxItems;
        public float RarityGrowthPerHouse => _rarityGrowthPerHouse;

        public float RarityWeight(int rarityIndex)
        {
            return rarityIndex >= 0 && rarityIndex < _rarityWeights.Length ? _rarityWeights[rarityIndex] : 0f;
        }

        public static PileSettings Create(float overflow = 1.5f, int maxItems = 14)
        {
            var settings = CreateInstance<PileSettings>();
            settings._overflow = overflow;
            settings._maxItems = maxItems;
            return settings;
        }
    }
}

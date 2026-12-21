using AzulonTask.Economy;
using AzulonTask.Items;
using AzulonTask.Progress;
using UnityEngine;

namespace AzulonTask.Session
{
    /// <summary>All game data in one place, so a scene needs a single reference.</summary>
    [CreateAssetMenu(menuName = "Azulon Task/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [SerializeField] private ItemCatalogue _catalogue;
        [SerializeField] private VanUpgradeTrack _vanUpgrades;
        [SerializeField] private PayoutSettings _payout;
        [SerializeField] private PileSettings _pile;

        public ItemCatalogue Catalogue => _catalogue;
        public VanUpgradeTrack VanUpgrades => _vanUpgrades;
        public PayoutSettings Payout => _payout;
        public PileSettings Pile => _pile;

        public static GameConfig Create(ItemCatalogue catalogue, VanUpgradeTrack vanUpgrades = null, PayoutSettings payout = null, PileSettings pile = null)
        {
            var config = CreateInstance<GameConfig>();
            config._catalogue = catalogue;
            config._vanUpgrades = vanUpgrades ? vanUpgrades : VanUpgradeTrack.Create();
            config._payout = payout ? payout : PayoutSettings.Create();
            config._pile = pile ? pile : PileSettings.Create();
            return config;
        }
    }
}

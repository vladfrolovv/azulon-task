using AzulonTask.Economy;
using AzulonTask.Items;
using AzulonTask.Progress;
using UnityEngine;

namespace AzulonTask.Game
{
    [CreateAssetMenu(menuName = "Azulon Task/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [SerializeField] private CatalogueModel _catalogue;
        [SerializeField] private VanUpgradeModel _vanUpgrades;
        [SerializeField] private PayoutSettings _payout;
        [SerializeField] private PileSettings _pile;

        public CatalogueModel Catalogue => _catalogue;
        public VanUpgradeModel VanUpgrades => _vanUpgrades;
        public PayoutSettings Payout => _payout;
        public PileSettings Pile => _pile;

        public static GameConfig Create(CatalogueModel catalogue, VanUpgradeModel vanUpgrades = null, PayoutSettings payout = null, PileSettings pile = null)
        {
            var config = CreateInstance<GameConfig>();
            config._catalogue = catalogue;
            config._vanUpgrades = vanUpgrades ? vanUpgrades : VanUpgradeModel.Create();
            config._payout = payout ? payout : PayoutSettings.Create();
            config._pile = pile ? pile : PileSettings.Create();
            return config;
        }
    }
}

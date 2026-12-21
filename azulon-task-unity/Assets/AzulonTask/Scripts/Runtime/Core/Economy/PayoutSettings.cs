using UnityEngine;

namespace AzulonTask.Economy
{
    /// <summary>Tunables for how a delivery is paid.</summary>
    [CreateAssetMenu(menuName = "Azulon Task/Payout Settings", fileName = "PayoutSettings")]
    public sealed class PayoutSettings : ScriptableObject
    {
        [SerializeField, Range(0f, 1f), Tooltip("Van fill needed for the 'Tight load' bonus.")]
        private float _tightLoadThreshold = 0.8f;

        [SerializeField, Range(0f, 1f), Tooltip("Bonus on the items' total for a tight load.")]
        private float _tightLoadBonus = 0.15f;

        [SerializeField, Range(0f, 2f), Tooltip("Bonus on the items' total when every cell is used.")]
        private float _perfectLoadBonus = 0.5f;

        [SerializeField, Range(0f, 2f), Tooltip("Extra pay for an item delivered for the first time ever (a new catalogue entry).")]
        private float _firstDeliveryBonus = 0.5f;

        public float TightLoadThreshold => _tightLoadThreshold;
        public float TightLoadBonus => _tightLoadBonus;
        public float PerfectLoadBonus => _perfectLoadBonus;
        public float FirstDeliveryBonus => _firstDeliveryBonus;

        public static PayoutSettings Create(float tightThreshold = 0.8f, float tightBonus = 0.15f, float perfectBonus = 0.5f, float firstDeliveryBonus = 0.5f)
        {
            var settings = CreateInstance<PayoutSettings>();
            settings._tightLoadThreshold = tightThreshold;
            settings._tightLoadBonus = tightBonus;
            settings._perfectLoadBonus = perfectBonus;
            settings._firstDeliveryBonus = firstDeliveryBonus;
            return settings;
        }
    }
}

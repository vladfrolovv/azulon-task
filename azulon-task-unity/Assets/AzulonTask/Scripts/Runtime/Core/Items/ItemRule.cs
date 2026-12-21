using AzulonTask.Cargo;
using UnityEngine;

namespace AzulonTask.Items
{
    /// <summary>
    /// A behaviour an item can carry. A rule can forbid a placement, change the item's payout, or both.
    /// Add a new behaviour by writing one subclass and creating its asset; nothing else changes.
    /// </summary>
    public abstract class ItemRule : ScriptableObject
    {
        [SerializeField] private string _displayName;
        [SerializeField, TextArea(2, 3)] private string _description;
        [SerializeField] private Sprite _icon;

        public string DisplayName => string.IsNullOrEmpty(_displayName) ? name : _displayName;
        public string Description => _description;
        public Sprite Icon => _icon;

        /// <summary>Called before an item with this rule is placed. Return a refusal to block the placement.</summary>
        public virtual PlacementCheck CheckPlacement(in PlacementQuery query) => PlacementCheck.Allowed;

        /// <summary>Called for live feedback and at delivery. Describes how this rule changes the item's payout now.</summary>
        public virtual RuleOutcome Evaluate(CargoGrid cargo, PlacedItem self) => RuleOutcome.None;
    }
}

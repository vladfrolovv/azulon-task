using AzulonTask.Cargo;
using UnityEngine;

namespace AzulonTask.Items
{
    public abstract class ItemRule : ScriptableObject
    {
        [SerializeField] private string _displayName;
        [SerializeField, TextArea(2, 3)] private string _description;
        [SerializeField] private Sprite _icon;

        public string DisplayName => string.IsNullOrEmpty(_displayName) ? name : _displayName;
        public string Description => _description;
        public Sprite Icon => _icon;

        public virtual PlacementCheck CheckPlacement(in PlacementQuery query) => PlacementCheck.Allowed;

        public virtual RuleOutcome Evaluate(CargoModel cargo, PlacedItemModel self) => RuleOutcome.None;
    }
}

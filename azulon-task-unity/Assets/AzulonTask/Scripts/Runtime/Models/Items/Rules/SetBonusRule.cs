using System.Collections.Generic;
using AzulonTask.Cargo;
using UnityEngine;

namespace AzulonTask.Items.Rules
{
    [CreateAssetMenu(menuName = "Azulon Task/Rules/Set Bonus", fileName = "SetBonusRule")]
    public sealed class SetBonusRule : ItemRule
    {
        [SerializeField] private string _setName = "Living room";
        [SerializeField] private List<ItemModel> _members = new();
        [SerializeField, Range(0f, 2f)] private float _bonus = 0.5f;

        public string SetName => _setName;
        public IReadOnlyList<ItemModel> Members => _members;

        public override RuleOutcome Evaluate(CargoModel cargo, PlacedItemModel self)
        {
            foreach (var member in _members)
            {
                if (member != null && !cargo.Contains(member))
                    return RuleOutcome.None;
            }

            return RuleOutcome.Good($"{_setName} set", multiplier: 1f + _bonus);
        }

        public static SetBonusRule Create(string setName, float bonus, params ItemModel[] members)
        {
            var rule = CreateInstance<SetBonusRule>();
            rule._setName = setName;
            rule._bonus = bonus;
            rule._members = new List<ItemModel>(members);
            return rule;
        }

        public void SetMembers(IEnumerable<ItemModel> members) => _members = new List<ItemModel>(members);
    }
}

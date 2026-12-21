using System.Collections.Generic;
using AzulonTask.Cargo;
using UnityEngine;

namespace AzulonTask.Items.Rules
{
    /// <summary>Pays a bonus when every item of a set travels in the same van, for example a sofa, a coffee table and a TV.</summary>
    [CreateAssetMenu(menuName = "Azulon Task/Rules/Set Bonus", fileName = "SetBonusRule")]
    public sealed class SetBonusRule : ItemRule
    {
        [SerializeField] private string _setName = "Living room";
        [SerializeField] private List<ItemDefinition> _members = new();
        [SerializeField, Range(0f, 2f)] private float _bonus = 0.5f;

        public string SetName => _setName;
        public IReadOnlyList<ItemDefinition> Members => _members;

        public override RuleOutcome Evaluate(CargoGrid cargo, PlacedItem self)
        {
            foreach (var member in _members)
            {
                if (member != null && !cargo.Contains(member))
                    return RuleOutcome.None;
            }

            return RuleOutcome.Good($"{_setName} set", multiplier: 1f + _bonus);
        }

        public static SetBonusRule Create(string setName, float bonus, params ItemDefinition[] members)
        {
            var rule = CreateInstance<SetBonusRule>();
            rule._setName = setName;
            rule._bonus = bonus;
            rule._members = new List<ItemDefinition>(members);
            return rule;
        }

        /// <summary>Lets editor tools and tests fill the set after the member items exist.</summary>
        public void SetMembers(IEnumerable<ItemDefinition> members) => _members = new List<ItemDefinition>(members);
    }
}

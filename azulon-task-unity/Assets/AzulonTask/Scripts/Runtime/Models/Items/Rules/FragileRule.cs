using AzulonTask.Cargo;
using UnityEngine;

namespace AzulonTask.Items.Rules
{
    [CreateAssetMenu(menuName = "Azulon Task/Rules/Fragile", fileName = "FragileRule")]
    public sealed class FragileRule : ItemRule
    {
        [SerializeField, Range(0f, 1f)] private float _intactBonus = 0.25f;

        public override RuleOutcome Evaluate(CargoModel cargo, PlacedItemModel self)
        {
            if (cargo.HasItemsOnTop(self))
                return RuleOutcome.Bad("Crushed!", multiplier: 0f);

            return RuleOutcome.Good("Intact", multiplier: 1f + _intactBonus);
        }
    }
}

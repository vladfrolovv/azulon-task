using AzulonTask.Cargo;
using UnityEngine;

namespace AzulonTask.Items.Rules
{
    /// <summary>Fragile items break when anything rests on top of them, and pay a bonus when they arrive intact.</summary>
    [CreateAssetMenu(menuName = "Azulon Task/Rules/Fragile", fileName = "FragileRule")]
    public sealed class FragileRule : ItemRule
    {
        [SerializeField, Range(0f, 1f)] private float _intactBonus = 0.25f;

        public override RuleOutcome Evaluate(CargoGrid cargo, PlacedItem self)
        {
            if (cargo.HasItemsOnTop(self))
                return RuleOutcome.Bad("Crushed!", multiplier: 0f);

            return RuleOutcome.Good("Intact", multiplier: 1f + _intactBonus);
        }
    }
}

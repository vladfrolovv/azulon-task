using AzulonTask.Cargo;
using UnityEngine;

namespace AzulonTask.Items.Rules
{
    /// <summary>Heavy items must stand on the van floor.</summary>
    [CreateAssetMenu(menuName = "Azulon Task/Rules/Heavy", fileName = "HeavyRule")]
    public sealed class HeavyRule : ItemRule
    {
        public override PlacementCheck CheckPlacement(in PlacementQuery query)
        {
            return query.Origin.y == 0
                ? PlacementCheck.Allowed
                : PlacementCheck.Refuse("Too heavy to stack: put it on the floor");
        }
    }
}

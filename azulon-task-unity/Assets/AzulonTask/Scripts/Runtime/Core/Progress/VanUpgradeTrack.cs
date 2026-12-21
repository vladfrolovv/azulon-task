using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.Progress
{
    /// <summary>One cargo size the player can buy.</summary>
    [Serializable]
    public struct CargoLevel
    {
        public string Name;
        [Tooltip("Cells: x = width, y = height, z = depth.")]
        public Vector3Int Size;
        [Min(0)] public int Price;

        public CargoLevel(string name, Vector3Int size, int price)
        {
            Name = name;
            Size = size;
            Price = price;
        }
    }

    /// <summary>The van upgrades in order. Level 0 is the van the player starts with.</summary>
    [CreateAssetMenu(menuName = "Azulon Task/Van Upgrade Track", fileName = "VanUpgradeTrack")]
    public sealed class VanUpgradeTrack : ScriptableObject
    {
        [SerializeField] private List<CargoLevel> _levels = new()
        {
            new CargoLevel("Starter van", new Vector3Int(3, 2, 4), 0),
            new CargoLevel("Longer box", new Vector3Int(3, 2, 5), 150),
            new CargoLevel("High roof", new Vector3Int(3, 3, 5), 400),
            new CargoLevel("Moving truck", new Vector3Int(4, 3, 6), 900),
        };

        public IReadOnlyList<CargoLevel> Levels => _levels;
        public int MaxLevel => _levels.Count - 1;

        public CargoLevel Get(int level) => _levels[Mathf.Clamp(level, 0, MaxLevel)];

        public static VanUpgradeTrack Create(params CargoLevel[] levels)
        {
            var track = CreateInstance<VanUpgradeTrack>();
            if (levels.Length > 0)
                track._levels = new List<CargoLevel>(levels);
            return track;
        }
    }
}

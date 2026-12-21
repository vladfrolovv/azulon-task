using System.Collections.Generic;
using AzulonTask.Items;
using AzulonTask.Items.Rules;
using AzulonTask.Session;
using AzulonTask.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AzulonTask.Tests.Content
{
    /// <summary>Checks the real content assets: every item is complete, fits the starter van and has a prefab that follows the contract.</summary>
    public sealed class ContentTests
    {
        private const string GameConfigPath = "Assets/AzulonTask/Content/GameConfig.asset";
        private const float Epsilon = 0.01f;

        // Only the shipped content: sandbox scenes keep their own stand-in items and rules.
        private static readonly string[] ContentFolders = { "Assets/AzulonTask/Content" };

        private static GameConfig Config => AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);

        private static IEnumerable<ItemDefinition> AllItems()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(ItemDefinition), ContentFolders))
                yield return AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
        }

        /// <summary>True when the display name was filled in, not just falling back to the asset name.</summary>
        private static bool HasDisplayName(Object asset)
        {
            return !string.IsNullOrWhiteSpace(new SerializedObject(asset).FindProperty("_displayName").stringValue);
        }

        [Test]
        public void Game_config_references_all_its_parts()
        {
            var config = Config;
            Assert.IsNotNull(config, "GameConfig asset is missing");
            Assert.IsNotNull(config.Catalogue);
            Assert.IsNotNull(config.VanUpgrades);
            Assert.IsNotNull(config.Payout);
            Assert.IsNotNull(config.Pile);
        }

        [Test]
        public void Catalogue_holds_every_item_asset_once()
        {
            var catalogue = Config.Catalogue.Items;
            var all = new List<ItemDefinition>(AllItems());
            Assert.Greater(all.Count, 30);
            Assert.AreEqual(all.Count, catalogue.Count, "Run Azulon Task > Content > Collect Items Into Catalogue");
            foreach (var item in all)
                Assert.Contains(item, (System.Collections.ICollection)catalogue, item.name);
        }

        [Test]
        public void Item_ids_are_unique()
        {
            var ids = new HashSet<string>();
            foreach (var item in AllItems())
                Assert.IsTrue(ids.Add(item.Id), $"Duplicate id {item.Id}");
        }

        [Test]
        public void Every_item_has_name_description_icon_prefab_and_value()
        {
            foreach (var item in AllItems())
            {
                Assert.IsTrue(HasDisplayName(item), $"{item.name} has no display name");
                Assert.IsFalse(string.IsNullOrWhiteSpace(item.Description), $"{item.name} has no description");
                Assert.IsNotNull(item.Icon, $"{item.name} has no icon");
                Assert.IsNotNull(item.Prefab, $"{item.name} has no prefab");
                Assert.Greater(item.Value, 0, $"{item.name} is worth nothing");
            }
        }

        [Test]
        public void Every_item_fits_the_starter_van()
        {
            var van = Config.VanUpgrades.Get(0).Size;
            foreach (var item in AllItems())
            {
                var size = item.Size;
                var fitsFlat = size.x <= van.x && size.z <= van.z;
                var fitsTurned = size.z <= van.x && size.x <= van.z;
                Assert.IsTrue(size.y <= van.y && (fitsFlat || fitsTurned), $"{item.name} ({size}) does not fit the starter van ({van})");
            }
        }

        [Test]
        public void Prefab_root_has_a_box_collider_matching_the_footprint_and_no_rigidbody()
        {
            foreach (var item in AllItems())
            {
                var footprint = (Vector3)item.Size * CargoBay.DefaultCellSize;
                var root = item.Prefab;
                Assert.IsNull(root.GetComponent<Rigidbody>(), $"{item.name}: the packing view adds physics, not the prefab");

                var box = root.GetComponent<BoxCollider>();
                Assert.IsNotNull(box, $"{item.name} has no box collider on its root");
                Assert.That(Vector3.Distance(box.center, footprint * 0.5f), Is.LessThan(Epsilon), $"{item.name} collider centre");
                for (var axis = 0; axis < 3; axis++)
                {
                    Assert.That(box.size[axis], Is.LessThanOrEqualTo(footprint[axis] + Epsilon), $"{item.name} collider is larger than its footprint");
                    Assert.That(box.size[axis], Is.GreaterThan(footprint[axis] - 0.1f), $"{item.name} collider is much smaller than its footprint");
                }
            }
        }

        [Test]
        public void Prefab_model_sits_inside_its_footprint_on_the_floor()
        {
            foreach (var item in AllItems())
            {
                var footprint = new Bounds((Vector3)item.Size * (CargoBay.DefaultCellSize * 0.5f), (Vector3)item.Size * CargoBay.DefaultCellSize);
                footprint.Expand(Epsilon * 2f);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(item.Prefab);
                try
                {
                    var renderers = instance.GetComponentsInChildren<Renderer>();
                    Assert.IsNotEmpty(renderers, $"{item.name} has no visible model");
                    var bounds = renderers[0].bounds;
                    foreach (var renderer in renderers)
                        bounds.Encapsulate(renderer.bounds);

                    Assert.IsTrue(footprint.Contains(bounds.min) && footprint.Contains(bounds.max), $"{item.name} model {bounds} leaves its footprint {footprint}");
                    Assert.That(bounds.min.y, Is.EqualTo(0f).Within(Epsilon), $"{item.name} does not stand on the floor");
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
        }

        [Test]
        public void Item_sizes_spread_from_one_cell_to_big_pieces()
        {
            var smallest = int.MaxValue;
            var largest = 0;
            foreach (var item in AllItems())
            {
                smallest = Mathf.Min(smallest, item.CellCount);
                largest = Mathf.Max(largest, item.CellCount);
            }

            Assert.AreEqual(1, smallest);
            Assert.GreaterOrEqual(largest, 6);
        }

        [Test]
        public void Rules_have_names_and_descriptions_and_sets_have_members_that_carry_them()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(ItemRule), ContentFolders))
            {
                var rule = AssetDatabase.LoadAssetAtPath<ItemRule>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsTrue(HasDisplayName(rule), $"{rule.name} has no display name");
                Assert.IsFalse(string.IsNullOrWhiteSpace(rule.Description), $"{rule.name} has no description");

                if (rule is SetBonusRule set)
                {
                    Assert.GreaterOrEqual(set.Members.Count, 2, $"{rule.name} needs at least two members");
                    var cells = 0;
                    foreach (var member in set.Members)
                    {
                        Assert.IsNotNull(member, $"{rule.name} has an empty member slot");
                        Assert.Contains(rule, (System.Collections.ICollection)member.Rules, $"{member.name} is in {rule.name} but does not carry the rule");
                        cells += member.CellCount;
                    }

                    var van = Config.VanUpgrades.Get(0).Size;
                    Assert.LessOrEqual(cells, van.x * van.y * van.z, $"{rule.name} can never be completed in the starter van");
                }
            }
        }

        [Test]
        public void Pile_holds_more_than_the_van_at_every_van_level()
        {
            var config = Config;
            const int runs = 50;
            foreach (var level in config.VanUpgrades.Levels)
            {
                var van = level.Size;
                var cells = 0;
                for (var seed = 0; seed < runs; seed++)
                {
                    foreach (var item in new PileGenerator(config.Catalogue, config.Pile, seed).Generate(van, 0))
                        cells += item.CellCount;
                }

                Assert.Greater((float)cells / runs, van.x * van.y * van.z * 1.2f, $"{level.Name}: the pile should not fit the van, so the player has to choose");
            }
        }
    }
}

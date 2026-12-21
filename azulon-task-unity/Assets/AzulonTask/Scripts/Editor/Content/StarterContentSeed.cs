using System.Collections.Generic;
using AzulonTask.Economy;
using AzulonTask.Items;
using AzulonTask.Items.Rules;
using AzulonTask.Progress;
using AzulonTask.Session;
using UnityEditor;
using UnityEngine;

namespace AzulonTask.Editor.Content
{
    /// <summary>
    /// One-time bootstrap of the starter content: items, rules, sets and config assets.
    /// It only creates assets that are missing, so after the first run the assets are the source of truth:
    /// edit them in the inspector, not here. New items do not need this file (see wiki/workflows/add-an-item.md).
    /// </summary>
    public static class StarterContentSeed
    {
        private const string Furniture = "Assets/AzulonTask/Art/Kenney/Furniture/";
        private const string Shop = "Assets/AzulonTask/Art/Kenney/Shop/";
        private const string Arcade = "Assets/AzulonTask/Art/Kenney/Arcade/";

        private enum Tag { None = 0, Heavy = 1, Fragile = 2, HeavyFragile = 3 }

        private readonly struct Seed
        {
            public readonly string Id, Model, Name, Description;
            public readonly Rarity Rarity;
            public readonly int Value;
            public readonly Tag Tag;
            public readonly float Scale;
            public readonly float Yaw;

            public Seed(string id, string model, string name, Rarity rarity, int value, Tag tag, string description, float scale = 1f, float yaw = 0f)
            {
                Yaw = yaw;
                Id = id;
                Model = model;
                Name = name;
                Rarity = rarity;
                Value = value;
                Tag = tag;
                Description = description;
                Scale = scale;
            }
        }

        // Value per cell: commons about 8-15, uncommons about 15-25, rares 30-55 (small and dense), epics 45-60 but bulky.
        private static readonly Seed[] Items =
        {
            // Common
            new("cardboard-box", Furniture + "cardboardBoxClosed.fbx", "Mystery Box", Rarity.Common, 8, Tag.None,
                "Taped shut and labelled \"misc\". Nobody remembers what is inside, and nobody dares to check."),
            new("chair", Furniture + "chair.fbx", "Kitchen Chair", Rarity.Common, 10, Tag.None,
                "Four legs, one wobble. It has heard every family argument since 1998."),
            new("chair-cushion", Furniture + "chairCushion.fbx", "Cushioned Chair", Rarity.Common, 12, Tag.None,
                "Like the kitchen chair, but someone finally cared about your back."),
            new("radio", Furniture + "radio.fbx", "Old Radio", Rarity.Common, 14, Tag.None,
                "Gets one station, and it is mostly weather. Grandpa swears by it."),
            new("shopping-cart", Shop + "shopping-cart.fbx", "Shopping Cart", Rarity.Common, 9, Tag.None,
                "Nobody knows how it got into the living room. It is coming along anyway.", 0.93f),
            new("side-table", Furniture + "sideTable.fbx", "Side Table", Rarity.Common, 11, Tag.None,
                "Holds exactly one lamp, one mug and forty-two loose keys.", 0.93f),
            new("lounge-chair", Furniture + "loungeChair.fbx", "Armchair", Rarity.Common, 15, Tag.None,
                "Shaped exactly like the person who sat in it for twenty years."),
            new("potted-plant", Furniture + "pottedPlant.fbx", "Potted Plant", Rarity.Common, 12, Tag.Fragile,
                "Watered every morning, talked to every night. Handle with love.", 0.76f),
            new("desk", Furniture + "desk.fbx", "Writing Desk", Rarity.Common, 22, Tag.None,
                "Home of three unfinished novels and one very sticky drawer."),
            new("tv-cabinet", Furniture + "cabinetTelevision.fbx", "TV Cabinet", Rarity.Common, 20, Tag.None,
                "Low, long and full of cables that lead nowhere."),
            new("coffee-table", Furniture + "tableCoffee.fbx", "Coffee Table", Rarity.Common, 20, Tag.None,
                "Proudly covered in cup rings. Each one tells a story."),
            new("bed-single", Furniture + "bedSingle.fbx", "Single Bed", Rarity.Common, 22, Tag.None,
                "Narrow, squeaky and still the comfiest place on earth.", 0.87f),
            new("table-round", Furniture + "tableRound.fbx", "Round Table", Rarity.Common, 34, Tag.None,
                "No head of the table, so no arguments. In theory."),
            new("bookcase", Furniture + "bookcaseClosedWide.fbx", "Wide Bookcase", Rarity.Common, 36, Tag.Heavy,
                "Closed doors hide a library of cookbooks nobody has opened."),

            // Uncommon
            new("microwave", Furniture + "kitchenMicrowave.fbx", "Microwave", Rarity.Uncommon, 22, Tag.Fragile,
                "Pings like a tiny celebration every time the soup is ready."),
            new("toilet", Furniture + "toilet.fbx", "Toilet", Rarity.Uncommon, 20, Tag.Heavy,
                "Yes, really. Somebody has to move it. Lid down, please."),
            new("washer", Furniture + "washer.fbx", "Washing Machine", Rarity.Uncommon, 26, Tag.Heavy,
                "Eats one sock per wash. A fair price for clean shirts."),
            new("tv-vintage", Furniture + "televisionVintage.fbx", "Vintage TV", Rarity.Uncommon, 24, Tag.Fragile,
                "Needs a gentle slap to show colours. Collectors love it anyway."),
            new("computer-screen", Furniture + "computerScreen.fbx", "Computer Screen", Rarity.Uncommon, 26, Tag.Fragile,
                "Still shows a half-written email. Do not read it."),
            new("flower-display", Shop + "display-flowers.fbx", "Flower Display", Rarity.Uncommon, 22, Tag.Fragile,
                "A whole spring in a few pots. One bump and it is autumn.", 0.62f),
            new("sofa", Furniture + "loungeSofa.fbx", "Lounge Sofa", Rarity.Uncommon, 34, Tag.None,
                "Has swallowed three remotes, two phones and a sandwich. Still hungry."),
            new("fridge", Furniture + "kitchenFridge.fbx", "Fridge", Rarity.Uncommon, 36, Tag.Heavy,
                "Still cold, still humming, still hiding that one mystery jar."),
            new("floor-lamp", Furniture + "lampRoundFloor.fbx", "Floor Lamp", Rarity.Uncommon, 30, Tag.Fragile,
                "Tall, thin and dramatic. Lights up any room and every mood."),
            new("speaker", Furniture + "speaker.fbx", "Tall Speaker", Rarity.Uncommon, 32, Tag.None,
                "Built for parties. The neighbours will be glad to see it go."),
            new("sofa-corner", Furniture + "loungeSofaLong.fbx", "Corner Sofa", Rarity.Uncommon, 62, Tag.None,
                "Seats the whole family, the dog, and the dog's best friend."),
            new("bathtub", Furniture + "bathtub.fbx", "Bathtub", Rarity.Uncommon, 90, Tag.Heavy,
                "Cast iron, curly feet and the weight of a small car."),
            new("bed-double", Furniture + "bedDouble.fbx", "Double Bed", Rarity.Uncommon, 96, Tag.None,
                "Big, soft and impossible to steer around corners."),

            // Rare: small and dense in value
            new("teddy-bear", Furniture + "bear.fbx", "Antique Teddy", Rarity.Rare, 55, Tag.None,
                "Missing one eye, loved twice as hard. Worth a small fortune to the right person."),
            new("tv-flat", Furniture + "televisionModern.fbx", "Flat-Screen TV", Rarity.Rare, 80, Tag.Fragile,
                "Thin as a pancake and pricey as a holiday. Stack nothing on it."),
            new("vending-machine", Arcade + "vending-machine.fbx", "Vending Machine", Rarity.Rare, 90, Tag.Heavy,
                "Every snack costs exact change. It takes your coins either way.", yaw: 180f),
            new("gacha-machine", Shop + "gacha-machine.fbx", "Gacha Machine", Rarity.Rare, 110, Tag.None,
                "Full of tiny capsules and tiny surprises. Shake it gently."),
            new("fridge-large", Furniture + "kitchenFridgeLarge.fbx", "Double Fridge", Rarity.Rare, 120, Tag.Heavy,
                "Two doors, an ice maker and the weight of a grand piano."),

            // Epic: very valuable, very bulky
            new("arcade-machine", Arcade + "arcade-machine.fbx", "Arcade Cabinet", Rarity.Epic, 220, Tag.Heavy,
                "The high score from 1989 still stands. Someone wants it back badly.", yaw: 180f),
            new("pinball", Arcade + "pinball.fbx", "Pinball Machine", Rarity.Epic, 240, Tag.Heavy,
                "Lights, bells and a tilt alarm with a temper.", yaw: 180f),
            new("claw-machine", Arcade + "claw-machine.fbx", "Claw Machine", Rarity.Epic, 380, Tag.Heavy,
                "The claw has never won a single prize. Now it is the prize."),
        };

        private readonly struct SetSeed
        {
            public readonly string File, Name, Description;
            public readonly float Bonus;
            public readonly string[] Members;

            public SetSeed(string file, string name, float bonus, string description, params string[] members)
            {
                File = file;
                Name = name;
                Bonus = bonus;
                Description = description;
                Members = members;
            }
        }

        private static readonly SetSeed[] Sets =
        {
            new("SetLivingRoom", "Living room", 0.5f,
                "Sofa, coffee table and flat-screen TV in one van: +50% on each of them.", "sofa", "coffee-table", "tv-flat"),
            new("SetKitchen", "Kitchen", 0.4f,
                "Fridge and microwave in one van: +40% on each of them.", "fridge", "microwave"),
            new("SetGameCorner", "Game corner", 0.5f,
                "Arcade cabinet and pinball machine in one van: +50% on each of them.", "arcade-machine", "pinball"),
        };

        [MenuItem("Azulon Task/Content/Create Missing Starter Content")]
        public static void CreateMissing()
        {
            ContentPaths.EnsureFolder(ContentPaths.Items);
            ContentPaths.EnsureFolder(ContentPaths.Rules);
            ContentPaths.EnsureFolder(ContentPaths.Settings);
            IconImporter.ReimportAll();

            var heavy = LoadOrCreate<HeavyRule>($"{ContentPaths.Rules}/Heavy.asset", out var heavyIsNew);
            if (heavyIsNew)
                ItemAssetEditing.SetText(heavy, "Heavy", "Too heavy to stack. It must stand on the van floor.");

            var fragile = LoadOrCreate<FragileRule>($"{ContentPaths.Rules}/Fragile.asset", out var fragileIsNew);
            if (fragileIsNew)
                ItemAssetEditing.SetText(fragile, "Fragile", "Pays +25% if it arrives with nothing on top. Put something on it and it breaks: no pay.");

            var settings = ItemBakeSettings.LoadOrCreate();
            var byId = new Dictionary<string, ItemDefinition>();
            foreach (var seed in Items)
                byId[seed.Id] = CreateItemIfMissing(seed, settings, heavy, fragile);

            foreach (var set in Sets)
                CreateSetIfMissing(set, byId);

            CreateConfigIfMissing(CatalogueCollector.Collect());
            AssetDatabase.SaveAssets();
        }

        private static ItemDefinition CreateItemIfMissing(Seed seed, ItemBakeSettings settings, ItemRule heavy, ItemRule fragile)
        {
            var path = $"{ContentPaths.Items}/{seed.Id}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (existing != null)
                return existing;

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(seed.Model);
            if (model == null)
            {
                Debug.LogError($"[Content] Model not found for {seed.Id}: {seed.Model}");
                return null;
            }

            var item = ItemPrefabBaker.CreateItem(model, seed.Id, settings, seed.Scale, seed.Yaw);
            ItemAssetEditing.SetText(item, seed.Name, seed.Description);
            ItemAssetEditing.SetItemData(item, seed.Id, seed.Rarity, seed.Value, item.Size);
            if ((seed.Tag & Tag.Heavy) != 0)
                ItemAssetEditing.AddRule(item, heavy);
            if ((seed.Tag & Tag.Fragile) != 0)
                ItemAssetEditing.AddRule(item, fragile);
            return item;
        }

        private static void CreateSetIfMissing(SetSeed set, Dictionary<string, ItemDefinition> items)
        {
            var rule = LoadOrCreate<SetBonusRule>($"{ContentPaths.Rules}/{set.File}.asset", out var isNew);
            if (!isNew)
                return;

            var members = new List<ItemDefinition>();
            foreach (var id in set.Members)
            {
                if (items.TryGetValue(id, out var member) && member != null)
                    members.Add(member);
            }

            ItemAssetEditing.SetText(rule, $"{set.Name} set", set.Description);
            ItemAssetEditing.SetSetBonus(rule, set.Name, set.Bonus, members);
            foreach (var member in members)
                ItemAssetEditing.AddRule(member, rule);
        }

        private static void CreateConfigIfMissing(ItemCatalogue catalogue)
        {
            var upgrades = LoadOrCreate<VanUpgradeTrack>($"{ContentPaths.Settings}/VanUpgradeTrack.asset", out var upgradesAreNew);
            if (upgradesAreNew)
                TuneUpgradePrices(upgrades);
            var payout = LoadOrCreate<PayoutSettings>($"{ContentPaths.Settings}/PayoutSettings.asset", out _);
            var pile = LoadOrCreate<PileSettings>($"{ContentPaths.Settings}/PileSettings.asset", out var pileIsNew);
            if (pileIsNew)
                TunePile(pile);

            var config = LoadOrCreate<GameConfig>(ContentPaths.GameConfig, out var configIsNew);
            if (!configIsNew)
                return;

            var so = new SerializedObject(config);
            so.FindProperty("_catalogue").objectReferenceValue = catalogue;
            so.FindProperty("_vanUpgrades").objectReferenceValue = upgrades;
            so.FindProperty("_payout").objectReferenceValue = payout;
            so.FindProperty("_pile").objectReferenceValue = pile;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Pick weights are per item, and commons outnumber the rest, so they get a lower weight than the code default.
        /// The cap on items is high enough that the pile holds more than the van at every van level
        /// (the generator stops at 1.5 vans of cells first, so the starter pile stays about 17 items).
        /// </summary>
        private static void TunePile(PileSettings pile)
        {
            var so = new SerializedObject(pile);
            so.FindProperty("_maxItems").intValue = 48;
            var weights = so.FindProperty("_rarityWeights");
            weights.arraySize = 4;
            float[] values = { 30f, 20f, 14f, 6f };
            for (var i = 0; i < values.Length; i++)
                weights.GetArrayElementAtIndex(i).floatValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// A starter van load pays about 300-450 coins, so the first upgrade comes after one or two houses
        /// and the moving truck after about six.
        /// </summary>
        private static void TuneUpgradePrices(VanUpgradeTrack track)
        {
            var so = new SerializedObject(track);
            var levels = so.FindProperty("_levels");
            int[] prices = { 0, 250, 700, 1600 };
            for (var i = 0; i < prices.Length && i < levels.arraySize; i++)
                levels.GetArrayElementAtIndex(i).FindPropertyRelative("Price").intValue = prices[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T LoadOrCreate<T>(string path, out bool isNew) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            isNew = asset == null;
            if (isNew)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }
    }
}

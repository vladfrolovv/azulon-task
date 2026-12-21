using System.Collections.Generic;
using System.Text;
using AzulonTask.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static AzulonTask.Editor.UI.UiKit;

namespace AzulonTask.Editor.UI
{
    /// <summary>
    /// Builds <c>Prefabs/UI/GameUI.prefab</c> in code: canvas, HUD, packing panel, item card, toasts, receipt with the
    /// upgrade card, catalogue and confetti, all wired to their views. Run again after changing the layout.
    /// </summary>
    public static class GameUiPrefabBuilder
    {
        public const string PrefabPath = "Assets/AzulonTask/Prefabs/UI/GameUI.prefab";

        private static UiKit _kit;
        private static UiTheme T => _kit.Theme;

        public static GameObject Build(UiTheme theme)
        {
            _kit = new UiKit(theme);
            var root = new GameObject("GameUI", typeof(RectTransform));
            root.layer = LayerMask.NameToLayer("UI");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            var sounds = Add<UiSounds>(root.transform,
                ("_source", audio),
                ("_click", UiAssetsBuilder.Clip("click-a")),
                ("_tick", UiAssetsBuilder.Clip("tap-a")),
                ("_pop", UiAssetsBuilder.Clip("click-b")),
                ("_success", UiAssetsBuilder.Clip("switch-a")),
                ("_error", UiAssetsBuilder.Clip("switch-b")));

            var rect = (RectTransform)root.transform;
            // Draw order: world-facing panels, then the receipt, then the HUD (its coins count up over the receipt),
            // then the catalogue, toasts and confetti on top.
            var packing = BuildPacking(rect);
            var card = BuildItemCard(rect);
            var receipt = BuildReceipt(rect);
            var hud = BuildHud(rect);
            var catalogue = BuildCatalogue(rect);
            var toasts = BuildToasts(rect);
            var confetti = BuildConfetti(rect);

            Add<GameUI>(root.transform,
                ("_theme", theme),
                ("_sounds", sounds),
                ("_hud", hud),
                ("_packing", packing),
                ("_itemCard", card),
                ("_toasts", toasts),
                ("_receipt", receipt),
                ("_catalogue", catalogue),
                ("_confetti", confetti));

            Validate(root);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PrefabPath)!);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[UI] Built {PrefabPath}");
            return prefab;
        }

        // ---------------------------------------------------------------- HUD

        /// <summary>The soft white pill every HUD piece, the packing panel and the tooltip sit on.</summary>
        private static Image Pill(RectTransform parent, string name, float alpha = 0.94f)
        {
            var color = T.PanelColor;
            color.a = alpha;
            return _kit.Rounded(parent, name, color, 1.6f);
        }

        private const float HudTop = -24f;
        private const float HudHeight = 64f;

        private static HudView BuildHud(RectTransform root)
        {
            var hud = Fill(Rect("Hud", root));

            var coinsPill = At(Pill(hud, "Coins").rectTransform, new Vector2(0f, 1f), new Vector2(24f, HudTop), new Vector2(220f, HudHeight));
            var coinIcon = At(_kit.Icon(coinsPill, "CoinIcon", T.Coin).rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 1f), new Vector2(44f, 44f));
            var coins = _kit.Text(coinsPill, "Value", "0", 34f, T.Ink);
            At(coins.rectTransform, new Vector2(0f, 0.5f), new Vector2(66f, 0f), new Vector2(146f, 52f));
            NoWrap(coins);
            var countUp = Add<CountUpLabel>(coins, ("_label", coins));
            var delta = _kit.Text(hud, "CoinsDelta", "+0", 28f, T.Good);
            At(delta.rectTransform, new Vector2(0f, 1f), new Vector2(90f, -94f), new Vector2(220f, 40f));
            NoWrap(delta);

            var vanPill = At(Pill(hud, "Van").rectTransform, new Vector2(0f, 1f), new Vector2(260f, HudTop), new Vector2(300f, HudHeight));
            var levelChip = At(_kit.Rounded(vanPill, "LevelChip", T.Accent, 2.4f).rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(62f, 44f));
            var level = _kit.Text(levelChip, "Label", "LV 1", 18f, T.Ink, TextAlignmentOptions.Center);
            Fill(level.rectTransform, 2f, 2f, 0f, 2f);
            NoWrap(level);
            var van = _kit.Text(vanPill, "Name", "Starter van", 24f, T.Ink);
            Fill(van.rectTransform, 86f, 16f, 0f, 2f);
            NoWrap(van);
            van.enableAutoSizing = true;
            van.fontSizeMin = 16f;
            van.fontSizeMax = 24f;

            // Hidden unless the next van level can be bought right now (between houses).
            var upgrade = _kit.Button(hud, "Buy", T.Rounded, T.Good, "", 20f, Color.white, out var upgradeTitle);
            upgrade.image.pixelsPerUnitMultiplier = 1.6f;
            var upgradeRect = At((RectTransform)upgrade.transform, new Vector2(0f, 1f), new Vector2(576f, HudTop), new Vector2(190f, HudHeight));
            Object.DestroyImmediate(upgradeTitle.gameObject);
            At(_kit.Icon(upgradeRect, "Arrow", T.IconArrowUp, Color.white).rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(34f, 34f));
            At(_kit.Icon(upgradeRect, "Coin", T.Coin).rectTransform, new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(30f, 30f));
            var upgradePrice = _kit.Text(upgradeRect, "Price", "0", 28f, Color.white);
            At(upgradePrice.rectTransform, new Vector2(0f, 0.5f), new Vector2(94f, 0f), new Vector2(90f, 44f));
            NoWrap(upgradePrice);

            var catalogueImage = Pill(hud, "CatalogueButton");
            At(catalogueImage.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, HudTop), new Vector2(210f, HudHeight));
            var catalogueButton = Clickable(catalogueImage);
            At(_kit.Icon(catalogueImage.rectTransform, "Star", T.Star).rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 4f), new Vector2(38f, 38f));
            var collection = _kit.Text(catalogueImage.rectTransform, "Value", "0 / 0", 26f, T.Ink);
            At(collection.rectTransform, new Vector2(0f, 1f), new Vector2(60f, -6f), new Vector2(136f, 36f));
            NoWrap(collection);
            var bar = BuildBar(catalogueImage.rectTransform, "Progress", T.PanelSoft, T.Epic);
            var barRect = (RectTransform)bar.transform;
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(1f, 0f);
            barRect.pivot = new Vector2(0.5f, 0f);
            barRect.offsetMin = new Vector2(62f, 12f);
            barRect.offsetMax = new Vector2(-16f, 22f);

            return Add<HudView>(hud,
                ("_coins", countUp),
                ("_coinsPill", coinsPill),
                ("_coinIcon", coinIcon),
                ("_coinsDelta", delta),
                ("_van", van),
                ("_vanLevel", level),
                ("_vanPill", vanPill),
                ("_upgradeButton", upgrade),
                ("_upgradeRect", upgradeRect),
                ("_upgradePrice", upgradePrice),
                ("_collection", collection),
                ("_collectionBar", bar),
                ("_catalogueButton", catalogueButton));
        }

        // ---------------------------------------------------------------- Packing panel

        private static PackingPanelView BuildPacking(RectTransform root)
        {
            var host = Fill(Rect("Packing", root));
            var panel = At(Pill(host, "Panel").rectTransform, new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(340f, 218f), new Vector2(1f, 0f));
            var group = Group(panel.gameObject);

            var payBlock = Rect("Pay", panel);
            TopRow(payBlock, 14f, 56f, 18f, 18f);
            At(_kit.Icon(payBlock, "Coin", T.Coin).rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(42f, 42f));
            var pay = _kit.Text(payBlock, "Value", "0", 44f, T.Ink);
            At(pay.rectTransform, new Vector2(0f, 0.5f), new Vector2(52f, 0f), new Vector2(190f, 56f));
            NoWrap(pay);
            var payCount = Add<CountUpLabel>(pay, ("_label", pay));
            var fillPercent = _kit.Text(payBlock, "FillPercent", "0%", 24f, T.Muted, TextAlignmentOptions.MidlineRight);
            At(fillPercent.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(80f, 40f));
            NoWrap(fillPercent);

            var barArea = Rect("FillArea", panel);
            TopRow(barArea, 78f, 12f, 20f, 20f);
            var bar = BuildBar(barArea, "FillBar", T.PanelSoft, T.Info);
            Fill((RectTransform)bar.transform);
            var tightMarker = Marker(barArea, "TightMarker", T.Tight);
            var perfectMarker = Marker(barArea, "PerfectMarker", T.Perfect);

            var grade = _kit.Text(panel, "Grade", "Fill 80% for +15%", 17f, T.Muted);
            TopRow(grade.rectTransform, 98f, 26f, 20f, 100f);
            NoWrap(grade);
            var rotateHint = _kit.Text(panel, "RotateHint", "R rotate", 14f, T.Muted, TextAlignmentOptions.MidlineRight);
            TopRow(rotateHint.rectTransform, 98f, 26f, 200f, 20f);
            rotateHint.characterSpacing = 2f;
            rotateHint.alpha = 0.7f;
            NoWrap(rotateHint);

            var deliver = _kit.Button(panel, "Deliver", T.ButtonDepth, T.Accent, "Deliver", 32f, T.Ink, out var deliverLabel);
            var deliverColors = deliver.colors;
            deliverColors.disabledColor = Color.white;
            deliver.colors = deliverColors;
            BottomRow((RectTransform)deliver.transform, 14f, 70f, 14f, 14f);
            var deliverIcon = _kit.Icon(deliver.transform, "Icon", T.IconPlay, T.Ink);
            At(deliverIcon.rectTransform, new Vector2(1f, 0.5f), new Vector2(-24f, 5f), new Vector2(28f, 28f));

            return Add<PackingPanelView>(host,
                ("_panel", panel),
                ("_group", group),
                ("_pay", payCount),
                ("_payBlock", payBlock),
                ("_fillBar", bar),
                ("_tightMarker", tightMarker),
                ("_perfectMarker", perfectMarker),
                ("_grade", grade),
                ("_fillPercent", fillPercent),
                ("_deliverButton", deliver),
                ("_deliverRect", deliver.transform),
                ("_deliverLabel", deliverLabel),
                ("_deliverIcon", deliverIcon.gameObject));
        }
        // ---------------------------------------------------------------- Item details (card and catalogue)

        private static ItemDetailsView BuildItemDetails(RectTransform parent, RectOffset padding)
        {
            var details = Rect("Details", parent);
            Vertical(details.gameObject, 14f, padding);

            var header = Rect("Header", details);
            Size(header, -1f, 124f, -1f, 0f);
            var iconBackground = _kit.Rounded(header, "IconBackground", Color.white);
            At(iconBackground.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(124f, 124f));
            var icon = _kit.Icon(iconBackground.rectTransform, "Icon", null);
            Fill(icon.rectTransform, 10f, 10f, 10f, 10f);
            var name = _kit.Text(header, "Name", "Item", 34f, T.Ink, TextAlignmentOptions.TopLeft);
            TopRow(name.rectTransform, 2f, 76f, 142f);
            name.enableAutoSizing = true;
            name.fontSizeMin = 22f;
            name.fontSizeMax = 34f;

            var chips = Rect("Chips", header);
            chips.anchorMin = new Vector2(0f, 0f);
            chips.anchorMax = new Vector2(1f, 0f);
            chips.pivot = new Vector2(0f, 0f);
            chips.offsetMin = new Vector2(142f, 4f);
            chips.offsetMax = new Vector2(0f, 40f);
            var chipLayout = Horizontal(chips.gameObject, 8f);
            chipLayout.childControlHeight = true;
            chipLayout.childForceExpandHeight = true;
            var rarityChip = Chip(chips, "RarityChip", T.Common, "COMMON", out var rarity);
            var newBadge = Chip(chips, "NewBadge", T.New, "NEW!", out _);

            var description = _kit.Text(details, "Description", "", 21f, T.Ink, TextAlignmentOptions.TopLeft, body: true);
            description.overflowMode = TextOverflowModes.Overflow;

            var stats = Rect("Stats", details);
            Size(stats, -1f, 80f, -1f, 0f);
            var statsLayout = Horizontal(stats.gameObject, 12f);
            statsLayout.childForceExpandWidth = true;
            statsLayout.childForceExpandHeight = true;
            var value = Stat(stats, "Value", "VALUE", T.Coin);
            var size = Stat(stats, "Size", "SIZE", null);

            var rulesHeader = _kit.Text(details, "RulesHeader", "RULES", 16f, T.Muted);
            Size(rulesHeader, -1f, 20f);
            var rule = BuildRuleRow(details);
            var delivered = _kit.Text(details, "Delivered", "", 21f, T.Ink);
            Size(delivered, -1f, 30f);

            return Add<ItemDetailsView>(details,
                ("_iconBackground", iconBackground),
                ("_icon", icon),
                ("_name", name),
                ("_rarityChip", rarityChip),
                ("_rarity", rarity),
                ("_newBadge", newBadge.gameObject),
                ("_description", description),
                ("_value", value),
                ("_size", size),
                ("_ruleTemplate", rule),
                ("_rulesHeader", rulesHeader.gameObject),
                ("_delivered", delivered));
        }

        private static RuleRowView BuildRuleRow(RectTransform parent)
        {
            var row = Rect("Rule", parent);
            var layout = Horizontal(row.gameObject, 12f, null, TextAnchor.UpperLeft);
            layout.childControlHeight = true;
            var chip = _kit.Rounded(row, "Chip", T.Info);
            Size(chip, 150f, 36f);
            var icon = _kit.Icon(chip.rectTransform, "Icon", null);
            At(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(24f, 24f));
            var name = _kit.Text(chip.rectTransform, "Name", "Rule", 18f, Color.white, TextAlignmentOptions.Center);
            Fill(name.rectTransform, 8f, 8f, 0f, 2f);
            name.enableAutoSizing = true;
            name.fontSizeMin = 12f;
            name.fontSizeMax = 18f;
            NoWrap(name);
            var description = _kit.Text(row, "Description", "", 19f, T.Ink, TextAlignmentOptions.TopLeft, body: true);
            description.overflowMode = TextOverflowModes.Overflow;
            Size(description, -1f, -1f, 1f);
            return Add<RuleRowView>(row, ("_chip", chip), ("_icon", icon), ("_name", name), ("_description", description));
        }

        private static ItemCardView BuildItemCard(RectTransform root)
        {
            var host = Fill(Rect("ItemCard", root));
            var panel = Pill(host, "Card", 0.96f).rectTransform;
            At(panel, Vector2.zero, Vector2.zero, new Vector2(300f, 100f), Vector2.zero);
            var layout = Vertical(panel.gameObject, 6f, new RectOffset(12, 14, 12, 12));
            layout.childControlHeight = true;
            FitHeight(panel.gameObject);
            var group = Group(panel.gameObject);
            group.blocksRaycasts = false;

            var header = Rect("Header", panel);
            Size(header, -1f, 52f);
            var iconBackground = _kit.Rounded(header, "IconBackground", Color.white, 2.4f);
            At(iconBackground.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(52f, 52f));
            var icon = _kit.Icon(iconBackground.rectTransform, "Icon", null);
            Fill(icon.rectTransform, 5f, 5f, 5f, 5f);
            var newBadge = Chip(iconBackground.rectTransform, "NewBadge", T.New, "NEW", out var newLabel);
            newLabel.fontSize = 11f;
            At(newBadge.rectTransform, new Vector2(0f, 1f), new Vector2(-6f, 8f), new Vector2(44f, 18f));
            var name = _kit.Text(header, "Name", "Item", 20f, T.Ink);
            TopRow(name.rectTransform, 0f, 28f, 64f, 0f);
            NoWrap(name);
            name.enableAutoSizing = true;
            name.fontSizeMin = 14f;
            name.fontSizeMax = 20f;
            var rarity = _kit.Text(header, "Rarity", "COMMON", 13f, T.Common);
            At(rarity.rectTransform, new Vector2(0f, 0f), new Vector2(64f, 2f), new Vector2(90f, 22f));
            rarity.characterSpacing = 2f;
            NoWrap(rarity);
            At(_kit.Icon(header, "Coin", T.Coin).rectTransform, new Vector2(0f, 0f), new Vector2(150f, 4f), new Vector2(18f, 18f));
            var value = _kit.Text(header, "Value", "0", 17f, T.Ink);
            At(value.rectTransform, new Vector2(0f, 0f), new Vector2(172f, 2f), new Vector2(60f, 22f));
            NoWrap(value);
            var size = _kit.Text(header, "Size", "1x1x1", 15f, T.Muted, TextAlignmentOptions.MidlineRight);
            At(size.rectTransform, new Vector2(1f, 0f), new Vector2(0f, 2f), new Vector2(64f, 22f));
            NoWrap(size);

            var rules = Rect("Rules", panel);
            Size(rules, -1f, 22f);
            var rulesLayout = Horizontal(rules.gameObject, 6f);
            rulesLayout.childControlWidth = true;
            rulesLayout.childControlHeight = true;
            rulesLayout.childForceExpandWidth = false;
            rulesLayout.childForceExpandHeight = true;
            var chip = BuildRuleChip(rules);
            var rulesRow = rules.gameObject;

            var line = _kit.Text(panel, "Line", "", 14f, T.Muted, body: true);
            Size(line, -1f, 20f);
            line.textWrappingMode = TextWrappingModes.NoWrap;
            line.overflowMode = TextOverflowModes.Ellipsis;

            return Add<ItemCardView>(host,
                ("_panel", panel),
                ("_group", group),
                ("_iconBackground", iconBackground),
                ("_icon", icon),
                ("_name", name),
                ("_rarity", rarity),
                ("_newBadge", newBadge.gameObject),
                ("_value", value),
                ("_size", size),
                ("_ruleTemplate", chip),
                ("_rulesRow", rulesRow),
                ("_line", line));
        }

        private static RuleChipView BuildRuleChip(RectTransform parent)
        {
            var chip = _kit.Rounded(parent, "Rule", T.Info, 3f);
            var layout = Horizontal(chip.gameObject, 4f, new RectOffset(6, 9, 2, 2), TextAnchor.MiddleLeft);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            var icon = _kit.Icon(chip.rectTransform, "Icon", null, Color.white);
            Size(icon, 16f, 16f);
            var name = _kit.Text(chip.rectTransform, "Name", "Rule", 13f, Color.white);
            NoWrap(name);
            return Add<RuleChipView>(chip, ("_chip", chip), ("_icon", icon), ("_name", name));
        }
        // ---------------------------------------------------------------- Toasts and confetti

        private static ToastView BuildToasts(RectTransform root)
        {
            var host = At(Rect("Toasts", root), new Vector2(1f, 1f), new Vector2(-28f, -128f), new Vector2(420f, 400f));
            var layout = Vertical(host.gameObject, 10f, null, TextAnchor.UpperRight);
            layout.childControlHeight = true;

            var toast = Pill(host, "Toast").rectTransform;
            Size(toast, -1f, 86f);
            var group = Group(toast.gameObject);
            group.blocksRaycasts = false;
            var badge = _kit.Image(toast, "Badge", T.Circle, T.Info);
            At(badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(62f, 62f));
            var icon = _kit.Icon(badge.rectTransform, "Icon", null);
            Fill(icon.rectTransform, 10f, 10f, 10f, 10f);
            var title = _kit.Text(toast, "Title", "Title", 26f, T.Ink);
            TopRow(title.rectTransform, 10f, 34f, 92f, 18f);
            NoWrap(title);
            var subtitle = _kit.Text(toast, "Subtitle", "", 20f, T.Ink, body: true);
            TopRow(subtitle.rectTransform, 44f, 30f, 92f, 18f);
            NoWrap(subtitle);
            subtitle.enableAutoSizing = true;
            subtitle.fontSizeMin = 13f;
            subtitle.fontSizeMax = 20f;
            var view = Add<Toast>(toast, ("_group", group), ("_badge", badge), ("_icon", icon), ("_title", title), ("_subtitle", subtitle));
            return Add<ToastView>(host, ("_template", view));
        }

        private static ConfettiBurst BuildConfetti(RectTransform root)
        {
            var host = Fill(Rect("Confetti", root));
            var piece = _kit.Image(host, "Piece", T.Rounded, Color.white);
            piece.type = Image.Type.Simple;
            piece.preserveAspect = false;
            At(piece.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 22f));
            piece.gameObject.SetActive(false); // template only; ConfettiBurst clones it
            return Add<ConfettiBurst>(host, ("_pieceTemplate", piece));
        }

        // ---------------------------------------------------------------- Result moment

        private static ReceiptView BuildReceipt(RectTransform root)
        {
            var host = Fill(Rect("Result", root));
            var group = Group(host.gameObject);

            var panel = Pill(host, "Panel", 0.96f).rectTransform;
            At(panel, new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(600f, 400f), new Vector2(0.5f, 1f));

            var title = _kit.Text(panel, "Title", "House 1 delivered", 24f, T.Muted, TextAlignmentOptions.Center);
            TopRow(title.rectTransform, 26f, 32f, 24f, 24f);
            title.characterSpacing = 2f;
            NoWrap(title);

            var totalBlock = Rect("Total", panel);
            TopRow(totalBlock, 64f, 104f, 24f, 24f);
            var totalLayout = Horizontal(totalBlock.gameObject, 16f, null, TextAnchor.MiddleCenter);
            totalLayout.childControlWidth = true;
            totalLayout.childControlHeight = false;
            totalLayout.childForceExpandWidth = false;
            var totalCoin = _kit.Icon(totalBlock, "Coin", T.Coin);
            totalCoin.rectTransform.sizeDelta = new Vector2(78f, 78f);
            Size(totalCoin, 78f, 78f);
            var total = _kit.Text(totalBlock, "Value", "0", 88f, T.Ink, TextAlignmentOptions.MidlineLeft);
            total.rectTransform.sizeDelta = new Vector2(10f, 104f);
            NoWrap(total);
            var totalCount = Add<CountUpLabel>(total, ("_label", total));

            var banner = _kit.Rounded(panel, "GradeBanner", T.Perfect).rectTransform;
            At(banner, new Vector2(0.5f, 1f), new Vector2(0f, -206f), new Vector2(420f, 60f), new Vector2(0.5f, 0.5f));
            banner.localRotation = Quaternion.Euler(0f, 0f, 2f);
            var bannerText = _kit.Text(banner, "Label", "Perfect load +50%", 28f, Color.white, TextAlignmentOptions.Center);
            Fill(bannerText.rectTransform, 50f, 50f, 0f, 4f);
            NoWrap(bannerText);
            bannerText.outlineWidth = 0.15f;
            bannerText.outlineColor = new Color32(0, 0, 0, 60);
            At(_kit.Icon(banner, "StarLeft", T.Star).rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 2f), new Vector2(40f, 40f));
            At(_kit.Icon(banner, "StarRight", T.Star).rectTransform, new Vector2(1f, 0.5f), new Vector2(-10f, 2f), new Vector2(40f, 40f));

            var best = _kit.Text(panel, "Best", "New best!", 22f, T.Perfect, TextAlignmentOptions.Center);
            TopRow(best.rectTransform, 246f, 30f, 24f, 24f);
            best.characterSpacing = 2f;
            NoWrap(best);

            var next = _kit.Button(panel, "NextHouse", T.ButtonDepth, T.Accent, "Next house", 36f, T.Ink, out var nextLabel);
            At((RectTransform)next.transform, new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(380f, 92f), new Vector2(0.5f, 0f));
            nextLabel.rectTransform.offsetMax = new Vector2(-50f, nextLabel.rectTransform.offsetMax.y);
            var nextIcon = _kit.Icon(next.transform, "Icon", T.IconPlay, T.Ink);
            At(nextIcon.rectTransform, new Vector2(1f, 0.5f), new Vector2(-30f, 5f), new Vector2(38f, 38f));

            return Add<ReceiptView>(host,
                ("_root", host),
                ("_group", group),
                ("_panel", panel),
                ("_title", title),
                ("_total", totalCount),
                ("_totalBlock", totalBlock),
                ("_gradeBanner", banner),
                ("_gradeBannerImage", banner.GetComponent<Image>()),
                ("_gradeBannerText", bannerText),
                ("_best", best),
                ("_nextButton", next),
                ("_nextRect", next.transform));
        }
        // ---------------------------------------------------------------- Catalogue

        private static CatalogueView BuildCatalogue(RectTransform root)
        {
            var host = Fill(Rect("Catalogue", root));
            var group = Group(host.gameObject);
            var backdrop = _kit.Image(host, "Backdrop", null, T.Backdrop);
            Fill(backdrop.rectTransform);
            var backdropButton = Clickable(backdrop);
            backdropButton.transition = Selectable.Transition.None;

            var panel = _kit.Panel(host, "Panel");
            panel.raycastTarget = true;
            At(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1780f, 960f));
            var rect = panel.rectTransform;

            var title = _kit.Text(rect, "Title", "CATALOGUE", 54f, T.Ink);
            At(title.rectTransform, new Vector2(0f, 1f), new Vector2(48f, -30f), new Vector2(760f, 66f));
            NoWrap(title);
            
            var progressLabel = _kit.Text(rect, "ProgressLabel", "0 / 0", 26f, T.Ink, TextAlignmentOptions.MidlineRight);
            At(progressLabel.rectTransform, new Vector2(1f, 1f), new Vector2(-136f, -34f), new Vector2(520f, 36f));
            NoWrap(progressLabel);
            var progressArea = At(Rect("Progress", rect), new Vector2(1f, 1f), new Vector2(-136f, -82f), new Vector2(520f, 30f));
            var progress = BuildBar(progressArea, "Bar", T.PanelSoft, T.Epic);
            Fill((RectTransform)progress.transform);

            var close = _kit.Button(rect, "Close", T.ButtonDepth, T.Bad, "\u00D7", 64f, Color.white, out var closeLabel);
            closeLabel.font = T.BodyFont;
            closeLabel.fontStyle = FontStyles.Bold;
            At((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(80f, 80f));

            var scroll = Scroll(rect, "Grid", out var content);
            Fill((RectTransform)scroll.transform, 40f, 560f, 150f, 36f);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(216f, 300f);
            grid.spacing = new Vector2(14f, 14f);
            grid.padding = new RectOffset(4, 4, 4, 4);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            FitHeight(content.gameObject);
            var entry = BuildCatalogueEntry(content);

            var detailsPanel = _kit.Rounded(rect, "DetailsPanel", T.PanelSoft).rectTransform;
            At(detailsPanel, new Vector2(1f, 0f), new Vector2(-40f, 36f), new Vector2(490f, 774f));
            var details = BuildItemDetails(detailsPanel, new RectOffset(26, 26, 26, 20));
            Fill((RectTransform)details.transform);

            return Add<CatalogueView>(host,
                ("_root", host),
                ("_group", group),
                ("_panel", rect),
                ("_closeButton", close),
                ("_backdropButton", backdropButton),
                ("_progressBar", progress),
                ("_progressLabel", progressLabel),
                ("_scroll", scroll),
                ("_entryTemplate", entry),
                ("_details", details),
                ("_detailsPanel", detailsPanel));
        }

        private static CatalogueEntryView BuildCatalogueEntry(RectTransform content)
        {
            var frame = _kit.Panel(content, "Entry");
            var button = Clickable(frame);
            var rect = frame.rectTransform;
            var band = _kit.Rounded(rect, "Band", T.Common, 4f);
            TopRow(band.rectTransform, 10f, 10f, 14f, 14f);
            var iconBackground = _kit.Rounded(rect, "IconBackground", Color.white);
            At(iconBackground.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(140f, 124f));
            var icon = _kit.Icon(iconBackground.rectTransform, "Icon", null);
            Fill(icon.rectTransform, 10f, 10f, 8f, 8f);
            var name = _kit.Text(rect, "Name", "Item", 22f, T.Ink, TextAlignmentOptions.Center);
            TopRow(name.rectTransform, 160f, 30f, 10f, 10f);
            NoWrap(name);
            name.enableAutoSizing = true;
            name.fontSizeMin = 14f;
            name.fontSizeMax = 22f;
            var rarity = _kit.Text(rect, "Rarity", "COMMON", 15f, T.Common, TextAlignmentOptions.Center);
            TopRow(rarity.rectTransform, 190f, 20f, 10f, 10f);
            At(_kit.Icon(rect, "Coin", T.Coin).rectTransform, new Vector2(0f, 1f), new Vector2(16f, -218f), new Vector2(26f, 26f));
            var value = _kit.Text(rect, "Value", "0", 22f, T.Ink);
            At(value.rectTransform, new Vector2(0f, 1f), new Vector2(46f, -216f), new Vector2(90f, 30f));
            NoWrap(value);
            var size = _kit.Text(rect, "Size", "1x1x1", 19f, T.Muted, TextAlignmentOptions.MidlineRight);
            At(size.rectTransform, new Vector2(1f, 1f), new Vector2(-16f, -216f), new Vector2(90f, 30f));
            NoWrap(size);
            var rules = _kit.Text(rect, "Rules", "", 16f, T.Info, TextAlignmentOptions.Center, body: true);
            TopRow(rules.rectTransform, 248f, 22f, 8f, 8f);
            NoWrap(rules);
            var delivered = _kit.Text(rect, "Delivered", "", 17f, T.Muted, TextAlignmentOptions.Center, body: true);
            BottomRow(delivered.rectTransform, 8f, 24f, 8f, 8f);
            NoWrap(delivered);
            return Add<CatalogueEntryView>(rect,
                ("_button", button),
                ("_frame", frame),
                ("_band", band),
                ("_iconBackground", iconBackground),
                ("_icon", icon),
                ("_name", name),
                ("_rarity", rarity),
                ("_value", value),
                ("_size", size),
                ("_rules", rules),
                ("_delivered", delivered));
        }

        // ---------------------------------------------------------------- Pieces

        private static FillBar BuildBar(RectTransform parent, string name, Color track, Color fill)
        {
            var bar = _kit.Image(parent, name, T.Bar, track);
            var fillImage = _kit.Image(bar.rectTransform, "Fill", T.Bar, fill);
            Fill(fillImage.rectTransform);
            return Add<FillBar>(bar, ("_fill", fillImage.rectTransform), ("_fillImage", fillImage));
        }

        private static RectTransform Marker(RectTransform barArea, string name, Color color)
        {
            var marker = _kit.Rounded(barArea, name, color, 8f).rectTransform;
            marker.anchorMin = new Vector2(0f, 0f);
            marker.anchorMax = new Vector2(0f, 1f);
            marker.pivot = new Vector2(0.5f, 0.5f);
            marker.sizeDelta = new Vector2(6f, 16f);
            marker.anchoredPosition = Vector2.zero;
            return marker;
        }

        private static Image Chip(RectTransform parent, string name, Color color, string text, out TextMeshProUGUI label)
        {
            var chip = _kit.Rounded(parent, name, color, 3f);
            var layout = Horizontal(chip.gameObject, 0f, new RectOffset(14, 14, 3, 5), TextAnchor.MiddleCenter);
            layout.childControlHeight = true;
            label = _kit.Text(chip.rectTransform, "Label", text, 17f, Color.white, TextAlignmentOptions.Center);
            NoWrap(label);
            return chip;
        }

        private static TextMeshProUGUI Stat(RectTransform parent, string name, string caption, Sprite icon)
        {
            var box = _kit.Rounded(parent, name, T.PanelSoft).rectTransform;
            Caption(box, "Caption", caption, 15f, 10f, 16f);
            var x = 16f;
            if (icon != null)
            {
                At(_kit.Icon(box, "Icon", icon).rectTransform, new Vector2(0f, 0f), new Vector2(14f, 10f), new Vector2(34f, 34f));
                x = 54f;
            }

            var value = _kit.Text(box, "Value", "0", 28f, T.Ink);
            value.rectTransform.anchorMin = new Vector2(0f, 0f);
            value.rectTransform.anchorMax = new Vector2(1f, 0f);
            value.rectTransform.pivot = new Vector2(0f, 0f);
            value.rectTransform.offsetMin = new Vector2(x, 8f);
            value.rectTransform.offsetMax = new Vector2(-10f, 46f);
            NoWrap(value);
            return value;
        }

        private static TextMeshProUGUI Caption(RectTransform parent, string name, string text, float size, float top, float left = 20f)
        {
            var caption = _kit.Text(parent, name, text, size, T.Muted);
            TopRow(caption.rectTransform, top, size + 6f, left, left);
            caption.characterSpacing = 4f;
            NoWrap(caption);
            return caption;
        }

        /// <summary>A thin line across the parent, at <paramref name="top"/> from the top or <paramref name="bottom"/> from the bottom.</summary>
        private static void Divider(RectTransform parent, float top, float inset = 28f, float bottom = -1f)
        {
            var line = _kit.Rounded(parent, "Divider", new Color(T.Muted.r, T.Muted.g, T.Muted.b, 0.25f), 12f).rectTransform;
            if (bottom >= 0f)
                BottomRow(line, bottom, 3f, inset, inset);
            else
                TopRow(line, top, 3f, inset, inset);
        }

        private static Button Clickable(Image image)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.pressedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            colors.highlightedColor = new Color(0.97f, 0.97f, 0.97f, 1f);
            button.colors = colors;
            return button;
        }

        private static void NoWrap(TMP_Text text)
        {
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
        }

        private static void SetBool(Object target, string field, bool value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Fails the build if any view reference was left empty (scene references excepted).</summary>
        private static void Validate(GameObject root)
        {
            var allowedEmpty = new HashSet<string> { "_gameContext", "_packingStage", "m_Script" };
            var problems = new StringBuilder();
            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour.GetType().Namespace != typeof(GameUI).Namespace)
                    continue;
                var property = new SerializedObject(behaviour).GetIterator();
                while (property.NextVisible(true))
                {
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null &&
                        !allowedEmpty.Contains(property.name))
                        problems.AppendLine($"{behaviour.GetType().Name} on {behaviour.name}: {property.name} is empty");
                }
            }

            if (problems.Length > 0)
                throw new System.InvalidOperationException("[UI] Prefab wiring is incomplete:\n" + problems);
        }
    }
}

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

        private static HudView BuildHud(RectTransform root)
        {
            var hud = Fill(Rect("Hud", root));

            var coinsPill = At(_kit.Panel(hud, "Coins").rectTransform, new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(300f, 88f));
            var coinIcon = At(_kit.Icon(coinsPill, "CoinIcon", T.Coin).rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, 2f), new Vector2(62f, 62f));
            var coins = _kit.Text(coinsPill, "Value", "0", 44f, T.Ink);
            At(coins.rectTransform, new Vector2(0f, 0.5f), new Vector2(92f, 0f), new Vector2(196f, 70f));
            NoWrap(coins);
            var countUp = Add<CountUpLabel>(coins, ("_label", coins));
            var delta = _kit.Text(hud, "CoinsDelta", "+0", 34f, T.Good);
            At(delta.rectTransform, new Vector2(0f, 1f), new Vector2(110f, -118f), new Vector2(260f, 48f));
            NoWrap(delta);

            var housePill = At(_kit.Panel(hud, "House").rectTransform, new Vector2(0f, 1f), new Vector2(344f, -24f), new Vector2(240f, 88f));
            Caption(housePill, "Caption", "DELIVERY", 18f, 12f);
            var house = _kit.Text(housePill, "Value", "House 1", 32f, T.Ink);
            TopRow(house.rectTransform, 36f, 40f, 20f, 12f);
            NoWrap(house);

            var vanPill = At(_kit.Panel(hud, "Van").rectTransform, new Vector2(0f, 1f), new Vector2(600f, -24f), new Vector2(400f, 88f));
            Caption(vanPill, "Caption", "YOUR VAN", 18f, 12f);
            var van = _kit.Text(vanPill, "Name", "Starter van", 30f, T.Ink);
            TopRow(van.rectTransform, 36f, 40f, 20f, 120f);
            NoWrap(van);
            var levelChip = At(_kit.Image(vanPill, "LevelChip", T.ButtonDepth, T.Accent).rectTransform, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(92f, 52f));
            var level = _kit.Text(levelChip, "Label", "LV 1", 22f, T.Ink, TextAlignmentOptions.Center);
            Fill(level.rectTransform, 4f, 4f, 2f, 8f);
            NoWrap(level);

            var catalogueImage = _kit.Panel(hud, "CatalogueButton");
            At(catalogueImage.rectTransform, new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(380f, 88f));
            var catalogueButton = Clickable(catalogueImage);
            Caption(catalogueImage.rectTransform, "Caption", "CATALOGUE", 18f, 12f);
            var keyChip = At(_kit.Rounded(catalogueImage.rectTransform, "KeyChip", T.PanelSoft).rectTransform, new Vector2(1f, 1f), new Vector2(-14f, -10f), new Vector2(96f, 28f));
            var key = _kit.Text(keyChip, "Label", "C / TAB", 14f, T.Muted, TextAlignmentOptions.Center);
            Fill(key.rectTransform);
            NoWrap(key);
            var collection = _kit.Text(catalogueImage.rectTransform, "Value", "0 / 0", 30f, T.Ink);
            At(collection.rectTransform, new Vector2(0f, 0f), new Vector2(20f, 10f), new Vector2(130f, 44f));
            NoWrap(collection);
            var bar = BuildBar(catalogueImage.rectTransform, "Progress", T.PanelSoft, T.Epic);
            var barRect = (RectTransform)bar.transform;
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(1f, 0f);
            barRect.pivot = new Vector2(0.5f, 0f);
            barRect.offsetMin = new Vector2(160f, 22f);
            barRect.offsetMax = new Vector2(-20f, 44f);

            return Add<HudView>(hud,
                ("_coins", countUp),
                ("_coinsPill", coinsPill),
                ("_coinIcon", coinIcon),
                ("_coinsDelta", delta),
                ("_house", house),
                ("_van", van),
                ("_vanLevel", level),
                ("_vanPill", vanPill),
                ("_collection", collection),
                ("_collectionBar", bar),
                ("_catalogueButton", catalogueButton));
        }

        // ---------------------------------------------------------------- Packing panel

        private static PackingPanelView BuildPacking(RectTransform root)
        {
            var host = Fill(Rect("Packing", root));
            var panel = _kit.Panel(host, "Panel").rectTransform;
            panel.anchorMin = new Vector2(1f, 0f);
            panel.anchorMax = new Vector2(1f, 1f);
            panel.pivot = new Vector2(1f, 0.5f);
            panel.offsetMin = new Vector2(-28f - 470f, 28f);
            panel.offsetMax = new Vector2(-28f, -132f);
            var group = Group(panel.gameObject);

            Caption(panel, "Caption", "IF YOU DELIVER NOW", 18f, 22f, 28f);

            var payBlock = Rect("Pay", panel);
            TopRow(payBlock, 50f, 76f, 24f, 24f);
            At(_kit.Icon(payBlock, "Coin", T.Coin).rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 2f), new Vector2(64f, 64f));
            var pay = _kit.Text(payBlock, "Value", "0", 64f, T.Ink);
            At(pay.rectTransform, new Vector2(0f, 0.5f), new Vector2(78f, 0f), new Vector2(340f, 76f));
            NoWrap(pay);
            var payCount = Add<CountUpLabel>(pay, ("_label", pay));
            var breakdown = _kit.Text(panel, "Breakdown", "", 20f, T.Ink, body: true);
            TopRow(breakdown.rectTransform, 128f, 28f, 28f, 24f);
            NoWrap(breakdown);
            breakdown.enableAutoSizing = true;
            breakdown.fontSizeMin = 13f;
            breakdown.fontSizeMax = 20f;

            var tightCaption = _kit.Text(panel, "TightCaption", "Tight", 16f, T.Tight, TextAlignmentOptions.Bottom);
            var perfectCaption = _kit.Text(panel, "PerfectCaption", "Perfect", 16f, T.Perfect, TextAlignmentOptions.BottomRight);
            NoWrap(tightCaption);
            NoWrap(perfectCaption);
            var barArea = Rect("FillArea", panel);
            TopRow(barArea, 200f, 30f, 28f, 28f);
            var bar = BuildBar(barArea, "FillBar", T.PanelSoft, T.Info);
            Fill((RectTransform)bar.transform);
            var tightMarker = Marker(barArea, "TightMarker", T.Tight);
            var perfectMarker = Marker(barArea, "PerfectMarker", T.Perfect);
            // Captions sit above their markers, inside the bar area's coordinate space.
            tightCaption.rectTransform.SetParent(tightMarker, false);
            At(tightCaption.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 4f), new Vector2(170f, 22f), new Vector2(0.5f, 0f));
            perfectCaption.rectTransform.SetParent(perfectMarker, false);
            perfectCaption.alignment = TextAlignmentOptions.TopRight;
            At(perfectCaption.rectTransform, new Vector2(0.5f, 0f), new Vector2(4f, -4f), new Vector2(200f, 22f), new Vector2(1f, 1f));

            var gradeChip = _kit.Rounded(panel, "GradeChip", T.PanelSoft);
            At(gradeChip.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -270f), new Vector2(300f, 48f));
            var grade = _kit.Text(gradeChip.rectTransform, "Label", "Loose load", 20f, T.Muted, TextAlignmentOptions.Center);
            Fill(grade.rectTransform, 10f, 10f, 0f, 2f);
            NoWrap(grade);
            grade.enableAutoSizing = true;
            grade.fontSizeMin = 14f;
            grade.fontSizeMax = 20f;
            var fillPercent = _kit.Text(panel, "FillPercent", "0%", 34f, T.Ink, TextAlignmentOptions.MidlineRight);
            At(fillPercent.rectTransform, new Vector2(1f, 1f), new Vector2(-28f, -266f), new Vector2(130f, 54f));
            NoWrap(fillPercent);
            var loaded = _kit.Text(panel, "ItemsLoaded", "0 items", 22f, T.Ink);
            TopRow(loaded.rectTransform, 330f, 30f, 28f, 28f);
            NoWrap(loaded);
            Divider(panel, 370f);

            var scroll = Scroll(panel, "Loaded", out var content);
            Fill((RectTransform)scroll.transform, 14f, 14f, 380f, 150f);
            Vertical(content.gameObject, 6f, new RectOffset(8, 8, 6, 6));
            FitHeight(content.gameObject);
            var row = BuildLoadedRow(content);
            var empty = _kit.Text(panel, "EmptyHint", "The van is empty.\nDrag furniture from the pile into it.", 22f, T.Muted, TextAlignmentOptions.Center, body: true);
            Fill(empty.rectTransform, 40f, 40f, 400f, 240f);

            var deliver = _kit.Button(panel, "Deliver", T.ButtonDepth, T.Accent, "Deliver", 42f, T.Ink, out var deliverLabel);
            var deliverColors = deliver.colors;
            deliverColors.disabledColor = Color.white;
            deliver.colors = deliverColors;
            BottomRow((RectTransform)deliver.transform, 24f, 104f, 24f, 24f);
            var deliverIcon = _kit.Icon(deliver.transform, "Icon", T.IconPlay, T.Ink);
            At(deliverIcon.rectTransform, new Vector2(1f, 0.5f), new Vector2(-34f, 5f), new Vector2(40f, 40f));

            var hint = BuildHint(root);

            return Add<PackingPanelView>(host,
                ("_panel", panel),
                ("_group", group),
                ("_pay", payCount),
                ("_payBlock", payBlock),
                ("_payBreakdown", breakdown),
                ("_fillBar", bar),
                ("_tightMarker", tightMarker),
                ("_tightCaption", tightCaption),
                ("_perfectMarker", perfectMarker),
                ("_perfectCaption", perfectCaption),
                ("_gradeChip", gradeChip),
                ("_grade", grade),
                ("_fillPercent", fillPercent),
                ("_itemsLoaded", loaded),
                ("_rowTemplate", row),
                ("_emptyHint", empty.gameObject),
                ("_deliverButton", deliver),
                ("_deliverRect", deliver.transform),
                ("_deliverLabel", deliverLabel),
                ("_deliverIcon", deliverIcon.gameObject),
                ("_hint", hint));
        }

        private static LoadedItemRow BuildLoadedRow(RectTransform content)
        {
            var row = _kit.Rounded(content, "Row", T.PanelSoft).rectTransform;
            Size(row, -1f, 66f);
            var strip = _kit.Rounded(row, "Rarity", T.Common, 4f);
            strip.rectTransform.anchorMin = new Vector2(0f, 0f);
            strip.rectTransform.anchorMax = new Vector2(0f, 1f);
            strip.rectTransform.pivot = new Vector2(0f, 0.5f);
            strip.rectTransform.offsetMin = new Vector2(0f, 6f);
            strip.rectTransform.offsetMax = new Vector2(8f, -6f);
            var iconBackground = _kit.Rounded(row, "IconBackground", Color.white);
            At(iconBackground.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(52f, 52f));
            var icon = _kit.Icon(iconBackground.rectTransform, "Icon", null);
            Fill(icon.rectTransform, 5f, 5f, 5f, 5f);
            var name = _kit.Text(row, "Name", "Item", 22f, T.Ink);
            TopRow(name.rectTransform, 6f, 30f, 80f, 110f);
            NoWrap(name);
            var notes = _kit.Text(row, "Notes", "", 17f, T.Muted, body: true);
            TopRow(notes.rectTransform, 34f, 26f, 80f, 110f);
            NoWrap(notes);
            var pay = _kit.Text(row, "Pay", "0", 30f, T.Ink, TextAlignmentOptions.MidlineRight);
            At(pay.rectTransform, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(100f, 44f));
            NoWrap(pay);
            return Add<LoadedItemRow>(row,
                ("_rarityStrip", strip),
                ("_iconBackground", iconBackground),
                ("_icon", icon),
                ("_name", name),
                ("_notes", notes),
                ("_pay", pay));
        }

        private static CanvasGroup BuildHint(RectTransform root)
        {
            var hint = At(_kit.Rounded(root, "Hint", new Color(T.Ink.r, T.Ink.g, T.Ink.b, 0.82f)).rectTransform,
                new Vector2(0.5f, 0f), new Vector2(-250f, 28f), new Vector2(900f, 62f));
            var icon = _kit.Icon(hint, "Icon", T.IconRotate);
            At(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(34f, 34f));
            var text = _kit.Text(hint, "Label", "Drag furniture into the van  \u00B7  R or right-click to rotate", 22f, Color.white, TextAlignmentOptions.Center);
            Fill(text.rectTransform, 66f, 24f, 0f, 2f);
            NoWrap(text);
            text.enableAutoSizing = true;
            text.fontSizeMin = 14f;
            text.fontSizeMax = 22f;
            return Group(hint.gameObject);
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
            var panel = _kit.Panel(host, "Card").rectTransform;
            At(panel, Vector2.zero, new Vector2(28f, 120f), new Vector2(540f, 400f));
            var layout = Vertical(panel.gameObject, 0f);
            layout.childControlHeight = true;
            FitHeight(panel.gameObject);
            var group = Group(panel.gameObject);
            group.blocksRaycasts = false;
            var details = BuildItemDetails(panel, new RectOffset(24, 24, 22, 20));
            return Add<ItemCardView>(host, ("_panel", panel), ("_group", group), ("_details", details));
        }

        // ---------------------------------------------------------------- Toasts and confetti

        private static ToastView BuildToasts(RectTransform root)
        {
            var host = At(Rect("Toasts", root), new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(620f, 400f));
            var layout = Vertical(host.gameObject, 10f, null, TextAnchor.UpperCenter);
            layout.childControlHeight = true;

            var toast = _kit.Panel(host, "Toast").rectTransform;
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
            return Add<ConfettiBurst>(host, ("_pieceTemplate", piece));
        }

        // ---------------------------------------------------------------- Receipt

        private static ReceiptView BuildReceipt(RectTransform root)
        {
            var host = Fill(Rect("Receipt", root));
            var group = Group(host.gameObject);
            var backdrop = _kit.Image(host, "Backdrop", null, T.Backdrop);
            Fill(backdrop.rectTransform);
            var skip = Clickable(backdrop);
            skip.transition = Selectable.Transition.None;

            var panel = At(Rect("Panel", host), new Vector2(0.5f, 0.5f), new Vector2(0f, -56f), new Vector2(1340f, 840f));
            var paper = _kit.Panel(panel, "Paper").rectTransform;
            At(paper, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(820f, 840f));

            var title = _kit.Text(paper, "Title", "Delivery complete!", 44f, T.Ink);
            TopRow(title.rectTransform, 64f, 56f, 40f, 40f);
            NoWrap(title);
            var subtitle = _kit.Text(paper, "Subtitle", "", 22f, T.Ink);
            TopRow(subtitle.rectTransform, 122f, 30f, 40f, 40f);
            NoWrap(subtitle);
            Caption(paper, "ItemHeader", "ITEM", 16f, 166f, 44f);
            var payHeader = Caption(paper, "PayHeader", "PAY", 16f, 166f, 44f);
            payHeader.alignment = TextAlignmentOptions.MidlineRight;
            Divider(paper, 192f, 32f);

            var scroll = Scroll(paper, "Lines", out var content);
            Fill((RectTransform)scroll.transform, 24f, 24f, 200f, 336f);
            Vertical(content.gameObject, 6f, new RectOffset(8, 8, 6, 6));
            FitHeight(content.gameObject);
            var line = BuildReceiptLine(content);

            Divider(paper, -1f, 32f, 326f);
            var itemsRow = Rect("ItemsRow", paper);
            BottomRow(itemsRow, 270f, 46f, 44f, 44f);
            var itemsLabel = _kit.Text(itemsRow, "Label", "Items", 26f, T.Ink);
            Fill(itemsLabel.rectTransform);
            var itemsValue = _kit.Text(itemsRow, "Value", "0", 30f, T.Ink, TextAlignmentOptions.MidlineRight);
            Fill(itemsValue.rectTransform);
            var itemsCount = Add<CountUpLabel>(itemsValue, ("_label", itemsValue));
            SetBool(itemsCount, "_tickSound", false);

            var bonusRow = Rect("BonusRow", paper);
            BottomRow(bonusRow, 222f, 46f, 44f, 44f);
            var bonusLabel = _kit.Text(bonusRow, "Label", "Perfect load", 26f, T.Perfect);
            Fill(bonusLabel.rectTransform);
            var bonusValue = _kit.Text(bonusRow, "Value", "+0", 30f, T.Perfect, TextAlignmentOptions.MidlineRight);
            Fill(bonusValue.rectTransform);

            var totalBlock = _kit.Rounded(paper, "Total", new Color(1f, 0.95f, 0.78f)).rectTransform;
            BottomRow(totalBlock, 104f, 104f, 28f, 28f);
            var totalLabel = _kit.Text(totalBlock, "Label", "TOTAL", 36f, T.AccentDark);
            Fill(totalLabel.rectTransform, 28f);
            // Coin and number sit together on the right, whatever the number's width.
            var totalGroup = Rect("Amount", totalBlock);
            Fill(totalGroup, 200f, 28f, 0f, 0f);
            var totalLayout = Horizontal(totalGroup.gameObject, 14f, null, TextAnchor.MiddleRight);
            totalLayout.childControlHeight = false;
            var totalCoin = _kit.Icon(totalGroup, "Coin", T.Coin);
            totalCoin.rectTransform.sizeDelta = new Vector2(64f, 64f);
            Size(totalCoin, 64f, 64f);
            var total = _kit.Text(totalGroup, "Value", "0", 66f, T.Ink, TextAlignmentOptions.MidlineRight);
            total.rectTransform.sizeDelta = new Vector2(10f, 90f);
            NoWrap(total);
            var totalCount = Add<CountUpLabel>(total, ("_label", total));

            var best = _kit.Text(paper, "Best", "Best delivery", 24f, T.Muted, TextAlignmentOptions.Center);
            BottomRow(best.rectTransform, 40f, 44f, 40f, 40f);
            NoWrap(best);

            var banner = _kit.Rounded(paper, "GradeBanner", T.Perfect).rectTransform;
            At(banner, new Vector2(0.5f, 1f), new Vector2(0f, 6f), new Vector2(600f, 92f), new Vector2(0.5f, 0.5f));
            banner.localRotation = Quaternion.Euler(0f, 0f, 3f);
            var bannerText = _kit.Text(banner, "Label", "PERFECT LOAD!", 38f, Color.white, TextAlignmentOptions.Center);
            Fill(bannerText.rectTransform, 80f, 80f, 0f, 4f);
            NoWrap(bannerText);
            bannerText.outlineWidth = 0.15f;
            bannerText.outlineColor = new Color32(0, 0, 0, 60);
            At(_kit.Icon(banner, "StarLeft", T.Star).rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 2f), new Vector2(58f, 58f));
            At(_kit.Icon(banner, "StarRight", T.Star).rectTransform, new Vector2(1f, 0.5f), new Vector2(-14f, 2f), new Vector2(58f, 58f));

            var side = At(Rect("Side", panel), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(490f, 840f));
            var slot = At(Rect("UpgradeSlot", side), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(490f, 660f));
            var upgrade = BuildUpgradeCard(slot);
            var next = _kit.Button(side, "NextHouse", T.ButtonDepth, T.Accent, "Next house", 42f, T.Ink, out var nextLabel);
            At((RectTransform)next.transform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(490f, 140f));
            nextLabel.rectTransform.offsetMax = new Vector2(-60f, nextLabel.rectTransform.offsetMax.y);
            var nextIcon = _kit.Icon(next.transform, "Icon", T.IconPlay, T.Ink);
            At(nextIcon.rectTransform, new Vector2(1f, 0.5f), new Vector2(-40f, 6f), new Vector2(48f, 48f));

            return Add<ReceiptView>(host,
                ("_root", host),
                ("_group", group),
                ("_panel", panel),
                ("_skipArea", skip),
                ("_title", title),
                ("_subtitle", subtitle),
                ("_linesScroll", scroll),
                ("_lineTemplate", line),
                ("_itemsTotal", itemsCount),
                ("_bonusRow", bonusRow.gameObject),
                ("_bonusLabel", bonusLabel),
                ("_bonusValue", bonusValue),
                ("_total", totalCount),
                ("_totalBlock", totalBlock),
                ("_gradeBanner", banner),
                ("_gradeBannerImage", banner.GetComponent<Image>()),
                ("_gradeBannerText", bannerText),
                ("_best", best),
                ("_upgradeSlot", slot),
                ("_upgrade", upgrade),
                ("_nextButton", next),
                ("_nextRect", next.transform));
        }

        private static ReceiptLineView BuildReceiptLine(RectTransform content)
        {
            var row = _kit.Rounded(content, "Line", T.PanelSoft).rectTransform;
            Size(row, -1f, 74f);
            var iconBackground = _kit.Rounded(row, "IconBackground", Color.white);
            At(iconBackground.rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(58f, 58f));
            var icon = _kit.Icon(iconBackground.rectTransform, "Icon", null);
            Fill(icon.rectTransform, 5f, 5f, 5f, 5f);
            var name = _kit.Text(row, "Name", "Item", 24f, T.Ink);
            TopRow(name.rectTransform, 8f, 32f, 82f, 300f);
            NoWrap(name);
            var notes = _kit.Text(row, "Notes", "", 18f, T.Muted, body: true);
            TopRow(notes.rectTransform, 40f, 26f, 82f, 230f);
            NoWrap(notes);
            var badge = Chip(row, "NewBadge", T.New, "NEW!", out _);
            At(badge.rectTransform, new Vector2(1f, 1f), new Vector2(-226f, -10f), new Vector2(76f, 28f));
            var baseValue = _kit.Text(row, "Base", "", 22f, T.Muted, TextAlignmentOptions.MidlineRight);
            At(baseValue.rectTransform, new Vector2(1f, 0.5f), new Vector2(-124f, 0f), new Vector2(90f, 40f));
            NoWrap(baseValue);
            var total = _kit.Text(row, "Total", "0", 32f, T.Ink, TextAlignmentOptions.MidlineRight);
            At(total.rectTransform, new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(110f, 46f));
            NoWrap(total);
            return Add<ReceiptLineView>(row,
                ("_iconBackground", iconBackground),
                ("_icon", icon),
                ("_name", name),
                ("_notes", notes),
                ("_newBadge", badge.gameObject),
                ("_baseValue", baseValue),
                ("_total", total));
        }

        private static UpgradeCardView BuildUpgradeCard(RectTransform slot)
        {
            var card = _kit.Panel(slot, "Card").rectTransform;
            Fill(card);
            Caption(card, "Caption", "VAN UPGRADE", 18f, 30f, 36f);

            var offer = Fill(Rect("Offer", card));
            var levels = _kit.Text(offer, "Levels", "LV 1 > LV 2", 22f, T.Muted);
            TopRow(levels.rectTransform, 62f, 30f, 36f, 36f);
            var nextName = _kit.Text(offer, "NextName", "Longer box", 46f, T.Ink);
            TopRow(nextName.rectTransform, 96f, 60f, 36f, 36f);
            NoWrap(nextName);
            var size = _kit.Text(offer, "Size", "", 28f, T.Ink, TextAlignmentOptions.TopLeft);
            TopRow(size.rectTransform, 170f, 84f, 36f, 36f);
            Caption(offer, "CapacityCaption", "CARGO SPACE: NOW VS UPGRADED", 15f, 262f, 36f);
            var capacityArea = Rect("Capacity", offer);
            TopRow(capacityArea, 294f, 28f, 36f, 36f);
            var capacity = BuildBar(capacityArea, "Bar", new Color(0.78f, 0.93f, 0.84f), T.Info);
            Fill((RectTransform)capacity.transform);

            var priceRow = Rect("Price", offer);
            TopRow(priceRow, 344f, 84f, 36f, 36f);
            At(_kit.Icon(priceRow, "Coin", T.Coin).rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(72f, 72f));
            var price = _kit.Text(priceRow, "Value", "0", 62f, T.Ink);
            At(price.rectTransform, new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(320f, 84f));
            NoWrap(price);

            var buy = _kit.Button(offer, "Buy", T.ButtonDepth, Color.white, "Buy upgrade", 34f, Color.white, out var buyLabel);
            BottomRow((RectTransform)buy.transform, 84f, 104f, 32f, 32f);
            var reason = _kit.Text(offer, "Reason", "", 21f, T.Muted, TextAlignmentOptions.Center, body: true);
            BottomRow(reason.rectTransform, 30f, 50f, 24f, 24f);

            var maxed = Fill(Rect("Maxed", card));
            At(_kit.Icon(maxed, "Star", T.Star).rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(170f, 170f));
            var maxedText = _kit.Text(maxed, "Label", "Your van is fully upgraded!\nEvery trip pays more now.", 30f, T.Ink, TextAlignmentOptions.Center);
            At(maxedText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -80f), new Vector2(420f, 140f));

            var stamp = _kit.Rounded(card, "Stamp", T.Good).rectTransform;
            At(stamp, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(400f, 110f));
            var stampText = _kit.Text(stamp, "Label", "UPGRADED!", 52f, Color.white, TextAlignmentOptions.Center);
            Fill(stampText.rectTransform, 10f, 10f, 0f, 4f);
            NoWrap(stampText);

            return Add<UpgradeCardView>(slot,
                ("_card", card),
                ("_offer", offer.gameObject),
                ("_maxed", maxed.gameObject),
                ("_levels", levels),
                ("_nextName", nextName),
                ("_size", size),
                ("_capacityNow", capacity),
                ("_price", price),
                ("_buyButton", buy),
                ("_buyImage", buy.GetComponent<Image>()),
                ("_buyLabel", buyLabel),
                ("_reason", reason),
                ("_stamp", stamp));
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
            var subtitle = _kit.Text(rect, "Subtitle", "Every item a van can carry. Deliver one to add it to your collection.", 22f, T.Muted, body: true);
            At(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(50f, -98f), new Vector2(1000f, 32f));
            NoWrap(subtitle);

            var progressLabel = _kit.Text(rect, "ProgressLabel", "0 / 0 delivered", 26f, T.Ink, TextAlignmentOptions.MidlineRight);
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

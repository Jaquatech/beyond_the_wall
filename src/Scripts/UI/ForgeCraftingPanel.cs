using System;
using System.Collections.Generic;
using System.Text;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Rovakylä Blacksmith Forge overlay supporting item salvaging (<em>Hajota</em>),
/// possible-stat inspection, 20-rank all-stat honing (<c>+1%..+20%</c> across lesser &amp; rarer crafting materials),
/// and single-slot deterministic mod tempering (<em>Taonta</em> — max 1 temper per item).
/// </summary>
public partial class ForgeCraftingPanel : Control
{
    private static readonly string[] MaterialOrder =
    {
        "iron_scraps",
        "rune_dust",
        "thunder_flint",
        "heart_of_pohjola"
    };

    /// <summary>
    /// Raised when the player clicks the Close button on the Forge panel.
    /// </summary>
    public event Action? CloseRequested;

    /// <summary>
    /// Raised whenever an item is salvaged, upgraded, or tempered so sibling panels refresh immediately.
    /// </summary>
    public event Action? GearModified;

    private Label _materialsHeaderLabel = null!;
    private VBoxContainer _equippedList = null!;
    private VBoxContainer _inventoryList = null!;
    private Label _emptyInventoryLabel = null!;

    private PanelContainer _targetItemPanel = null!;
    private RichTextLabel _targetItemText = null!;
    private RichTextLabel _possibleStatsText = null!;
    private Label _statusBannerLabel = null!;

    // 20-Rank Upgrade (+1%..+20% All Stats) controls
    private Label _upgradeRankTitleLabel = null!;
    private Label _upgradeCostLabel = null!;
    private Label _upgradeReasonLabel = null!;
    private Button _upgradeButton = null!;

    // Single-slot Temper Mod selector controls
    private Label _temperSectionTitleLabel = null!;
    private VBoxContainer _recipesList = null!;

    private Guid? _selectedItemId;
    private Guid? _statusMessageItemId;
    private string? _recentActionMessage;
    private Color _recentActionColor = UiThemeHelper.PaleGoldText;
    private int _selectedRecipeIndex;

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        BuildLayout();
        SubscribeEvents();
        Refresh();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        UnsubscribeEvents();
    }

    /// <summary>
    /// Preselects a specific equipped or inventory item ID as the Forge target, clearing any stale status banner from another item.
    /// </summary>
    public void SelectItem(Guid? itemId)
    {
        if (_selectedItemId != itemId)
        {
            _selectedItemId = itemId;
            _recentActionMessage = null;
            _statusMessageItemId = null;
        }
        Refresh();
    }

    /// <summary>
    /// Refreshes crafting material counts, salvageable inventory rows, target item preview, upgrade card, and 1-slot temper options.
    /// </summary>
    public void Refresh()
    {
        if (_materialsHeaderLabel is null || !Visible)
        {
            return;
        }

        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        if (character is null)
        {
            _materialsHeaderLabel.Text = "No active hero.";
            _targetItemText.Text = "[color=#96948c]Start or load a champion to use the Rovakylä Forge.[/color]";
            return;
        }

        RefreshMaterialsHeader(character);
        ItemData? target = ResolveSelectedTarget(character, out bool isEquipped);

        // If the selected item changed from the one that produced the last banner message, clear the stale message!
        if (_statusMessageItemId.HasValue && target?.InstanceId != _statusMessageItemId.Value)
        {
            _recentActionMessage = null;
            _statusMessageItemId = null;
        }

        RefreshGearLists(character, target?.InstanceId);
        RefreshTargetCard(character, target, isEquipped);
        RefreshStatusBanner(target);
        RefreshUpgradeCard(character, target);
        RefreshRecipes(character, target);
    }

    private void BuildLayout()
    {
        var scrim = new ColorRect
        {
            Color = UiThemeHelper.DimScrim,
            MouseFilter = MouseFilterEnum.Stop
        };
        scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(scrim);

        var outerMargin = new MarginContainer();
        outerMargin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        outerMargin.AddThemeConstantOverride("margin_left", 76);
        outerMargin.AddThemeConstantOverride("margin_right", 76);
        outerMargin.AddThemeConstantOverride("margin_top", 40);
        outerMargin.AddThemeConstantOverride("margin_bottom", 40);
        AddChild(outerMargin);

        var masterPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        masterPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.BronzeBorder, 2, 6, 20, 16));
        outerMargin.AddChild(masterPanel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 10);
        masterPanel.AddChild(rootVBox);

        // Header row
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 14);
        rootVBox.AddChild(headerRow);

        Label titleLabel = UiThemeHelper.CreateSectionHeader("ROVAKYLÄ BLACKSMITH FORGE — TEMPERING (1 MOD) & +1%–20% UPGRADES", 20);
        titleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(titleLabel);

        var closeBtn = new Button { Text = "Close [F / Esc]" };
        UiThemeHelper.ApplyButtonTheme(closeBtn, fontSize: 14);
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        headerRow.AddChild(closeBtn);

        // Painted Bog-Iron Anvil & Hearth Header Banner + Overlaid Materials Strip
        var forgeBannerCard = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0f, 88f)
        };
        forgeBannerCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.GoldAccent, 2, 4, 3, 3));
        rootVBox.AddChild(forgeBannerCard);

        var hearthArt = new FramedArtBannerControl
        {
            ArtResPath = UiThemeHelper.ForgeHearthBannerPath,
            FrameColor = UiThemeHelper.GoldAccent,
            BottomScrimFraction = 0.65f,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        forgeBannerCard.AddChild(hearthArt);

        var matMargin = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        matMargin.AddThemeConstantOverride("margin_left", 14);
        matMargin.AddThemeConstantOverride("margin_right", 14);
        matMargin.AddThemeConstantOverride("margin_bottom", 8);
        forgeBannerCard.AddChild(matMargin);

        _materialsHeaderLabel = UiThemeHelper.CreateStyledLabel("Gold: 0", UiThemeHelper.PaleGoldText, 14, wrap: true);
        _materialsHeaderLabel.VerticalAlignment = VerticalAlignment.Bottom;
        _materialsHeaderLabel.SizeFlagsVertical = SizeFlags.ExpandFill;
        matMargin.AddChild(_materialsHeaderLabel);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        // Main Split Columns
        var split = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        split.AddThemeConstantOverride("separation", 18);
        rootVBox.AddChild(split);

        split.AddChild(BuildLeftGearAndSalvageColumn());
        split.AddChild(BuildRightCraftColumn());
    }

    private Control BuildLeftGearAndSalvageColumn()
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.88f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 12));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("SELECT ITEM OR SALVAGE (HAJOTA)", 15));
        vbox.AddChild(UiThemeHelper.CreateStyledLabel(
            "Click any Equipped or Bag item to inspect possible stats, upgrade (+1%–20%), or etch 1 Temper Mod.",
            UiThemeHelper.MutedText,
            12,
            wrap: true));

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        vbox.AddChild(scroll);

        var scrollVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        scrollVBox.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(scrollVBox);

        scrollVBox.AddChild(UiThemeHelper.CreateStyledLabel("EQUIPPED GEAR", UiThemeHelper.GoldAccent, 13));
        _equippedList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _equippedList.AddThemeConstantOverride("separation", 6);
        scrollVBox.AddChild(_equippedList);

        scrollVBox.AddChild(UiThemeHelper.CreateDivider());
        scrollVBox.AddChild(UiThemeHelper.CreateStyledLabel("INVENTORY BAG (SELECT OR SALVAGE)", UiThemeHelper.GoldAccent, 13));

        var bulkRow = new HBoxContainer();
        bulkRow.AddThemeConstantOverride("separation", 8);
        scrollVBox.AddChild(bulkRow);

        var salvageCommonBtn = new Button
        {
            Text = "Salvage All Common",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 32f),
            TooltipText = "Salvages all untempered, un-upgraded Common items in your bag."
        };
        UiThemeHelper.ApplyButtonTheme(salvageCommonBtn, isDanger: true, fontSize: 12);
        salvageCommonBtn.Pressed += () => OnBulkSalvagePressed(ItemRarity.Common, "Common");
        bulkRow.AddChild(salvageCommonBtn);

        var salvageMagicBtn = new Button
        {
            Text = "Salvage Common + Magic",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 32f),
            TooltipText = "Salvages all untempered, un-upgraded Common & Magic items in your bag."
        };
        UiThemeHelper.ApplyButtonTheme(salvageMagicBtn, isDanger: true, fontSize: 12);
        salvageMagicBtn.Pressed += () => OnBulkSalvagePressed(ItemRarity.Magic, "Common & Magic");
        bulkRow.AddChild(salvageMagicBtn);

        _emptyInventoryLabel = UiThemeHelper.CreateStyledLabel(
            "No items in inventory bag to salvage.",
            UiThemeHelper.MutedText,
            13,
            wrap: true);
        scrollVBox.AddChild(_emptyInventoryLabel);

        _inventoryList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _inventoryList.AddThemeConstantOverride("separation", 6);
        scrollVBox.AddChild(_inventoryList);

        return panel;
    }

    private Control BuildRightCraftColumn()
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.16f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 12));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("ANVIL TARGET ITEM & POSSIBLE SLOT STATS", 15));

        // Side-by-side Target Item Card + Possible Stats Reference Box sized generously so all affixes & Tempered stat fit without scrolling!
        var topSplit = new HBoxContainer
        {
            CustomMinimumSize = new Vector2(0f, 224f)
        };
        topSplit.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(topSplit);

        _targetItemPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.12f
        };
        _targetItemPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 2, 4, 12, 8));
        topSplit.AddChild(_targetItemPanel);

        var targetScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _targetItemPanel.AddChild(targetScroll);

        _targetItemText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false
        };
        _targetItemText.AddThemeFontSizeOverride("normal_font_size", 13);
        _targetItemText.AddThemeFontSizeOverride("bold_font_size", 14);
        _targetItemText.AddThemeFontSizeOverride("italics_font_size", 12);
        targetScroll.AddChild(_targetItemText);

        var possiblePanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.88f
        };
        possiblePanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 10, 8));
        topSplit.AddChild(possiblePanel);

        var possibleScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        possiblePanel.AddChild(possibleScroll);

        _possibleStatsText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false
        };
        _possibleStatsText.AddThemeFontSizeOverride("normal_font_size", 12);
        _possibleStatsText.AddThemeFontSizeOverride("bold_font_size", 12);
        possibleScroll.AddChild(_possibleStatsText);

        _statusBannerLabel = UiThemeHelper.CreateStyledLabel(
            "Select an item on the left to inspect its temper & upgrade options.",
            UiThemeHelper.PaleGoldText,
            13,
            wrap: true);
        vbox.AddChild(_statusBannerLabel);

        // 1. UPGRADE ALL STATS (+1% -> +20%) CARD
        var upgradeCard = new PanelContainer();
        upgradeCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.GoldAccent, 1, 4, 12, 9));
        vbox.AddChild(upgradeCard);

        var upgRow = new HBoxContainer();
        upgRow.AddThemeConstantOverride("separation", 12);
        upgradeCard.AddChild(upgRow);

        var upgInfo = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        upgInfo.AddThemeConstantOverride("separation", 3);
        upgRow.AddChild(upgInfo);

        _upgradeRankTitleLabel = UiThemeHelper.CreateStyledLabel(
            "FORGE QUALITY UPGRADE: +0 / 20 (+0% All Stats)",
            UiThemeHelper.GoldAccent,
            14,
            wrap: true);
        upgInfo.AddChild(_upgradeRankTitleLabel);

        _upgradeCostLabel = UiThemeHelper.CreateStyledLabel(
            "Ranks 1–10 use Iron Scraps & Rune Dust  •  Ranks 11–20 use rare Ukonkivi & Heart of Pohjola",
            UiThemeHelper.ParchmentText,
            12,
            wrap: true);
        upgInfo.AddChild(_upgradeCostLabel);

        _upgradeReasonLabel = UiThemeHelper.CreateStyledLabel(
            "Select an item to upgrade.",
            UiThemeHelper.MutedText,
            12,
            wrap: true);
        upgInfo.AddChild(_upgradeReasonLabel);

        _upgradeButton = new Button
        {
            Text = "⬆ Upgrade +1%\nAll Stats",
            CustomMinimumSize = new Vector2(148f, 54f),
            Disabled = true
        };
        UiThemeHelper.ApplyButtonTheme(_upgradeButton, isPrimary: true, fontSize: 13);
        _upgradeButton.Pressed += OnUpgradeItemPressed;
        upgRow.AddChild(_upgradeButton);

        // 2. SINGLE TEMPER MOD SELECTOR (1 PER ITEM)
        _temperSectionTitleLabel = UiThemeHelper.CreateSectionHeader("CHOOSE 1 TEMPER MOD TO ADD (0 / 1 USED)", 15);
        vbox.AddChild(_temperSectionTitleLabel);

        var recipeScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        vbox.AddChild(recipeScroll);

        _recipesList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _recipesList.AddThemeConstantOverride("separation", 6);
        recipeScroll.AddChild(_recipesList);

        return panel;
    }

    private void RefreshMaterialsHeader(CharacterSaveData character)
    {
        var sb = new StringBuilder();
        sb.Append($"Gold: {character.Gold:N0}");
        foreach (string matId in MaterialOrder)
        {
            int count = character.CraftingMaterials.TryGetValue(matId, out int qty) ? qty : 0;
            string name = CraftingService.GetMaterialDisplayName(matId);
            sb.Append($"    |    {name}: {count}");
        }

        _materialsHeaderLabel.Text = sb.ToString();
    }

    private void RefreshGearLists(CharacterSaveData character, Guid? selectedId)
    {
        foreach (Node child in _equippedList.GetChildren())
        {
            child.QueueFree();
        }

        foreach (Node child in _inventoryList.GetChildren())
        {
            child.QueueFree();
        }

        foreach (KeyValuePair<EquipmentSlot, ItemData> kvp in character.EquippedItems)
        {
            _equippedList.AddChild(CreateGearRow(kvp.Value, isEquipped: true, isSelected: kvp.Value.InstanceId == selectedId));
        }

        _emptyInventoryLabel.Visible = character.InventoryItems.Count == 0;
        foreach (ItemData item in character.InventoryItems)
        {
            _inventoryList.AddChild(CreateGearRow(item, isEquipped: false, isSelected: item.InstanceId == selectedId));
        }
    }

    private Control CreateGearRow(ItemData item, bool isEquipped, bool isSelected)
    {
        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        row.AddThemeConstantOverride("separation", 8);

        var selectBtn = new Button
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 54f)
        };
        UiThemeHelper.ApplyCardButtonTheme(
            selectBtn,
            UiThemeHelper.GetRarityBorderColor(item.Rarity),
            isSelected: isSelected,
            paddingH: 10,
            paddingV: 5);
        Guid itemId = item.InstanceId;
        selectBtn.Pressed += () => SelectItem(itemId);

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 10);
        margin.AddThemeConstantOverride("margin_right", 10);
        margin.AddThemeConstantOverride("margin_top", 5);
        margin.AddThemeConstantOverride("margin_bottom", 5);
        selectBtn.AddChild(margin);

        var inner = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        inner.AddThemeConstantOverride("separation", 2);
        margin.AddChild(inner);

        string upgBadge = item.UpgradeRank > 0 ? $" [+{item.UpgradeRank}%]" : "";
        ItemAffix? tempered = item.GetTemperedAffix();
        string temperBadge = tempered is not null ? "  •  ⚒ Tempered" : "  •  Untempered";

        Label nameLbl = UiThemeHelper.CreateStyledLabel(
            $"{item.DisplayName}{upgBadge}",
            UiThemeHelper.GetRarityColor(item.Rarity),
            13,
            wrap: true);
        nameLbl.MouseFilter = MouseFilterEnum.Ignore;
        inner.AddChild(nameLbl);

        string tag = isEquipped ? "[Equipped]" : "[Bag]";
        Color metaColor = tempered is not null ? UiThemeHelper.CraftedCyan : UiThemeHelper.MutedText;
        Label metaLbl = UiThemeHelper.CreateStyledLabel(
            $"{tag} {UiThemeHelper.FormatSlotName(item.Slot)} • iPwr {item.ItemPower + item.UpgradeRank * 2}{temperBadge}",
            metaColor,
            11);
        metaLbl.MouseFilter = MouseFilterEnum.Ignore;
        inner.AddChild(metaLbl);

        row.AddChild(selectBtn);

        if (!isEquipped)
        {
            var salvageBtn = new Button
            {
                Text = "Salvage\n(Hajota)",
                CustomMinimumSize = new Vector2(98f, 54f)
            };
            UiThemeHelper.ApplyButtonTheme(salvageBtn, isDanger: true, fontSize: 12);
            salvageBtn.Pressed += () => OnSalvageItemPressed(itemId, item.DisplayName);
            row.AddChild(salvageBtn);
        }

        return row;
    }

    private void RefreshTargetCard(CharacterSaveData character, ItemData? target, bool isEquipped)
    {
        if (target is null)
        {
            _targetItemPanel.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 1, 4, 12, 8));
            _targetItemText.Text = "[color=#96948c]Select an equipped or inventory item on the left to inspect stats, upgrade (+1%–20%), or temper.[/color]";
            _possibleStatsText.Text = "[color=#96948c]Possible slot stats will appear here when an item is selected.[/color]";
            return;
        }

        _targetItemPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.GetRarityBorderColor(target.Rarity), 2, 4, 12, 8));
        _targetItemText.Text = UiThemeHelper.BuildItemRichBbcode(target, character.Level, isEquipped);
        _possibleStatsText.Text = CraftingService.BuildPossibleStatsSummaryBbcode(target.Slot);
    }

    private void RefreshStatusBanner(ItemData? target)
    {
        if (!string.IsNullOrWhiteSpace(_recentActionMessage))
        {
            _statusBannerLabel.Text = _recentActionMessage!;
            _statusBannerLabel.AddThemeColorOverride("font_color", _recentActionColor);
            return;
        }

        if (target is null)
        {
            _statusBannerLabel.Text = "Select an item on the left to inspect its temper & upgrade options.";
            _statusBannerLabel.AddThemeColorOverride("font_color", UiThemeHelper.MutedText);
            return;
        }

        ItemAffix? tempered = target.GetTemperedAffix();
        if (tempered is not null)
        {
            string statStr = LootGenerator.FormatStatLabel(tempered.StatId, target.GetEffectiveAffixValue(tempered));
            _statusBannerLabel.Text = $"⚒ {target.DisplayName}: Tempered ({statStr})  •  Upgrade Rank +{target.UpgradeRank}/20 (+{target.UpgradeRank}% All Stats).";
            _statusBannerLabel.AddThemeColorOverride("font_color", UiThemeHelper.CraftedCyan);
        }
        else
        {
            _statusBannerLabel.Text = $"{target.DisplayName}: Untempered (0/1) — select 1 mod below to add, or upgrade all stats (+{target.UpgradeRank}/20).";
            _statusBannerLabel.AddThemeColorOverride("font_color", UiThemeHelper.PaleGoldText);
        }
    }

    private void RefreshUpgradeCard(CharacterSaveData character, ItemData? target)
    {
        if (target is null)
        {
            _upgradeRankTitleLabel.Text = "FORGE QUALITY UPGRADE: Select an item";
            _upgradeCostLabel.Text = "Upgrades boost Base Stat, Rolled Affixes, and Tempered Mod by +1% per rank (up to +20%).";
            _upgradeReasonLabel.Text = "Select an item on the left.";
            _upgradeReasonLabel.AddThemeColorOverride("font_color", UiThemeHelper.MutedText);
            _upgradeButton.Disabled = true;
            _upgradeButton.Text = "⬆ Upgrade +1%\nAll Stats";
            return;
        }

        int curRank = Math.Clamp(target.UpgradeRank, 0, CraftingService.MaxUpgradeRank);
        if (curRank >= CraftingService.MaxUpgradeRank)
        {
            _upgradeRankTitleLabel.Text = $"FORGE QUALITY UPGRADE: +{curRank} / 20  (+{curRank}% All Stats — MASTERWORKED!)";
            _upgradeCostLabel.Text = "All stats on this item are permanently boosted by +20%.";
            _upgradeReasonLabel.Text = "Maximum rank (+20/20) achieved!";
            _upgradeReasonLabel.AddThemeColorOverride("font_color", UiThemeHelper.SuccessGreen);
            _upgradeButton.Disabled = true;
            _upgradeButton.Text = "✓ Max +20%";
            return;
        }

        int nextRank = curRank + 1;
        string tierHint = nextRank <= 10 ? "Lesser Tier (Ranks 1–10)" : "Rare Tier (Ranks 11–20)";
        _upgradeRankTitleLabel.Text = $"UPGRADE ALL ITEM STATS: +{curRank}% → +{nextRank}%  (Rank {nextRank} / 20 • {tierHint})";

        bool canUpgrade = CraftingService.CanUpgradeItem(character, target, out ItemUpgradeStepCost? cost, out string reason);
        if (cost is not null)
        {
            var costParts = new List<string>();
            foreach ((string matId, int amt) in cost.Materials)
            {
                int owned = character.CraftingMaterials.GetValueOrDefault(matId, 0);
                costParts.Add($"{amt}x {CraftingService.GetMaterialDisplayName(matId)} (Owned: {owned})");
            }
            costParts.Add($"{cost.GoldCost} Gold");
            _upgradeCostLabel.Text = "Cost: " + string.Join("  •  ", costParts);
        }

        _upgradeReasonLabel.Text = reason;
        _upgradeReasonLabel.AddThemeColorOverride("font_color", canUpgrade ? UiThemeHelper.SuccessGreen : UiThemeHelper.DangerRed);
        _upgradeButton.Disabled = !canUpgrade;
        _upgradeButton.Text = $"⬆ Upgrade +{nextRank}%\n(+1% All Stats)";
        UiThemeHelper.ApplyButtonTheme(_upgradeButton, isPrimary: canUpgrade, fontSize: 13);
    }

    private void RefreshRecipes(CharacterSaveData character, ItemData? target)
    {
        foreach (Node child in _recipesList.GetChildren())
        {
            child.QueueFree();
        }

        if (target is null)
        {
            _temperSectionTitleLabel.Text = "CHOOSE 1 TEMPER MOD TO ADD (SELECT AN ITEM)";
            return;
        }

        ItemAffix? existingTemper = target.GetTemperedAffix();
        if (existingTemper is not null)
        {
            string statStr = LootGenerator.FormatStatLabel(existingTemper.StatId, target.GetEffectiveAffixValue(existingTemper));
            _temperSectionTitleLabel.Text = "TEMPERING COMPLETE (1 / 1 PERMANENT MOD LOCKED)";

            var lockedCard = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            lockedCard.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.CraftedCyan, 2, 4, 14, 12));

            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 4);
            lockedCard.AddChild(v);

            v.AddChild(UiThemeHelper.CreateStyledLabel(
                $"⚒ Active Tempered Mod: {statStr}  [Tier {existingTemper.Tier}]",
                UiThemeHelper.CraftedCyan,
                15,
                wrap: true));
            v.AddChild(UiThemeHelper.CreateStyledLabel(
                "Each item can only be tempered once (1/1 used). Use 'Upgrade +1% All Stats' above to scale this tempered stat up to +20%!",
                UiThemeHelper.ParchmentText,
                12,
                wrap: true));

            _recipesList.AddChild(lockedCard);
            return;
        }

        _temperSectionTitleLabel.Text = "SELECT WHICH MOD TO TEMPER ONTO THIS ITEM (0 / 1 USED — PERMANENT CHOICE)";

        IReadOnlyList<CraftingRecipeOption> recipes = CraftingService.GetAllRecipes();
        if (_selectedRecipeIndex < 0 || _selectedRecipeIndex >= recipes.Count)
        {
            _selectedRecipeIndex = 0;
        }

        // Interactive Selected-Mod Action Bar at top + clickable list of all possible mods & roll ranges below!
        CraftingRecipeOption chosen = recipes[_selectedRecipeIndex];
        bool canCraftChosen = CraftingService.CanCraftMod(character, target, chosen, out string chosenReason);

        var applyCard = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        applyCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.10f, 0.13f, 0.16f, 0.98f), UiThemeHelper.CraftedCyan, 2, 4, 12, 9));
        var applyRow = new HBoxContainer();
        applyRow.AddThemeConstantOverride("separation", 12);
        applyCard.AddChild(applyRow);

        var applyInfo = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        applyInfo.AddThemeConstantOverride("separation", 2);
        applyRow.AddChild(applyInfo);

        applyInfo.AddChild(UiThemeHelper.CreateStyledLabel(
            $"Selected Mod: {FormatRecipeTitle(chosen)}",
            UiThemeHelper.CraftedCyan,
            14,
            wrap: true));

        int ownedChosenMat = character.CraftingMaterials.GetValueOrDefault(chosen.MaterialId, 0);
        applyInfo.AddChild(UiThemeHelper.CreateStyledLabel(
            $"Req Lv {chosen.RequiredCharacterLevel}  •  {chosen.MaterialCost}x {CraftingService.GetMaterialDisplayName(chosen.MaterialId)} (Owned: {ownedChosenMat})  •  {chosen.GoldCost} Gold",
            UiThemeHelper.ParchmentText,
            12,
            wrap: true));
        applyInfo.AddChild(UiThemeHelper.CreateStyledLabel(
            canCraftChosen ? "Ready — click 'Add Selected Mod' to permanently temper (1/1)." : chosenReason,
            canCraftChosen ? UiThemeHelper.SuccessGreen : UiThemeHelper.DangerRed,
            12,
            wrap: true));

        var forgeChosenBtn = new Button
        {
            Text = "⚒ Add Selected\nMod (1/1)",
            CustomMinimumSize = new Vector2(148f, 52f),
            Disabled = !canCraftChosen
        };
        UiThemeHelper.ApplyButtonTheme(forgeChosenBtn, isPrimary: canCraftChosen, fontSize: 13);
        forgeChosenBtn.Pressed += () => OnCraftRecipePressed(target, chosen);
        applyRow.AddChild(forgeChosenBtn);
        _recipesList.AddChild(applyCard);

        for (int i = 0; i < recipes.Count; i++)
        {
            int capturedIdx = i;
            CraftingRecipeOption recipe = recipes[i];
            bool isSelectedMod = i == _selectedRecipeIndex;
            bool canCraft = CraftingService.CanCraftMod(character, target, recipe, out string reason);

            var modBtn = new Button
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 44f),
                Alignment = HorizontalAlignment.Left
            };
            UiThemeHelper.ApplyCardButtonTheme(
                modBtn,
                isSelectedMod ? UiThemeHelper.CraftedCyan : UiThemeHelper.IronBorder,
                isSelected: isSelectedMod,
                paddingH: 10,
                paddingV: 6);
            modBtn.Pressed += () =>
            {
                _selectedRecipeIndex = capturedIdx;
                Refresh();
            };

            var rowMargin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            rowMargin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            rowMargin.AddThemeConstantOverride("margin_left", 10);
            rowMargin.AddThemeConstantOverride("margin_right", 10);
            rowMargin.AddThemeConstantOverride("margin_top", 4);
            rowMargin.AddThemeConstantOverride("margin_bottom", 4);
            modBtn.AddChild(rowMargin);

            var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            h.AddThemeConstantOverride("separation", 10);
            rowMargin.AddChild(h);

            string radio = isSelectedMod ? "◉" : "○";
            Label nameL = UiThemeHelper.CreateStyledLabel(
                $"{radio}  {FormatRecipeTitle(recipe)}",
                isSelectedMod ? UiThemeHelper.CraftedCyan : UiThemeHelper.PaleGoldText,
                13);
            nameL.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            nameL.MouseFilter = MouseFilterEnum.Ignore;
            h.AddChild(nameL);

            string statusRight = canCraft
                ? $"{recipe.MaterialCost}x {ShortMatName(recipe.MaterialId)} • {recipe.GoldCost}g"
                : reason;
            Label rightL = UiThemeHelper.CreateStyledLabel(
                statusRight,
                canCraft ? UiThemeHelper.SuccessGreen : UiThemeHelper.MutedText,
                11);
            rightL.MouseFilter = MouseFilterEnum.Ignore;
            h.AddChild(rightL);

            _recipesList.AddChild(modBtn);
        }
    }

    private static string ShortMatName(string matId) => matId switch
    {
        CraftingService.MaterialIronScraps => "Iron Scraps",
        CraftingService.MaterialRuneDust => "Rune Dust",
        CraftingService.MaterialThunderFlint => "Ukonkivi",
        CraftingService.MaterialHeartOfPohjola => "Heart of Pohjola",
        _ => matId
    };

    private static string FormatRecipeTitle(CraftingRecipeOption recipe)
    {
        if (recipe.DisplayLabel.Contains('(', StringComparison.Ordinal))
        {
            return $"[Tier {recipe.Tier}] {recipe.DisplayLabel}";
        }

        bool isPercentStat = recipe.StatId is "cold_resist"
            or "lightning_resist"
            or "crit_chance"
            or "crit_damage"
            or "move_speed"
            or "core_skill_damage";

        string range = isPercentStat
            ? $"{recipe.MinRoll * 100f:0.#}% – {recipe.MaxRoll * 100f:0.#}%"
            : $"{recipe.MinRoll:0.##} – {recipe.MaxRoll:0.##}";

        return $"[Tier {recipe.Tier}] {recipe.DisplayLabel}  ({range})";
    }

    private ItemData? ResolveSelectedTarget(CharacterSaveData character, out bool isEquipped)
    {
        if (_selectedItemId is { } targetId)
        {
            foreach (ItemData equipped in character.EquippedItems.Values)
            {
                if (equipped.InstanceId == targetId)
                {
                    isEquipped = true;
                    return equipped;
                }
            }

            foreach (ItemData bagItem in character.InventoryItems)
            {
                if (bagItem.InstanceId == targetId)
                {
                    isEquipped = false;
                    return bagItem;
                }
            }
        }

        if (character.EquippedItems.TryGetValue(EquipmentSlot.MainHand, out ItemData? mainHand))
        {
            _selectedItemId = mainHand.InstanceId;
            isEquipped = true;
            return mainHand;
        }

        if (character.InventoryItems.Count > 0)
        {
            _selectedItemId = character.InventoryItems[0].InstanceId;
            isEquipped = false;
            return character.InventoryItems[0];
        }

        isEquipped = false;
        return null;
    }

    private void OnBulkSalvagePressed(ItemRarity maxRarity, string label)
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is null || character is null)
        {
            return;
        }

        IReadOnlyDictionary<string, int> gained = CraftingService.SalvageAllByMaxRarity(character, maxRarity, out int count);
        if (count <= 0)
        {
            _recentActionMessage = $"No untempered {label} bag items to bulk-salvage.";
            _recentActionColor = UiThemeHelper.MutedText;
            _statusMessageItemId = _selectedItemId;
            Refresh();
            return;
        }

        _selectedItemId = null;
        session.SaveActiveCharacter();
        NordicAudioService.Play(NordicSfxKind.ForgeSalvageCrunch);

        var parts = new List<string>();
        foreach (KeyValuePair<string, int> kvp in gained)
        {
            if (kvp.Value > 0)
            {
                parts.Add($"+{kvp.Value} {CraftingService.GetMaterialDisplayName(kvp.Key)}");
            }
        }

        string msg = $"Bulk-salvaged {count} {label} item(s): {string.Join(", ", parts)}.";
        _recentActionMessage = msg;
        _recentActionColor = UiThemeHelper.GoldAccent;
        _statusMessageItemId = null;
        session.PostNotification(msg);
        GearModified?.Invoke();
        Refresh();
    }

    private void OnSalvageItemPressed(Guid itemId, string itemName)
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is null || character is null)
        {
            return;
        }

        IReadOnlyDictionary<string, int> gained = CraftingService.SalvageItem(character, itemId);
        if (_selectedItemId == itemId)
        {
            _selectedItemId = null;
        }

        session.SaveActiveCharacter();

        var parts = new List<string>();
        foreach (KeyValuePair<string, int> kvp in gained)
        {
            if (kvp.Value > 0)
            {
                parts.Add($"+{kvp.Value} {CraftingService.GetMaterialDisplayName(kvp.Key)}");
            }
        }

        string gainedText = parts.Count > 0 ? string.Join(", ", parts) : "no materials";
        string msg = $"Salvaged {itemName}: {gainedText}.";
        NordicAudioService.Play(NordicSfxKind.ForgeSalvageCrunch);
        _recentActionMessage = msg;
        _recentActionColor = UiThemeHelper.GoldAccent;
        _statusMessageItemId = _selectedItemId;
        session.PostNotification(msg);

        GearModified?.Invoke();
        Refresh();
    }

    private void OnUpgradeItemPressed()
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is null || character is null)
        {
            return;
        }

        ItemData? target = ResolveSelectedTarget(character, out _);
        if (target is null)
        {
            return;
        }

        bool success = CraftingService.TryUpgradeItem(character, target, out string message);
        _recentActionMessage = message;
        _recentActionColor = success ? UiThemeHelper.SuccessGreen : UiThemeHelper.DangerRed;
        _statusMessageItemId = target.InstanceId;

        if (success)
        {
            NordicAudioService.Play(NordicSfxKind.ForgeAnvilClang);
            session.RecalculateStats();
            session.SaveActiveCharacter();
            session.PostNotification(message);
            GearModified?.Invoke();
        }

        Refresh();
    }

    private void OnCraftRecipePressed(ItemData? target, CraftingRecipeOption recipe)
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is null || character is null || target is null)
        {
            return;
        }

        bool success = CraftingService.TryCraftMod(character, target, recipe, out string message);
        _recentActionMessage = message;
        _recentActionColor = success ? UiThemeHelper.CraftedCyan : UiThemeHelper.DangerRed;
        _statusMessageItemId = target.InstanceId;

        if (success)
        {
            NordicAudioService.Play(NordicSfxKind.ForgeAnvilClang);
            session.RecalculateStats();
            session.SaveActiveCharacter();
            session.PostNotification(message);
            GearModified?.Invoke();
        }

        Refresh();
    }

    private void SubscribeEvents()
    {
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted += Refresh;
            session.InventoryOrEquipmentChanged += Refresh;
            session.StatsOrVitalsChanged += Refresh;
        }
    }

    private void UnsubscribeEvents()
    {
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted -= Refresh;
            session.InventoryOrEquipmentChanged -= Refresh;
            session.StatsOrVitalsChanged -= Refresh;
        }
    }
}

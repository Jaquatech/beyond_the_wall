using System;
using System.Collections.Generic;
using System.Text;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Rovakylä Blacksmith Forge overlay supporting slot-meaningful Finnish dismantling (<em>Hajota</em>),
/// Witcher 3-inspired Quest Smithing Diagrams (<em>Taontakaavat</em>),
/// 20-rank all-stat honing (<c>+1%..+20%</c>), and single-slot deterministic mod tempering (<em>Taonta</em> — max 1 temper per item).
/// </summary>
public partial class ForgeCraftingPanel : Control
{
    private enum ForgeRightMode
    {
        TemperAndUpgrade = 0,
        SmithingDiagrams = 1
    }

    public event Action? CloseRequested;
    public event Action? GearModified;

    private Label _materialsHeaderLabel = null!;
    private Label _bagCapacityHeaderLabel = null!;
    private VBoxContainer _equippedList = null!;
    private VBoxContainer _inventoryList = null!;
    private Label _emptyInventoryLabel = null!;

    private Button _modeTemperBtn = null!;
    private Button _modeDiagramsBtn = null!;
    private VBoxContainer _temperUpgradeContainer = null!;
    private VBoxContainer _diagramsContainer = null!;

    private PanelContainer _targetItemPanel = null!;
    private ItemArtworkShowcaseControl _targetShowcase = null!;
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

    // Smithing Diagrams (Quest Recipes) controls
    private PanelContainer _diagramDetailCard = null!;
    private ItemArtworkShowcaseControl _diagramShowcase = null!;
    private RichTextLabel _diagramDetailText = null!;
    private Label _diagramStatusLabel = null!;
    private Button _forgeDiagramButton = null!;
    private VBoxContainer _diagramsList = null!;

    private ForgeRightMode _activeRightMode = ForgeRightMode.TemperAndUpgrade;
    private Guid? _selectedItemId;
    private Guid? _statusMessageItemId;
    private string? _recentActionMessage;
    private Color _recentActionColor = UiThemeHelper.PaleGoldText;
    private int _selectedRecipeIndex;
    private int _selectedDiagramIndex;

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
    /// Preselects a specific equipped or inventory item ID as the Forge target in Temper &amp; Upgrade mode.
    /// </summary>
    public void SelectItem(Guid? itemId)
    {
        if (itemId.HasValue)
        {
            _activeRightMode = ForgeRightMode.TemperAndUpgrade;
        }
        if (_selectedItemId != itemId)
        {
            _selectedItemId = itemId;
            _recentActionMessage = null;
            _statusMessageItemId = null;
        }
        Refresh();
    }

    /// <summary>
    /// Refreshes Finnish crafting materials, dismantle rows, temper/upgrade controls, and Quest Smithing Diagrams.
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

        CraftingService.EnsureStarterAndQuestDiagramsUnlocked(character);
        RefreshMaterialsHeader(character);
        ItemData? target = ResolveSelectedTarget(character, out bool isEquipped);

        if (_statusMessageItemId.HasValue && target?.InstanceId != _statusMessageItemId.Value && _activeRightMode == ForgeRightMode.TemperAndUpgrade)
        {
            _recentActionMessage = null;
            _statusMessageItemId = null;
        }

        RefreshRightModeToggle(character);
        RefreshGearLists(character, target?.InstanceId);
        RefreshTargetCard(character, target, isEquipped);
        RefreshStatusBanner(target);
        RefreshUpgradeCard(character, target);
        RefreshRecipes(character, target);
        RefreshSmithingDiagrams(character);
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
        outerMargin.AddThemeConstantOverride("margin_left", 64);
        outerMargin.AddThemeConstantOverride("margin_right", 64);
        outerMargin.AddThemeConstantOverride("margin_top", 36);
        outerMargin.AddThemeConstantOverride("margin_bottom", 36);
        AddChild(outerMargin);

        var masterPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        masterPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.BronzeBorder, 2, 6, 18, 14));
        outerMargin.AddChild(masterPanel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 8);
        masterPanel.AddChild(rootVBox);

        // Header row
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 14);
        rootVBox.AddChild(headerRow);

        Label titleLabel = UiThemeHelper.CreateSectionHeader("ROVAKYLÄ BLACKSMITH FORGE — DISMANTLING, QUEST DIAGRAMS & TEMPERING", 19);
        titleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(titleLabel);

        var closeBtn = new Button { Text = "Close [F / Esc]" };
        UiThemeHelper.ApplyButtonTheme(closeBtn, fontSize: 13);
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        headerRow.AddChild(closeBtn);

        // Painted Bog-Iron Anvil & Hearth Header Banner + Overlaid 10-Material Strip
        var forgeBannerCard = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0f, 84f)
        };
        forgeBannerCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.GoldAccent, 2, 4, 3, 3));
        rootVBox.AddChild(forgeBannerCard);

        var hearthArt = new FramedArtBannerControl
        {
            ArtResPath = UiThemeHelper.ForgeHearthBannerPath,
            FrameColor = UiThemeHelper.GoldAccent,
            BottomScrimFraction = 0.78f,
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
        matMargin.AddThemeConstantOverride("margin_left", 12);
        matMargin.AddThemeConstantOverride("margin_right", 12);
        matMargin.AddThemeConstantOverride("margin_bottom", 6);
        forgeBannerCard.AddChild(matMargin);

        _materialsHeaderLabel = UiThemeHelper.CreateStyledLabel("Gold: 0", UiThemeHelper.PaleGoldText, 12, wrap: true);
        _materialsHeaderLabel.VerticalAlignment = VerticalAlignment.Bottom;
        _materialsHeaderLabel.SizeFlagsVertical = SizeFlags.ExpandFill;
        matMargin.AddChild(_materialsHeaderLabel);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        // Main Split Columns
        var split = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        split.AddThemeConstantOverride("separation", 16);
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
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 12, 10));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 7);
        panel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("SELECT GEAR OR DISMANTLE (HAJOTA)", 15));
        vbox.AddChild(UiThemeHelper.CreateStyledLabel(
            "Dismantling yields materials by slot: Plate/Axes → Suomalmia Iron • Boots/Gloves → Poronnahka Leather • Jewelry → Silver/Gold & Gems!",
            UiThemeHelper.MutedText,
            11,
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
        scrollVBox.AddThemeConstantOverride("separation", 7);
        scroll.AddChild(scrollVBox);

        scrollVBox.AddChild(UiThemeHelper.CreateStyledLabel("EQUIPPED GEAR", UiThemeHelper.GoldAccent, 13));
        _equippedList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _equippedList.AddThemeConstantOverride("separation", 6);
        scrollVBox.AddChild(_equippedList);

        scrollVBox.AddChild(UiThemeHelper.CreateDivider());
        _bagCapacityHeaderLabel = UiThemeHelper.CreateStyledLabel("CARRY PACK (DISMANTLE OR SELECT)", UiThemeHelper.GoldAccent, 13);
        scrollVBox.AddChild(_bagCapacityHeaderLabel);

        var bulkRow = new HBoxContainer();
        bulkRow.AddThemeConstantOverride("separation", 8);
        scrollVBox.AddChild(bulkRow);

        var salvageCommonBtn = new Button
        {
            Text = "Dismantle All Common",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 32f),
            TooltipText = "Dismantles all untempered, un-upgraded Common items into Iron, Leather, Birch & Silver."
        };
        UiThemeHelper.ApplyButtonTheme(salvageCommonBtn, isDanger: true, fontSize: 12);
        salvageCommonBtn.Pressed += () => OnBulkSalvagePressed(ItemRarity.Common, "Common");
        bulkRow.AddChild(salvageCommonBtn);

        var salvageMagicBtn = new Button
        {
            Text = "Dismantle Common + Magic",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 32f),
            TooltipText = "Dismantles all untempered, un-upgraded Common & Magic items into metals, leather, gems & Rune Dust."
        };
        UiThemeHelper.ApplyButtonTheme(salvageMagicBtn, isDanger: true, fontSize: 12);
        salvageMagicBtn.Pressed += () => OnBulkSalvagePressed(ItemRarity.Magic, "Common & Magic");
        bulkRow.AddChild(salvageMagicBtn);

        _emptyInventoryLabel = UiThemeHelper.CreateStyledLabel(
            "No items in carry pack to dismantle.",
            UiThemeHelper.MutedText,
            12,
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
            SizeFlagsStretchRatio = 1.18f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 12, 10));

        var rootRight = new VBoxContainer();
        rootRight.AddThemeConstantOverride("separation", 8);
        panel.AddChild(rootRight);

        // Mode Switcher Bar: [Temper & Upgrade Gear]  |  [Smithing Diagrams (Quest Recipes)]
        var modeRow = new HBoxContainer();
        modeRow.AddThemeConstantOverride("separation", 8);
        rootRight.AddChild(modeRow);

        _modeTemperBtn = new Button
        {
            Text = "★ Temper (1/1) & Upgrade (+1%–20%)",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 36f)
        };
        _modeTemperBtn.Pressed += () =>
        {
            _activeRightMode = ForgeRightMode.TemperAndUpgrade;
            Refresh();
        };
        modeRow.AddChild(_modeTemperBtn);

        _modeDiagramsBtn = new Button
        {
            Text = "❖ Smithing Diagrams (Quest Recipes)",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 36f)
        };
        _modeDiagramsBtn.Pressed += () =>
        {
            _activeRightMode = ForgeRightMode.SmithingDiagrams;
            Refresh();
        };
        modeRow.AddChild(_modeDiagramsBtn);

        // --- Container A: Temper & Upgrade Selected Item ---
        _temperUpgradeContainer = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _temperUpgradeContainer.AddThemeConstantOverride("separation", 8);
        rootRight.AddChild(_temperUpgradeContainer);

        var topSplit = new HBoxContainer
        {
            CustomMinimumSize = new Vector2(0f, 208f)
        };
        topSplit.AddThemeConstantOverride("separation", 10);
        _temperUpgradeContainer.AddChild(topSplit);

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

        var targetHBox = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        targetHBox.AddThemeConstantOverride("separation", 12);
        _targetItemPanel.AddChild(targetHBox);

        _targetShowcase = new ItemArtworkShowcaseControl
        {
            CustomMinimumSize = new Vector2(168f, 142f),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Frameless = true,
            ShowArchetypeCaption = false,
            Visible = false
        };
        targetHBox.AddChild(_targetShowcase);

        var targetScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        targetHBox.AddChild(targetScroll);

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
            12,
            wrap: true);
        _temperUpgradeContainer.AddChild(_statusBannerLabel);

        var upgradeCard = new PanelContainer();
        upgradeCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.GoldAccent, 1, 4, 12, 8));
        _temperUpgradeContainer.AddChild(upgradeCard);

        var upgRow = new HBoxContainer();
        upgRow.AddThemeConstantOverride("separation", 12);
        upgradeCard.AddChild(upgRow);

        var upgInfo = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        upgInfo.AddThemeConstantOverride("separation", 2);
        upgRow.AddChild(upgInfo);

        _upgradeRankTitleLabel = UiThemeHelper.CreateStyledLabel(
            "FORGE QUALITY UPGRADE: +0 / 20 (+0% All Stats)",
            UiThemeHelper.GoldAccent,
            13,
            wrap: true);
        upgInfo.AddChild(_upgradeRankTitleLabel);

        _upgradeCostLabel = UiThemeHelper.CreateStyledLabel(
            "Ranks 1–10 use Suomalmia & Loitsupöly  •  Ranks 11–20 use rare Ukonkivi & Pohjolan Sydän",
            UiThemeHelper.ParchmentText,
            11,
            wrap: true);
        upgInfo.AddChild(_upgradeCostLabel);

        _upgradeReasonLabel = UiThemeHelper.CreateStyledLabel(
            "Select an item to upgrade.",
            UiThemeHelper.MutedText,
            11,
            wrap: true);
        upgInfo.AddChild(_upgradeReasonLabel);

        _upgradeButton = new Button
        {
            Text = "▲ Upgrade +1%\nAll Stats",
            CustomMinimumSize = new Vector2(144f, 52f),
            Disabled = true
        };
        UiThemeHelper.ApplyButtonTheme(_upgradeButton, isPrimary: true, fontSize: 13);
        _upgradeButton.Pressed += OnUpgradeItemPressed;
        upgRow.AddChild(_upgradeButton);

        _temperSectionTitleLabel = UiThemeHelper.CreateSectionHeader("CHOOSE 1 TEMPER MOD TO ADD (0 / 1 USED)", 14);
        _temperUpgradeContainer.AddChild(_temperSectionTitleLabel);

        var recipeScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _temperUpgradeContainer.AddChild(recipeScroll);

        _recipesList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _recipesList.AddThemeConstantOverride("separation", 6);
        recipeScroll.AddChild(_recipesList);

        // --- Container B: Witcher 3-Inspired Quest Smithing Diagrams (Taontakaavat) ---
        _diagramsContainer = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Visible = false
        };
        _diagramsContainer.AddThemeConstantOverride("separation", 8);
        rootRight.AddChild(_diagramsContainer);

        _diagramDetailCard = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0f, 212f)
        };
        _diagramDetailCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.GoldAccent, 2, 4, 12, 10));
        _diagramsContainer.AddChild(_diagramDetailCard);

        var diagDetailHBox = new HBoxContainer();
        diagDetailHBox.AddThemeConstantOverride("separation", 12);
        _diagramDetailCard.AddChild(diagDetailHBox);

        _diagramShowcase = new ItemArtworkShowcaseControl
        {
            CustomMinimumSize = new Vector2(168f, 142f),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Frameless = true,
            ShowArchetypeCaption = false
        };
        diagDetailHBox.AddChild(_diagramShowcase);

        var diagTextScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        diagDetailHBox.AddChild(diagTextScroll);

        _diagramDetailText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false
        };
        _diagramDetailText.AddThemeFontSizeOverride("normal_font_size", 12);
        _diagramDetailText.AddThemeFontSizeOverride("bold_font_size", 14);
        _diagramDetailText.AddThemeFontSizeOverride("italics_font_size", 12);
        diagTextScroll.AddChild(_diagramDetailText);

        var diagActionCol = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(168f, 0f),
            Alignment = BoxContainer.AlignmentMode.Center
        };
        diagActionCol.AddThemeConstantOverride("separation", 6);
        diagDetailHBox.AddChild(diagActionCol);

        _forgeDiagramButton = new Button
        {
            Text = "★ Forge Item\nFrom Diagram",
            CustomMinimumSize = new Vector2(164f, 64f),
            Disabled = true
        };
        UiThemeHelper.ApplyButtonTheme(_forgeDiagramButton, isPrimary: true, fontSize: 14);
        _forgeDiagramButton.Pressed += OnForgeDiagramPressed;
        diagActionCol.AddChild(_forgeDiagramButton);

        _diagramStatusLabel = UiThemeHelper.CreateStyledLabel(
            "Complete Frontier Quests to discover new Smithing Diagrams!",
            UiThemeHelper.PaleGoldText,
            12,
            wrap: true);
        _diagramsContainer.AddChild(_diagramStatusLabel);

        _diagramsContainer.AddChild(UiThemeHelper.CreateSectionHeader("AVAILABLE & QUEST-DISCOVERABLE SMITHING DIAGRAMS", 14));

        var diagListScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _diagramsContainer.AddChild(diagListScroll);

        _diagramsList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _diagramsList.AddThemeConstantOverride("separation", 6);
        diagListScroll.AddChild(_diagramsList);

        return panel;
    }

    private void RefreshRightModeToggle(CharacterSaveData character)
    {
        IReadOnlyList<SmithingDiagramDefinition> allDiagrams = CraftingService.GetAllDiagrams();
        int unlockedCount = 0;
        foreach (SmithingDiagramDefinition d in allDiagrams)
        {
            if (CraftingService.IsDiagramUnlocked(character, d))
            {
                unlockedCount++;
            }
        }

        _modeDiagramsBtn.Text = $"❖ Forge From Diagrams ({unlockedCount}/{allDiagrams.Count} Learned)";
        UiThemeHelper.ApplyButtonTheme(_modeTemperBtn, isPrimary: _activeRightMode == ForgeRightMode.TemperAndUpgrade, fontSize: 13);
        UiThemeHelper.ApplyButtonTheme(_modeDiagramsBtn, isPrimary: _activeRightMode == ForgeRightMode.SmithingDiagrams, fontSize: 13);

        _temperUpgradeContainer.Visible = _activeRightMode == ForgeRightMode.TemperAndUpgrade;
        _diagramsContainer.Visible = _activeRightMode == ForgeRightMode.SmithingDiagrams;
    }

    private void RefreshMaterialsHeader(CharacterSaveData character)
    {
        int M(string id) => character.CraftingMaterials.GetValueOrDefault(id, 0);

        var sb = new StringBuilder();
        sb.AppendLine(
            $"Gold: {character.Gold:N0}   |   Suomalmia (Iron): {M(CraftingService.MaterialIronScraps)}   |   " +
            $"Poronnahka (Leather): {M(CraftingService.MaterialReindeerHide)}   |   Visakoivu (Birch): {M(CraftingService.MaterialCurlyBirch)}   |   " +
            $"Silver & Gold: {M(CraftingService.MaterialSilverGold)}");
        sb.Append(
            $"Routakide (Frost Gem): {M(CraftingService.MaterialFrostQuartz)}   |   Ukonpihka (Storm Gem): {M(CraftingService.MaterialStormAmber)}   |   " +
            $"Loitsupöly: {M(CraftingService.MaterialRuneDust)}   |   Ukonkivi: {M(CraftingService.MaterialThunderFlint)}   |   " +
            $"Sammon Sirpale: {M(CraftingService.MaterialSampoShard)}   |   Pohjolan Sydän: {M(CraftingService.MaterialHeartOfPohjola)}");

        _materialsHeaderLabel.Text = sb.ToString();

        float curW = GameSession.Instance?.GetCurrentBagWeightKg(character) ?? 0f;
        float maxW = GameSession.Instance?.GetMaxCarryWeightKg(character) ?? GameSession.BaseCarryWeightKg;
        _bagCapacityHeaderLabel.Text =
            $"CARRY PACK ({character.InventoryItems.Count}/{GameSession.MaxInventoryCapacity} ITEMS  •  Wt {curW:0.0}/{maxW:0.0} KG)";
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
            CustomMinimumSize = new Vector2(0f, isEquipped ? 56f : 64f)
        };
        UiThemeHelper.ApplyCardButtonTheme(
            selectBtn,
            UiThemeHelper.GetRarityBorderColor(item.Rarity),
            isSelected: isSelected,
            paddingH: 8,
            paddingV: 5);
        Guid itemId = item.InstanceId;
        selectBtn.Pressed += () => SelectItem(itemId);

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 4);
        margin.AddThemeConstantOverride("margin_right", 8);
        margin.AddThemeConstantOverride("margin_top", 3);
        margin.AddThemeConstantOverride("margin_bottom", 3);
        selectBtn.AddChild(margin);

        var rowContent = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        rowContent.AddThemeConstantOverride("separation", 8);
        margin.AddChild(rowContent);

        var icon = new ItemSlotIconControl
        {
            CustomMinimumSize = new Vector2(48f, 48f),
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        icon.Configure(item, item.Slot);
        rowContent.AddChild(icon);

        var inner = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        inner.AddThemeConstantOverride("separation", 1);
        rowContent.AddChild(inner);

        string upgBadge = item.UpgradeRank > 0 ? $" [+{item.UpgradeRank}%]" : "";
        ItemAffix? tempered = item.GetTemperedAffix();
        string temperBadge = tempered is not null ? " • ★ Tempered" : "";

        Label nameLbl = UiThemeHelper.CreateStyledLabel(
            $"{item.DisplayName}{upgBadge}",
            UiThemeHelper.GetRarityColor(item.Rarity),
            12,
            wrap: true);
        nameLbl.MouseFilter = MouseFilterEnum.Ignore;
        inner.AddChild(nameLbl);

        string tag = isEquipped ? "[Equipped]" : "[Pack]";
        Color metaColor = tempered is not null ? UiThemeHelper.CraftedCyan : UiThemeHelper.MutedText;
        Label metaLbl = UiThemeHelper.CreateStyledLabel(
            $"{tag} {UiThemeHelper.FormatSlotName(item.Slot)} • iPwr {item.EffectiveItemPower} • {item.WeightKg:0.0}kg{temperBadge}",
            metaColor,
            10);
        metaLbl.MouseFilter = MouseFilterEnum.Ignore;
        inner.AddChild(metaLbl);

        if (!isEquipped)
        {
            Label yieldLbl = UiThemeHelper.CreateStyledLabel(
                $"Hajota → {CraftingService.DescribeDismantleYieldShort(item)}",
                new Color(0.84f, 0.74f, 0.46f),
                10,
                wrap: true);
            yieldLbl.MouseFilter = MouseFilterEnum.Ignore;
            inner.AddChild(yieldLbl);
        }

        row.AddChild(selectBtn);

        if (!isEquipped)
        {
            var salvageBtn = new Button
            {
                Text = "Dismantle\n(Hajota)",
                CustomMinimumSize = new Vector2(96f, 64f),
                TooltipText = $"Dismantle into: {CraftingService.DescribeDismantleYieldShort(item)}"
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
            _targetShowcase.Visible = false;
            _targetItemPanel.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 1, 4, 12, 8));
            _targetItemText.Text = "[color=#96948c]Select an equipped or pack item on the left to inspect stats, upgrade (+1%–20%), or temper.[/color]";
            _possibleStatsText.Text = "[color=#96948c]Possible slot stats & dismantle components appear here when an item is selected.[/color]";
            return;
        }

        _targetShowcase.SetItem(target, target.Slot);
        _targetShowcase.Visible = true;

        _targetItemPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.GetRarityBorderColor(target.Rarity), 2, 4, 8, 6));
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
            _statusBannerLabel.Text = $"★ {target.DisplayName}: Tempered ({statStr})  •  Upgrade Rank +{target.UpgradeRank}/20 (+{target.UpgradeRank}% All Stats).";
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
            _upgradeButton.Text = "▲ Upgrade +1%\nAll Stats";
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
                costParts.Add($"{amt}x {CraftingService.GetMaterialShortName(matId)} (Owned: {owned})");
            }
            costParts.Add($"{cost.GoldCost} Gold");
            _upgradeCostLabel.Text = "Cost: " + string.Join("  •  ", costParts);
        }

        _upgradeReasonLabel.Text = reason;
        _upgradeReasonLabel.AddThemeColorOverride("font_color", canUpgrade ? UiThemeHelper.SuccessGreen : UiThemeHelper.DangerRed);
        _upgradeButton.Disabled = !canUpgrade;
        _upgradeButton.Text = $"▲ Upgrade +{nextRank}%\n(+1% All Stats)";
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
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.CraftedCyan, 2, 4, 14, 10));

            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 4);
            lockedCard.AddChild(v);

            v.AddChild(UiThemeHelper.CreateStyledLabel(
                $"★ Active Tempered Mod: {statStr}  [Tier {existingTemper.Tier}]",
                UiThemeHelper.CraftedCyan,
                14,
                wrap: true));
            v.AddChild(UiThemeHelper.CreateStyledLabel(
                "Each item can only be tempered once (1/1 used). Use 'Upgrade +1% All Stats' above to scale this tempered stat up to +20%!",
                UiThemeHelper.ParchmentText,
                12,
                wrap: true));

            _recipesList.AddChild(lockedCard);
            return;
        }

        _temperSectionTitleLabel.Text = $"SELECT TEMPER MOD FOR {target.Slot.ToString().ToUpperInvariant()} (0 / 1 USED — PERMANENT)";

        IReadOnlyList<CraftingRecipeOption> recipes = CraftingService.GetRecipesForSlot(target.Slot);
        if (_selectedRecipeIndex < 0 || _selectedRecipeIndex >= recipes.Count)
        {
            _selectedRecipeIndex = 0;
        }

        CraftingRecipeOption chosen = recipes[_selectedRecipeIndex];
        bool canCraftChosen = CraftingService.CanCraftMod(character, target, chosen, out string chosenReason);

        var applyCard = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        applyCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.10f, 0.13f, 0.16f, 0.98f), UiThemeHelper.CraftedCyan, 2, 4, 12, 8));
        var applyRow = new HBoxContainer();
        applyRow.AddThemeConstantOverride("separation", 12);
        applyCard.AddChild(applyRow);

        var applyInfo = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        applyInfo.AddThemeConstantOverride("separation", 2);
        applyRow.AddChild(applyInfo);

        var selectedModRtl = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
            Text = FormatRecipeBbcode(chosen, "★", isSelected: true)
        };
        selectedModRtl.AddThemeFontSizeOverride("normal_font_size", 13);
        selectedModRtl.AddThemeFontSizeOverride("bold_font_size", 13);
        applyInfo.AddChild(selectedModRtl);

        int ownedChosenMat = character.CraftingMaterials.GetValueOrDefault(chosen.MaterialId, 0);
        applyInfo.AddChild(UiThemeHelper.CreateStyledLabel(
            $"Req Lv {chosen.RequiredCharacterLevel}  •  {chosen.MaterialCost}x {CraftingService.GetMaterialDisplayName(chosen.MaterialId)} (Owned: {ownedChosenMat})  •  {chosen.GoldCost} Gold",
            UiThemeHelper.ParchmentText,
            11,
            wrap: true));
        applyInfo.AddChild(UiThemeHelper.CreateStyledLabel(
            canCraftChosen ? "Ready — click 'Add Selected Mod' to permanently temper (1/1)." : chosenReason,
            canCraftChosen ? UiThemeHelper.SuccessGreen : UiThemeHelper.DangerRed,
            11,
            wrap: true));

        var forgeChosenBtn = new Button
        {
            Text = "★ Add Selected\nMod (1/1)",
            CustomMinimumSize = new Vector2(144f, 50f),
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
                CustomMinimumSize = new Vector2(0f, 42f),
                Alignment = HorizontalAlignment.Left
            };
            UiThemeHelper.ApplyCardButtonTheme(
                modBtn,
                isSelectedMod ? UiThemeHelper.CraftedCyan : UiThemeHelper.IronBorder,
                isSelected: isSelectedMod,
                paddingH: 10,
                paddingV: 5);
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
            var nameRtl = new RichTextLabel
            {
                BbcodeEnabled = true,
                FitContent = true,
                ScrollActive = false,
                AutowrapMode = TextServer.AutowrapMode.Off,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
                Text = FormatRecipeBbcode(recipe, radio, isSelectedMod)
            };
            nameRtl.AddThemeFontSizeOverride("normal_font_size", 13);
            nameRtl.AddThemeFontSizeOverride("bold_font_size", 13);
            h.AddChild(nameRtl);

            string statusRight = canCraft
                ? $"{recipe.MaterialCost}x {CraftingService.GetMaterialShortName(recipe.MaterialId)} • {recipe.GoldCost}g"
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

    private void RefreshSmithingDiagrams(CharacterSaveData character)
    {
        foreach (Node child in _diagramsList.GetChildren())
        {
            child.QueueFree();
        }

        IReadOnlyList<SmithingDiagramDefinition> diagrams = CraftingService.GetAllDiagrams();
        if (_selectedDiagramIndex < 0 || _selectedDiagramIndex >= diagrams.Count)
        {
            _selectedDiagramIndex = 0;
        }

        SmithingDiagramDefinition selected = diagrams[_selectedDiagramIndex];
        bool isUnlocked = CraftingService.IsDiagramUnlocked(character, selected);
        bool canForge = CraftingService.CanForgeDiagram(character, selected, out string forgeReason);

        _diagramDetailCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(
                UiThemeHelper.CardBg,
                isUnlocked ? UiThemeHelper.GetRarityBorderColor(selected.Rarity) : UiThemeHelper.IronBorder,
                2, 4, 12, 10));

        var previewDiagramItem = new ItemData
        {
            TemplateId = selected.DiagramId,
            DisplayName = selected.GetDisplayNameForClass(character.ClassType),
            Rarity = selected.Rarity,
            Slot = selected.Slot
        };
        _diagramShowcase.SetItem(isUnlocked ? previewDiagramItem : null, selected.Slot);

        _diagramDetailText.Text = BuildDiagramDetailBbcode(character, selected, isUnlocked);
        _forgeDiagramButton.Disabled = !canForge;
        _forgeDiagramButton.Text = !isUnlocked
            ? "Diagram\nLocked"
            : canForge
                ? $"★ Forge Item\n({selected.GoldCost} Gold)"
                : "Missing\nMaterials";
        UiThemeHelper.ApplyButtonTheme(_forgeDiagramButton, isPrimary: canForge, fontSize: 13);

        if (!string.IsNullOrWhiteSpace(_recentActionMessage) && _activeRightMode == ForgeRightMode.SmithingDiagrams)
        {
            _diagramStatusLabel.Text = _recentActionMessage!;
            _diagramStatusLabel.AddThemeColorOverride("font_color", _recentActionColor);
        }
        else
        {
            _diagramStatusLabel.Text = canForge ? "✓ All components ready — forging leaves the 1/1 Temper slot open for further customization!" : forgeReason;
            _diagramStatusLabel.AddThemeColorOverride("font_color", canForge ? UiThemeHelper.SuccessGreen : UiThemeHelper.PaleGoldText);
        }

        for (int i = 0; i < diagrams.Count; i++)
        {
            int capturedIdx = i;
            SmithingDiagramDefinition diag = diagrams[i];
            bool unlocked = CraftingService.IsDiagramUnlocked(character, diag);
            bool craftable = CraftingService.CanForgeDiagram(character, diag, out _);
            bool isCurrent = i == _selectedDiagramIndex;

            var btn = new Button
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 54f)
            };
            Color border = !unlocked
                ? new Color(0.28f, 0.29f, 0.32f)
                : isCurrent
                    ? UiThemeHelper.GoldAccent
                    : UiThemeHelper.GetRarityBorderColor(diag.Rarity);
            UiThemeHelper.ApplyCardButtonTheme(btn, border, isSelected: isCurrent, paddingH: 8, paddingV: 5);
            btn.Pressed += () =>
            {
                _selectedDiagramIndex = capturedIdx;
                _recentActionMessage = null;
                Refresh();
            };

            var m = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            m.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            m.AddThemeConstantOverride("margin_left", 4);
            m.AddThemeConstantOverride("margin_right", 8);
            m.AddThemeConstantOverride("margin_top", 3);
            m.AddThemeConstantOverride("margin_bottom", 3);
            btn.AddChild(m);

            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 8);
            m.AddChild(row);

            var icon = new ItemSlotIconControl
            {
                CustomMinimumSize = new Vector2(48f, 48f),
                SizeFlagsVertical = SizeFlags.ExpandFill
            };
            var diagItemPreview = unlocked
                ? new ItemData
                {
                    TemplateId = diag.DiagramId,
                    DisplayName = diag.GetDisplayNameForClass(character.ClassType),
                    Rarity = diag.Rarity,
                    Slot = diag.Slot
                }
                : null;
            icon.Configure(diagItemPreview, diag.Slot);
            row.AddChild(icon);

            var textCol = new VBoxContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            textCol.AddThemeConstantOverride("separation", 1);
            row.AddChild(textCol);

            string lockPrefix = unlocked ? (craftable ? "✓ " : "❖ ") : "[Locked] ";
            string titleStr = $"{lockPrefix}{diag.GetDisplayNameForClass(character.ClassType)}";
            Color titleCol = unlocked ? UiThemeHelper.GetRarityColor(diag.Rarity) : UiThemeHelper.MutedText;
            Label tLbl = UiThemeHelper.CreateStyledLabel(titleStr, titleCol, 13, wrap: true);
            tLbl.MouseFilter = MouseFilterEnum.Ignore;
            textCol.AddChild(tLbl);

            string subStr = unlocked
                ? $"Main: {diag.MainMaterialAmount}x {CraftingService.GetMaterialShortName(diag.MainMaterialId)}  •  {UiThemeHelper.FormatSlotName(diag.Slot)} (Min Lv {diag.MinimumLevel})  •  {diag.GoldCost}g"
                : $"Unlock via {diag.SourceDescription}";
            Label sLbl = UiThemeHelper.CreateStyledLabel(
                subStr,
                craftable ? UiThemeHelper.SuccessGreen : UiThemeHelper.MutedText,
                11,
                wrap: true);
            sLbl.MouseFilter = MouseFilterEnum.Ignore;
            textCol.AddChild(sLbl);

            _diagramsList.AddChild(btn);
        }
    }

    private static string BuildDiagramDetailBbcode(
        CharacterSaveData character,
        SmithingDiagramDefinition diag,
        bool isUnlocked)
    {
        var sb = new StringBuilder();
        string hex = UiThemeHelper.GetRarityHex(diag.Rarity);
        string itemName = UiThemeHelper.EscapeBbcode(diag.GetDisplayNameForClass(character.ClassType));
        int craftLevel = Math.Clamp(Math.Max(character.Level, diag.MinimumLevel), 1, 20);

        sb.AppendLine($"[font_size=17][b][color=#{hex}]{itemName}[/color][/b][/font_size]   [color=#d8b455](Forges at Lv {craftLevel})[/color]");
        sb.AppendLine($"[color=#{hex}]{diag.Rarity} {UiThemeHelper.FormatSlotName(diag.Slot)}[/color]   •   [color=#b9b4a6]Wt {ItemData.GetSlotWeightKg(diag.Slot):0.0} kg[/color]   •   [color=#96948c]{UiThemeHelper.EscapeBbcode(diag.SourceDescription)}[/color]");

        int ownedMain = character.CraftingMaterials.GetValueOrDefault(diag.MainMaterialId, 0);
        string mainHex = ownedMain >= diag.MainMaterialAmount ? "5ee27a" : "ff6b6b";
        sb.AppendLine($"[b][color=#f0dcad]1. Main Component:[/color][/b] [color=#{mainHex}]{diag.MainMaterialAmount}x {UiThemeHelper.EscapeBbcode(CraftingService.GetMaterialDisplayName(diag.MainMaterialId))} (Owned: {ownedMain})[/color]");

        var secParts = new List<string>();
        foreach ((string secId, int secAmt) in diag.SecondaryMaterials)
        {
            int ownedSec = character.CraftingMaterials.GetValueOrDefault(secId, 0);
            string secHex = ownedSec >= secAmt ? "c9f7d5" : "ff8080";
            secParts.Add($"[color=#{secHex}]{secAmt}x {UiThemeHelper.EscapeBbcode(CraftingService.GetMaterialShortName(secId))} ({ownedSec})[/color]");
        }
        sb.AppendLine($"[b][color=#f0dcad]2. Supporting & Gems:[/color][/b] {string.Join("  •  ", secParts)}  •  [color=#ffd257]{diag.GoldCost} Gold[/color]");

        string primaryStat = character.ClassType == CharacterClassType.Warrior ? "strength" : "intelligence";
        var statPreviews = new List<string>();
        foreach ((string rawStat, float baseVal, float growth) in diag.SignatureAffixes)
        {
            string statId = rawStat == "primary_stat" ? primaryStat : rawStat;
            float val = baseVal + ((craftLevel - 1) * growth);
            statPreviews.Add(UiThemeHelper.EscapeBbcode(LootGenerator.FormatStatLabel(statId, val)));
        }
        sb.AppendLine($"[b][color=#61dbf5]Signature Forged Stats:[/color][/b] [color=#c5d4ec]{string.Join("  •  ", statPreviews)}[/color]");

        if (!isUnlocked)
        {
            sb.Append($"[color=#ff8a7a][b][Locked] Locked Diagram:[/b] Complete {UiThemeHelper.EscapeBbcode(diag.SourceDescription)} to learn this recipe![/color]");
        }
        else
        {
            sb.Append($"[i][color=#e5c46b]\"{UiThemeHelper.EscapeBbcode(diag.LoreText)}\"[/color][/i]");
        }

        return sb.ToString();
    }

    private void OnForgeDiagramPressed()
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is null || character is null)
        {
            return;
        }

        IReadOnlyList<SmithingDiagramDefinition> diagrams = CraftingService.GetAllDiagrams();
        if (_selectedDiagramIndex < 0 || _selectedDiagramIndex >= diagrams.Count)
        {
            return;
        }

        SmithingDiagramDefinition diagram = diagrams[_selectedDiagramIndex];
        bool ok = CraftingService.TryForgeDiagram(character, diagram, out ItemData? forged, out string msg);
        _recentActionMessage = msg;
        _recentActionColor = ok ? UiThemeHelper.SuccessGreen : UiThemeHelper.DangerRed;

        if (ok && forged is not null)
        {
            session.DeliverItemToBagOrStash(forged, out bool sentToStash);
            if (!sentToStash)
            {
                _selectedItemId = forged.InstanceId;
            }
            NordicAudioService.Play(NordicSfxKind.ForgeAnvilClang);
            session.SaveActiveCharacter();
            session.PostNotification(msg);
            GearModified?.Invoke();
        }

        Refresh();
    }

    private static string FormatRecipeBbcode(CraftingRecipeOption recipe, string radio, bool isSelected)
    {
        // Split craft title from parenthesized roll if present so Craft Name is Bold White/Gold and Stat is Vibrant Colored!
        string craftTitle = recipe.DisplayLabel;
        int parenIdx = craftTitle.IndexOf('(');
        if (parenIdx > 0)
        {
            craftTitle = craftTitle[..parenIdx].Trim();
        }

        bool isPct = recipe.StatId is "cold_resist"
            or "lightning_resist"
            or "crit_chance"
            or "crit_damage"
            or "move_speed"
            or "core_skill_damage";

        string rangeNums = isPct
            ? $"+{recipe.MinRoll * 100f:0.#}% to +{recipe.MaxRoll * 100f:0.#}%"
            : $"+{recipe.MinRoll:0.##} to +{recipe.MaxRoll:0.##}";

        (string statLabel, string statHex) = recipe.StatId switch
        {
            "attack_power" => ("Attack Power", "ffd257"),
            "crit_chance" => ("Crit Chance", "ffd257"),
            "crit_damage" => ("Crit Damage", "ffd257"),
            "core_skill_damage" => ("Core Skill Damage", "ffad5c"),
            "max_health" => ("Maximum Life", "ff7878"),
            "armor" => ("Armor", "d6e2f5"),
            "strength" => ("Strength (Voima)", "5ee27a"),
            "dexterity" => ("Dexterity (Ketteryys)", "5ee27a"),
            "move_speed" => ("Move Speed", "5ee27a"),
            "intelligence" => ("Intelligence (Viisaus)", "5ce8ff"),
            "willpower" => ("Willpower (Sisu)", "5ce8ff"),
            "cold_resist" => ("Cold Resist", "66ecff"),
            "lightning_resist" => ("Lightning Resist", "c79eff"),
            _ => (recipe.StatId, "5ee27a")
        };

        string radioHex = isSelected ? "5ce8ff" : "9a968c";
        string nameHex = isSelected ? "ffffff" : "f2e4c4";
        return $"[color=#{radioHex}]{radio}[/color]  [color=#8c8a82][lb]T{recipe.Tier}[rb][/color]  " +
               $"[b][color=#{nameHex}]{UiThemeHelper.EscapeBbcode(craftTitle)}[/color][/b]   " +
               $"[color=#787670]→[/color]   [b][color=#{statHex}]{rangeNums} {statLabel}[/color][/b]";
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
            _recentActionMessage = $"No untempered {label} pack items to dismantle.";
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
                parts.Add($"+{kvp.Value} {CraftingService.GetMaterialShortName(kvp.Key)}");
            }
        }

        string msg = $"Dismantled {count} {label} item(s): {string.Join(", ", parts)}.";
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
                parts.Add($"+{kvp.Value} {CraftingService.GetMaterialShortName(kvp.Key)}");
            }
        }

        string gainedText = parts.Count > 0 ? string.Join(", ", parts) : "no materials";
        string msg = $"Dismantled {itemName}: {gainedText}.";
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

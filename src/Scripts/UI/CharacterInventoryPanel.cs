using System;
using System.Collections.Generic;
using System.Linq;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Diablo IV / Mobalytics inspired Character Equipment, Computed Stats, Inventory Bag (with category filter,
/// Item Power sorting, and vector gear icons), and Side-by-Side Equipped Comparison panel toggled via <c>[C]</c>.
/// </summary>
public partial class CharacterInventoryPanel : Control
{
    private enum BagCategoryFilter
    {
        All = 0,
        Weapons = 1,
        Armor = 2,
        Jewelry = 3
    }

    private enum BagSortMode
    {
        ItemPowerDesc = 0,
        RarityDesc = 1,
        SlotGroup = 2,
        LevelDesc = 3
    }

    private static readonly EquipmentSlot[] LeftColumnSlots =
    {
        EquipmentSlot.Helm,
        EquipmentSlot.Chest,
        EquipmentSlot.Gloves,
        EquipmentSlot.Pants,
        EquipmentSlot.Boots
    };

    private static readonly EquipmentSlot[] RightColumnSlots =
    {
        EquipmentSlot.Amulet,
        EquipmentSlot.Ring1,
        EquipmentSlot.Ring2,
        EquipmentSlot.Relic,
        EquipmentSlot.OffHand
    };

    private static readonly Vector2 SingleInspectArtSize = new(204f, 168f);
    private static readonly Vector2 CompareInspectArtSize = new(176f, 156f);

    public event Action? CloseRequested;
    public event Action<Guid?>? OpenForgeRequested;
    public event Action<Guid?>? OpenStashRequested;

    private Label _headerTitleLabel = null!;
    private Label _headerGoldLabel = null!;
    private FramedArtBannerControl _heroPortraitBackdrop = null!;
    private Label _heroBadgeLabel = null!;

    private readonly Dictionary<EquipmentSlot, Button> _slotButtons = new();
    private readonly Dictionary<BagCategoryFilter, Button> _filterButtons = new();
    private readonly Dictionary<BagSortMode, Button> _sortButtons = new();

    private GridContainer _statsGrid = null!;
    private PanelContainer _statHoverCard = null!;
    private RichTextLabel _statHoverText = null!;
    private Label _inventoryCountLabel = null!;
    private GridContainer _inventoryGrid = null!;
    private Label _emptyBagLabel = null!;

    private PanelContainer _inspectionPanel = null!;
    private ItemArtworkShowcaseControl _inspectionShowcase = null!;
    private RichTextLabel _inspectionText = null!;
    private PanelContainer _comparePanel = null!;
    private ItemArtworkShowcaseControl _compareShowcase = null!;
    private Button _switchRingCompareButton = null!;
    private RichTextLabel _compareText = null!;
    private Label _actionHintLabel = null!;
    private Button _equipUnequipButton = null!;
    private Button _equipRing2Button = null!;
    private Button _dropItemButton = null!;
    private Button _sendToStashButton = null!;
    private Button _sendToForgeButton = null!;

    private BagCategoryFilter _activeFilter = BagCategoryFilter.All;
    private BagSortMode _activeSort = BagSortMode.ItemPowerDesc;
    private EquipmentSlot _ringCompareSlot = EquipmentSlot.Ring1;
    private Guid? _selectedItemId;
    private EquipmentSlot? _selectedEquippedSlot;

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        BuildLayout();
        VisibilityChanged += () =>
        {
            if (!Visible && _statHoverCard is not null)
            {
                _statHoverCard.Visible = false;
            }
        };
        SubscribeEvents();
        Refresh();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        UnsubscribeEvents();
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible)
        {
            return;
        }

        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Tab } &&
            _switchRingCompareButton is not null &&
            _switchRingCompareButton.Visible)
        {
            ToggleRingCompareSlot();
            GetViewport()?.SetInputAsHandled();
        }
    }

    /// <summary>
    /// Rebuilds equipment slots, stats readout, filtered/sorted bag grid, and side-by-side item comparison.
    /// </summary>
    public void Refresh()
    {
        if (_statsGrid is null || !Visible)
        {
            return;
        }

        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        if (character is null)
        {
            _headerTitleLabel.Text = "CHARACTER & INVENTORY";
            _headerGoldLabel.Text = "0 Gold";
            _inspectionText.Text = "[color=#96948c]No active character loaded.[/color]";
            _comparePanel.Visible = false;
            _equipUnequipButton.Disabled = true;
            _equipRing2Button.Visible = false;
            _sendToForgeButton.Disabled = true;
            return;
        }

        _headerTitleLabel.Text = $"{character.CharacterName}  —  Level {character.Level} {UiThemeHelper.FormatClassName(character.ClassType)}";
        _headerGoldLabel.Text = $"{character.Gold:N0} Gold";

        ComputedCharacterStats stats = StatCalculator.Recalculate(character);
        bool isWarrior = character.ClassType == CharacterClassType.Warrior;
        if (_heroPortraitBackdrop is not null)
        {
            _heroPortraitBackdrop.ArtResPath = isWarrior ? UiThemeHelper.WarriorPortraitPath : UiThemeHelper.SorcererPortraitPath;
            _heroPortraitBackdrop.FrameColor = isWarrior ? UiThemeHelper.WarriorFuryAmber : UiThemeHelper.SorcererManaCyan;
            _heroPortraitBackdrop.IsHighlighted = true;
            _heroPortraitBackdrop.QueueRedraw();
        }

        string resLabel = isWarrior ? "Fury" : "Mana";
        _heroBadgeLabel.Text =
            $"{character.CharacterName}  •  Lv {character.Level}\n" +
            $"{(isWarrior ? "Soturi Warrior" : "Tietäjä Sorcerer")}\n" +
            $"Atk {stats.AttackPower:0}  •  Arm {stats.Armor:0}\n" +
            $"HP {stats.MaxHealth:0}  •  {resLabel} {stats.MaxResource:0}";

        RefreshFilterAndSortStyles();
        RefreshEquipmentSlots(character);
        RefreshStatsReadout(character, stats);
        RefreshInventoryBag(character);
        RefreshInspectionAndCompare(character);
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
        outerMargin.AddThemeConstantOverride("margin_left", 72);
        outerMargin.AddThemeConstantOverride("margin_right", 72);
        outerMargin.AddThemeConstantOverride("margin_top", 44);
        outerMargin.AddThemeConstantOverride("margin_bottom", 44);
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

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 14);
        rootVBox.AddChild(headerRow);

        _headerTitleLabel = UiThemeHelper.CreateSectionHeader("CHARACTER & INVENTORY", 22);
        _headerTitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(_headerTitleLabel);

        _headerGoldLabel = UiThemeHelper.CreateStyledLabel("0 Gold", UiThemeHelper.GoldAccent, 17);
        headerRow.AddChild(_headerGoldLabel);

        var closeBtn = new Button { Text = "Close [C / Esc]" };
        UiThemeHelper.ApplyButtonTheme(closeBtn, fontSize: 14);
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        headerRow.AddChild(closeBtn);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        var split = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        split.AddThemeConstantOverride("separation", 18);
        rootVBox.AddChild(split);

        split.AddChild(BuildLeftCharacterColumn());
        split.AddChild(BuildRightInventoryColumn());

        // Floating Diablo IV-style Stat Breakdown Hover Popover
        _statHoverCard = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(430f, 0f),
            ZIndex = 60
        };
        _statHoverCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.04f, 0.045f, 0.06f, 0.98f), UiThemeHelper.GoldAccent, 2, 6, 16, 14));
        AddChild(_statHoverCard);

        _statHoverText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            CustomMinimumSize = new Vector2(398f, 0f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _statHoverText.AddThemeFontSizeOverride("normal_font_size", 13);
        _statHoverText.AddThemeFontSizeOverride("bold_font_size", 15);
        _statHoverCard.AddChild(_statHoverText);
    }

    private Control BuildLeftCharacterColumn()
    {
        var leftPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.88f
        };
        leftPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 12));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        leftPanel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("EQUIPMENT & ATTRIBUTES", 16));

        var paperdollRow = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.15f
        };
        paperdollRow.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(paperdollRow);

        var leftCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        leftCol.AddThemeConstantOverride("separation", 7);
        paperdollRow.AddChild(leftCol);

        foreach (EquipmentSlot slot in LeftColumnSlots)
        {
            Button slotBtn = CreateEquipmentSlotButton(slot);
            _slotButtons[slot] = slotBtn;
            leftCol.AddChild(slotBtn);
        }

        var centerCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.78f
        };
        centerCol.AddThemeConstantOverride("separation", 8);
        paperdollRow.AddChild(centerCol);

        var emblemCard = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        emblemCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.GoldAccent, 2, 4, 4, 4));
        centerCol.AddChild(emblemCard);

        _heroPortraitBackdrop = new FramedArtBannerControl
        {
            ArtResPath = UiThemeHelper.WarriorPortraitPath,
            FrameColor = UiThemeHelper.GoldAccent,
            BottomScrimFraction = 0.56f,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        emblemCard.AddChild(_heroPortraitBackdrop);

        var badgeAlign = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        badgeAlign.AddThemeConstantOverride("margin_left", 6);
        badgeAlign.AddThemeConstantOverride("margin_right", 6);
        badgeAlign.AddThemeConstantOverride("margin_bottom", 8);
        emblemCard.AddChild(badgeAlign);

        _heroBadgeLabel = UiThemeHelper.CreateStyledLabel("HERO", UiThemeHelper.PaleGoldText, 12, wrap: true);
        _heroBadgeLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _heroBadgeLabel.VerticalAlignment = VerticalAlignment.Bottom;
        _heroBadgeLabel.SizeFlagsVertical = SizeFlags.ExpandFill;
        badgeAlign.AddChild(_heroBadgeLabel);

        Button mainHandBtn = CreateMainHandCenterpieceButton();
        _slotButtons[EquipmentSlot.MainHand] = mainHandBtn;
        centerCol.AddChild(mainHandBtn);

        var rightCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 7);
        paperdollRow.AddChild(rightCol);

        foreach (EquipmentSlot slot in RightColumnSlots)
        {
            Button slotBtn = CreateEquipmentSlotButton(slot);
            _slotButtons[slot] = slotBtn;
            rightCol.AddChild(slotBtn);
        }

        vbox.AddChild(UiThemeHelper.CreateDivider());
        var statsHdrRow = new HBoxContainer();
        vbox.AddChild(statsHdrRow);
        Label statsHdr = UiThemeHelper.CreateSectionHeader("CHARACTER STATS", 16);
        statsHdr.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        statsHdrRow.AddChild(statsHdr);
        statsHdrRow.AddChild(UiThemeHelper.CreateStyledLabel("Hover any stat for details", UiThemeHelper.MutedText, 11));

        var statsPanel = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.82f
        };
        statsPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 12, 8));
        vbox.AddChild(statsPanel);

        var statsScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        statsPanel.AddChild(statsScroll);

        _statsGrid = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _statsGrid.AddThemeConstantOverride("h_separation", 16);
        _statsGrid.AddThemeConstantOverride("v_separation", 5);
        statsScroll.AddChild(_statsGrid);

        return leftPanel;
    }

    private Button CreateMainHandCenterpieceButton()
    {
        var button = new Button
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 168f)
        };
        UiThemeHelper.ApplyCardButtonTheme(button, UiThemeHelper.GoldAccent, isSelected: false, paddingH: 8, paddingV: 6);
        button.Pressed += () => OnEquippedSlotClicked(EquipmentSlot.MainHand);

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 8);
        margin.AddThemeConstantOverride("margin_right", 8);
        margin.AddThemeConstantOverride("margin_top", 6);
        margin.AddThemeConstantOverride("margin_bottom", 6);
        button.AddChild(margin);

        var col = new VBoxContainer
        {
            Name = "MainHandCol",
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        col.AddThemeConstantOverride("separation", 5);
        margin.AddChild(col);

        Label slotTag = UiThemeHelper.CreateStyledLabel("MAIN HAND", UiThemeHelper.MutedText, 10);
        slotTag.HorizontalAlignment = HorizontalAlignment.Center;
        slotTag.MouseFilter = MouseFilterEnum.Ignore;
        slotTag.Name = "SlotTag";
        col.AddChild(slotTag);

        var centerIconWrap = new MarginContainer
        {
            Name = "CenterWrap",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        centerIconWrap.AddThemeConstantOverride("margin_left", 0);
        centerIconWrap.AddThemeConstantOverride("margin_right", 0);
        centerIconWrap.AddThemeConstantOverride("margin_top", 0);
        centerIconWrap.AddThemeConstantOverride("margin_bottom", 0);
        col.AddChild(centerIconWrap);

        var showcase = new ItemArtworkShowcaseControl
        {
            Name = "MainHandArt",
            CustomMinimumSize = new Vector2(128f, 128f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Frameless = true,
            ShowArchetypeCaption = false
        };
        centerIconWrap.AddChild(showcase);

        Label itemLabel = UiThemeHelper.CreateStyledLabel("Empty", UiThemeHelper.MutedText, 12, wrap: true);
        itemLabel.HorizontalAlignment = HorizontalAlignment.Center;
        itemLabel.MouseFilter = MouseFilterEnum.Ignore;
        itemLabel.Name = "ItemName";
        col.AddChild(itemLabel);

        return button;
    }

    private Button CreateEquipmentSlotButton(EquipmentSlot slot)
    {
        var button = new Button
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 70f)
        };
        UiThemeHelper.ApplyCardButtonTheme(button, UiThemeHelper.IronBorder, isSelected: false, paddingH: 8, paddingV: 5);
        button.Pressed += () => OnEquippedSlotClicked(slot);

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 4);
        margin.AddThemeConstantOverride("margin_right", 7);
        margin.AddThemeConstantOverride("margin_top", 3);
        margin.AddThemeConstantOverride("margin_bottom", 3);
        button.AddChild(margin);

        var row = new HBoxContainer { Name = "Row", MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        margin.AddChild(row);

        var icon = new ItemSlotIconControl
        {
            Name = "SlotIcon",
            CustomMinimumSize = new Vector2(60f, 60f),
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        icon.Configure(slot, null);
        row.AddChild(icon);

        var inner = new VBoxContainer
        {
            Name = "TextBox",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        inner.AddThemeConstantOverride("separation", 2);
        row.AddChild(inner);

        Label slotTag = UiThemeHelper.CreateStyledLabel(UiThemeHelper.FormatSlotName(slot).ToUpperInvariant(), UiThemeHelper.MutedText, 10);
        slotTag.MouseFilter = MouseFilterEnum.Ignore;
        slotTag.Name = "SlotTag";
        inner.AddChild(slotTag);

        Label itemLabel = UiThemeHelper.CreateStyledLabel("Empty", UiThemeHelper.MutedText, 12, wrap: true);
        itemLabel.MouseFilter = MouseFilterEnum.Ignore;
        itemLabel.SizeFlagsVertical = SizeFlags.ExpandFill;
        itemLabel.Name = "ItemName";
        inner.AddChild(itemLabel);

        return button;
    }

    private Control BuildRightInventoryColumn()
    {
        var rightPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.18f
        };
        rightPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 12));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        rightPanel.AddChild(vbox);

        var invHeaderRow = new HBoxContainer();
        vbox.AddChild(invHeaderRow);

        Label invTitle = UiThemeHelper.CreateSectionHeader("INVENTORY BAG", 16);
        invTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        invHeaderRow.AddChild(invTitle);

        _inventoryCountLabel = UiThemeHelper.CreateStyledLabel("0 items", UiThemeHelper.MutedText, 13);
        invHeaderRow.AddChild(_inventoryCountLabel);

        // Category Filter + Sort Bar
        var controlsRow = new HBoxContainer();
        controlsRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(controlsRow);

        AddFilterButton(controlsRow, BagCategoryFilter.All, "All");
        AddFilterButton(controlsRow, BagCategoryFilter.Weapons, "Weapons");
        AddFilterButton(controlsRow, BagCategoryFilter.Armor, "Armor");
        AddFilterButton(controlsRow, BagCategoryFilter.Jewelry, "Rings & Relics");

        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        controlsRow.AddChild(spacer);

        Label sortLbl = UiThemeHelper.CreateStyledLabel("Sort:", UiThemeHelper.MutedText, 12);
        controlsRow.AddChild(sortLbl);

        AddSortButton(controlsRow, BagSortMode.ItemPowerDesc, "Power ▼");
        AddSortButton(controlsRow, BagSortMode.RarityDesc, "Rarity ▼");
        AddSortButton(controlsRow, BagSortMode.SlotGroup, "Type");
        AddSortButton(controlsRow, BagSortMode.LevelDesc, "Lv ▼");

        var bagFrame = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.95f
        };
        bagFrame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 10, 8));
        vbox.AddChild(bagFrame);

        var bagVBox = new VBoxContainer();
        bagFrame.AddChild(bagVBox);

        _emptyBagLabel = UiThemeHelper.CreateStyledLabel(
            "No matching items in pack.",
            UiThemeHelper.MutedText,
            13,
            wrap: true);
        bagVBox.AddChild(_emptyBagLabel);

        var bagScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        bagVBox.AddChild(bagScroll);

        _inventoryGrid = new GridContainer
        {
            Columns = 3,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _inventoryGrid.AddThemeConstantOverride("h_separation", 8);
        _inventoryGrid.AddThemeConstantOverride("v_separation", 8);
        bagScroll.AddChild(_inventoryGrid);

        // Side-by-Side Inspection & Equipped Comparison
        vbox.AddChild(UiThemeHelper.CreateSectionHeader("ITEM INSPECTION & COMPARISON", 13));

        var compareSplit = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.92f
        };
        compareSplit.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(compareSplit);

        _inspectionPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.0f
        };
        _inspectionPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 2, 4, 12, 10));
        compareSplit.AddChild(_inspectionPanel);

        var inspectHBox = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        inspectHBox.AddThemeConstantOverride("separation", 14);
        _inspectionPanel.AddChild(inspectHBox);

        _inspectionShowcase = new ItemArtworkShowcaseControl
        {
            CustomMinimumSize = CompareInspectArtSize,
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Frameless = true,
            ShowArchetypeCaption = false,
            Visible = false
        };
        inspectHBox.AddChild(_inspectionShowcase);

        var inspectScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        inspectHBox.AddChild(inspectScroll);

        _inspectionText = CreateBbcodeBox();
        inspectScroll.AddChild(_inspectionText);

        _comparePanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.0f,
            Visible = false
        };
        _comparePanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 12, 10));
        compareSplit.AddChild(_comparePanel);

        var compareVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        compareVBox.AddThemeConstantOverride("separation", 6);
        _comparePanel.AddChild(compareVBox);

        _switchRingCompareButton = new Button
        {
            Text = "⇄ Compare Other Slot (Ring 2) [Tab]",
            Visible = false,
            CustomMinimumSize = new Vector2(0f, 30f)
        };
        UiThemeHelper.ApplyButtonTheme(_switchRingCompareButton, isPrimary: false, fontSize: 12);
        _switchRingCompareButton.Pressed += ToggleRingCompareSlot;
        compareVBox.AddChild(_switchRingCompareButton);

        var compareContentHBox = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        compareContentHBox.AddThemeConstantOverride("separation", 14);
        compareVBox.AddChild(compareContentHBox);

        _compareShowcase = new ItemArtworkShowcaseControl
        {
            CustomMinimumSize = CompareInspectArtSize,
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Frameless = true,
            ShowArchetypeCaption = false,
            Visible = false
        };
        compareContentHBox.AddChild(_compareShowcase);

        var compareScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        compareContentHBox.AddChild(compareScroll);

        _compareText = CreateBbcodeBox();
        compareScroll.AddChild(_compareText);

        _actionHintLabel = UiThemeHelper.CreateStyledLabel(string.Empty, UiThemeHelper.DangerRed, 12, wrap: true);
        _actionHintLabel.Visible = false;
        vbox.AddChild(_actionHintLabel);

        var actionRow = new HBoxContainer();
        actionRow.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(actionRow);

        _equipUnequipButton = new Button
        {
            Text = "Equip",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Disabled = true
        };
        UiThemeHelper.ApplyButtonTheme(_equipUnequipButton, isPrimary: true, fontSize: 15);
        _equipUnequipButton.Pressed += () => OnEquipOrUnequipPressed(null);
        actionRow.AddChild(_equipUnequipButton);

        _equipRing2Button = new Button
        {
            Text = "Equip to Ring 2",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Visible = false
        };
        UiThemeHelper.ApplyButtonTheme(_equipRing2Button, isPrimary: false, fontSize: 14);
        _equipRing2Button.Pressed += () => OnEquipOrUnequipPressed(EquipmentSlot.Ring2);
        actionRow.AddChild(_equipRing2Button);

        _dropItemButton = new Button
        {
            Text = "Drop",
            Disabled = true,
            TooltipText = "Drop the selected bag item onto the ground beside your hero (clears bag space cleanly)."
        };
        UiThemeHelper.ApplyButtonTheme(_dropItemButton, fontSize: 13);
        _dropItemButton.Pressed += OnDropSelectedItemPressed;
        actionRow.AddChild(_dropItemButton);

        _sendToStashButton = new Button
        {
            Text = "❖ Town Stash [B]",
            Disabled = true
        };
        UiThemeHelper.ApplyButtonTheme(_sendToStashButton, fontSize: 13);
        _sendToStashButton.Pressed += OnSendToStashPressed;
        actionRow.AddChild(_sendToStashButton);

        _sendToForgeButton = new Button
        {
            Text = "Forge Mod →",
            Disabled = true
        };
        UiThemeHelper.ApplyButtonTheme(_sendToForgeButton, fontSize: 14);
        _sendToForgeButton.Pressed += OnSendToForgePressed;
        actionRow.AddChild(_sendToForgeButton);

        return rightPanel;
    }

    private static RichTextLabel CreateBbcodeBox()
    {
        var rtl = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false
        };
        rtl.AddThemeFontSizeOverride("normal_font_size", 11);
        rtl.AddThemeFontSizeOverride("bold_font_size", 12);
        rtl.AddThemeFontSizeOverride("italics_font_size", 11);
        return rtl;
    }

    private void AddFilterButton(HBoxContainer parent, BagCategoryFilter filter, string label)
    {
        var btn = new Button { Text = label };
        UiThemeHelper.ApplyButtonTheme(btn, fontSize: 12);
        btn.Pressed += () =>
        {
            _activeFilter = filter;
            Refresh();
        };
        _filterButtons[filter] = btn;
        parent.AddChild(btn);
    }

    private void AddSortButton(HBoxContainer parent, BagSortMode mode, string label)
    {
        var btn = new Button { Text = label };
        UiThemeHelper.ApplyButtonTheme(btn, fontSize: 12);
        btn.Pressed += () =>
        {
            _activeSort = mode;
            Refresh();
        };
        _sortButtons[mode] = btn;
        parent.AddChild(btn);
    }

    private void RefreshFilterAndSortStyles()
    {
        foreach (var kvp in _filterButtons)
        {
            UiThemeHelper.ApplyButtonTheme(kvp.Value, isPrimary: kvp.Key == _activeFilter, fontSize: 12);
        }

        foreach (var kvp in _sortButtons)
        {
            UiThemeHelper.ApplyButtonTheme(kvp.Value, isPrimary: kvp.Key == _activeSort, fontSize: 12);
        }
    }

    private void RefreshEquipmentSlots(CharacterSaveData character)
    {
        foreach (KeyValuePair<EquipmentSlot, Button> kvp in _slotButtons)
        {
            EquipmentSlot slot = kvp.Key;
            Button btn = kvp.Value;

            bool isSelected = _selectedEquippedSlot == slot;
            if (character.EquippedItems.TryGetValue(slot, out ItemData? item) && item is not null)
            {
                Color rarityBorder = UiThemeHelper.GetRarityBorderColor(item.Rarity);
                Color rarityColor = UiThemeHelper.GetRarityColor(item.Rarity);
                UiThemeHelper.ApplyCardButtonTheme(btn, rarityBorder, isSelected: isSelected, paddingH: 7, paddingV: 5);
                string upgBadge = item.UpgradeRank > 0 ? $" [+{item.UpgradeRank}]" : "";
                string temperIcon = item.IsTempered ? " ★" : "";
                UpdateSlotButtonContent(
                    btn,
                    slot,
                    item,
                    $"{UiThemeHelper.FormatSlotName(slot).ToUpperInvariant()}  •  iPwr {item.EffectiveItemPower}{temperIcon}",
                    $"{item.DisplayName}{upgBadge}",
                    rarityColor);
            }
            else
            {
                UiThemeHelper.ApplyCardButtonTheme(btn, UiThemeHelper.IronBorder, isSelected: isSelected, paddingH: 7, paddingV: 5);
                UpdateSlotButtonContent(
                    btn,
                    slot,
                    null,
                    UiThemeHelper.FormatSlotName(slot).ToUpperInvariant(),
                    "Empty",
                    UiThemeHelper.MutedText);
            }
        }
    }

    private static void UpdateSlotButtonContent(
        Button button,
        EquipmentSlot slot,
        ItemData? item,
        string tagText,
        string nameText,
        Color nameColor)
    {
        if (button.GetChildCount() == 0 || button.GetChild(0) is not MarginContainer margin)
        {
            return;
        }

        if (margin.GetNodeOrNull<VBoxContainer>("MainHandCol") is { } mhCol)
        {
            if (mhCol.GetNodeOrNull<Label>("SlotTag") is { } mhTag)
            {
                mhTag.Text = tagText;
            }
            if (mhCol.GetNodeOrNull<Control>("CenterWrap")?.GetNodeOrNull<ItemArtworkShowcaseControl>("MainHandArt") is { } mhArt)
            {
                mhArt.SetItem(item, EquipmentSlot.MainHand);
            }
            if (mhCol.GetNodeOrNull<Label>("ItemName") is { } mhName)
            {
                mhName.Text = nameText;
                mhName.AddThemeColorOverride("font_color", nameColor);
            }
            return;
        }

        if (margin.GetNodeOrNull<HBoxContainer>("Row") is not { } row)
        {
            return;
        }

        if (row.GetNodeOrNull<ItemSlotIconControl>("SlotIcon") is { } icon)
        {
            icon.Configure(item, slot);
        }

        if (row.GetNodeOrNull<VBoxContainer>("TextBox") is { } textBox)
        {
            if (textBox.GetNodeOrNull<Label>("SlotTag") is { } tagLabel)
            {
                tagLabel.Text = tagText;
            }
            if (textBox.GetNodeOrNull<Label>("ItemName") is { } itemLabel)
            {
                itemLabel.Text = nameText;
                itemLabel.AddThemeColorOverride("font_color", nameColor);
            }
        }
    }

    private void RefreshStatsReadout(CharacterSaveData character, ComputedCharacterStats stats)
    {
        if (_statHoverCard is not null)
        {
            _statHoverCard.Visible = false;
        }

        foreach (Node child in _statsGrid.GetChildren())
        {
            child.QueueFree();
        }

        bool isWarrior = character.ClassType == CharacterClassType.Warrior;
        string resourceName = isWarrior ? "Max Fury" : "Max Mana";
        string regenName = isWarrior ? "Fury Regen / s" : "Mana Regen / s";
        Color resColor = isWarrior ? UiThemeHelper.WarriorFuryAmber : UiThemeHelper.SorcererManaCyan;

        AddStatRow(character, stats, StatInspectKind.AttackPower, "Attack Power", $"{stats.AttackPower:0.#}", UiThemeHelper.PaleGoldText);
        AddStatRow(character, stats, StatInspectKind.Armor, "Armor", $"{stats.Armor:0.#}", UiThemeHelper.ParchmentText);
        AddStatRow(character, stats, StatInspectKind.MaxHealth, "Max Health", $"{stats.MaxHealth:0}", UiThemeHelper.CrimsonHealthBright);
        AddStatRow(character, stats, StatInspectKind.MaxResource, resourceName, $"{stats.MaxResource:0}", resColor);
        AddStatRow(character, stats, StatInspectKind.HealthRegen, "Health Regen / s", $"+{stats.HealthRegenPerSec:0.0}/s", UiThemeHelper.SuccessGreen);
        AddStatRow(character, stats, StatInspectKind.ResourceRegen, regenName, isWarrior ? "Active" : $"+{stats.ResourceRegenPerSec:0.0}/s", resColor);
        AddStatRow(character, stats, StatInspectKind.Strength, "Strength (Voima)", $"{stats.Strength:0}", UiThemeHelper.ParchmentText);
        AddStatRow(character, stats, StatInspectKind.Intelligence, "Intelligence (Viisaus)", $"{stats.Intelligence:0}", UiThemeHelper.ParchmentText);
        AddStatRow(character, stats, StatInspectKind.Willpower, "Willpower (Sisu)", $"{stats.Willpower:0}", UiThemeHelper.ParchmentText);
        AddStatRow(character, stats, StatInspectKind.Dexterity, "Dexterity (Ketteryys)", $"{stats.Dexterity:0}", UiThemeHelper.ParchmentText);
        AddStatRow(character, stats, StatInspectKind.CritChance, "Crit Chance", $"{stats.CritChance * 100f:0.0}%", UiThemeHelper.GoldAccent);
        AddStatRow(character, stats, StatInspectKind.CritDamage, "Crit Damage", $"{stats.CritDamageMultiplier * 100f:0}%", UiThemeHelper.GoldAccent);
        AddStatRow(character, stats, StatInspectKind.ColdResist, "Cold Resist (Pakkanen)", $"{stats.ColdResistance * 100f:0.0}%", UiThemeHelper.CraftedCyan);
        AddStatRow(character, stats, StatInspectKind.LightningResist, "Lightning Resist", $"{stats.LightningResistance * 100f:0.0}%", UiThemeHelper.SorcererManaCyan);
        AddStatRow(character, stats, StatInspectKind.CooldownReduction, "Cooldown Reduction", $"{stats.CooldownReduction * 100f:0.0}%", UiThemeHelper.ParchmentText);
        AddStatRow(character, stats, StatInspectKind.MoveSpeed, "Move Speed", $"{stats.MoveSpeedMultiplier * 100f:0}%", UiThemeHelper.ParchmentText);
    }

    private void AddStatRow(
        CharacterSaveData character,
        ComputedCharacterStats stats,
        StatInspectKind kind,
        string labelText,
        string valueText,
        Color valueColor)
    {
        StyleBox idleStyle = UiThemeHelper.CreatePanelStyle(
            new Color(0f, 0f, 0f, 0f),
            new Color(0f, 0f, 0f, 0f),
            1, 3, 6, 3);
        StyleBox hoverStyle = UiThemeHelper.CreatePanelStyle(
            new Color(0.14f, 0.12f, 0.08f, 0.85f),
            UiThemeHelper.GoldAccent,
            1, 3, 6, 3);

        var cell = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Pass
        };
        cell.AddThemeStyleboxOverride("panel", idleStyle);
        _statsGrid.AddChild(cell);

        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        cell.AddChild(row);

        Label nameLbl = UiThemeHelper.CreateStyledLabel(labelText, UiThemeHelper.MutedText, 12);
        nameLbl.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        nameLbl.MouseFilter = MouseFilterEnum.Ignore;
        row.AddChild(nameLbl);

        Label valLbl = UiThemeHelper.CreateStyledLabel(valueText, valueColor, 13);
        valLbl.HorizontalAlignment = HorizontalAlignment.Right;
        valLbl.MouseFilter = MouseFilterEnum.Ignore;
        row.AddChild(valLbl);

        cell.MouseEntered += () =>
        {
            cell.AddThemeStyleboxOverride("panel", hoverStyle);
            nameLbl.AddThemeColorOverride("font_color", UiThemeHelper.PaleGoldText);
            ShowStatHoverBreakdown(character, stats, kind, cell);
        };

        cell.MouseExited += () =>
        {
            cell.AddThemeStyleboxOverride("panel", idleStyle);
            nameLbl.AddThemeColorOverride("font_color", UiThemeHelper.MutedText);
            if (_statHoverCard is not null)
            {
                _statHoverCard.Visible = false;
            }
        };
    }

    private void ShowStatHoverBreakdown(
        CharacterSaveData character,
        ComputedCharacterStats stats,
        StatInspectKind kind,
        Control anchorControl)
    {
        if (_statHoverCard is null || _statHoverText is null)
        {
            return;
        }

        StatBreakdownReport report = StatCalculator.BuildStatBreakdown(character, stats, kind);
        var sb = new System.Text.StringBuilder();

        sb.AppendLine($"[b][color=#f0dcad]{UiThemeHelper.EscapeBbcode(report.Title.ToUpperInvariant())}[/color][/b]   [b][color=#ffd257]{UiThemeHelper.EscapeBbcode(report.TotalValueText)}[/color][/b]");
        sb.AppendLine($"[color=#9e9b92]{UiThemeHelper.EscapeBbcode(report.SummaryDescription)}[/color]");

        if (report.GrantedEffectLines.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("[b][color=#5ee27a]WHAT THIS ADDS TO YOUR CHARACTER:[/color][/b]");
            foreach (string eff in report.GrantedEffectLines)
            {
                sb.AppendLine($"[color=#c9f7d5]• {UiThemeHelper.EscapeBbcode(eff)}[/color]");
            }
        }

        sb.AppendLine();
        sb.AppendLine("[b][color=#d8b455]SOURCES CONTRIBUTING TO VALUE:[/color][/b]");
        if (report.SourceLines.Count == 0)
        {
            sb.AppendLine("[color=#8e8c84]• No active bonuses equipped yet.[/color]");
        }
        else
        {
            foreach (StatSourceLine src in report.SourceLines)
            {
                string hex = src.Rarity.HasValue
                    ? UiThemeHelper.GetRarityHex(src.Rarity.Value)
                    : src.IsSkillNode
                        ? "f0dcad"
                        : "cfcabb";
                sb.AppendLine($"[color=#{hex}]• {UiThemeHelper.EscapeBbcode(src.Label)}:[/color]  [b][color=#ffffff]{UiThemeHelper.EscapeBbcode(src.ValueText)}[/color][/b]");
            }
        }

        _statHoverText.Text = sb.ToString();
        _statHoverCard.ResetSize();
        _statHoverCard.Visible = true;

        // Position neatly to the right of the left character column so it never covers the hovered stat row!
        Rect2 anchorRect = anchorControl.GetGlobalRect();
        Vector2 vpSize = GetViewportRect().Size;
        Vector2 cardSize = _statHoverCard.GetCombinedMinimumSize();
        cardSize.X = MathF.Max(430f, cardSize.X);
        cardSize.Y = MathF.Max(180f, cardSize.Y);

        float targetX = anchorRect.End.X + 18f;
        if (targetX + cardSize.X > vpSize.X - 24f)
        {
            targetX = MathF.Max(24f, anchorRect.Position.X - cardSize.X - 18f);
        }

        float targetY = Mathf.Clamp(anchorRect.Position.Y - 24f, 24f, MathF.Max(24f, vpSize.Y - cardSize.Y - 24f));
        _statHoverCard.GlobalPosition = new Vector2(targetX, targetY);
    }

    private void RefreshInventoryBag(CharacterSaveData character)
    {
        foreach (Node child in _inventoryGrid.GetChildren())
        {
            child.QueueFree();
        }

        List<ItemData> filtered = ApplyFilterAndSort(character.InventoryItems);
        float curWeight = GameSession.Instance?.GetCurrentBagWeightKg(character) ?? 0f;
        float maxWeight = GameSession.Instance?.GetMaxCarryWeightKg(character) ?? GameSession.BaseCarryWeightKg;
        string countPart = _activeFilter == BagCategoryFilter.All
            ? $"{character.InventoryItems.Count}/{GameSession.MaxInventoryCapacity} items"
            : $"{filtered.Count} shown ({character.InventoryItems.Count}/{GameSession.MaxInventoryCapacity})";
        _inventoryCountLabel.Text = $"{countPart}   •   Wt {curWeight:0.0} / {maxWeight:0.0} kg";
        bool nearFull = character.InventoryItems.Count >= GameSession.MaxInventoryCapacity - 2 || curWeight >= maxWeight * 0.88f;
        _inventoryCountLabel.AddThemeColorOverride("font_color", nearFull ? UiThemeHelper.GoldAccent : UiThemeHelper.MutedText);

        _emptyBagLabel.Visible = filtered.Count == 0;
        _emptyBagLabel.Text = character.InventoryItems.Count == 0
            ? "Your pack is empty. Defeat enemies across the Lapland Frontier to claim loot."
            : "No items in your bag match this category filter.";

        foreach (ItemData item in filtered)
        {
            bool isSelected = _selectedEquippedSlot is null && _selectedItemId == item.InstanceId;
            var btn = new Button
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 82f)
            };
            Color borderColor = UiThemeHelper.GetRarityBorderColor(item.Rarity);
            UiThemeHelper.ApplyCardButtonTheme(btn, borderColor, isSelected: isSelected, paddingH: 7, paddingV: 5);
            Guid itemId = item.InstanceId;
            btn.Pressed += () => OnInventoryItemClicked(itemId);

            var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 4);
            margin.AddThemeConstantOverride("margin_right", 7);
            margin.AddThemeConstantOverride("margin_top", 3);
            margin.AddThemeConstantOverride("margin_bottom", 3);
            btn.AddChild(margin);

            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 10);
            margin.AddChild(row);

            var icon = new ItemSlotIconControl
            {
                CustomMinimumSize = new Vector2(68f, 68f),
                SizeFlagsVertical = SizeFlags.ExpandFill
            };
            icon.Configure(item, item.Slot);
            row.AddChild(icon);

            var inner = new VBoxContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            inner.AddThemeConstantOverride("separation", 2);
            row.AddChild(inner);

            string upgTag = item.UpgradeRank > 0 ? $" [+{item.UpgradeRank}]" : "";
            string temperTag = item.IsTempered ? " ★" : "";
            Label nameLbl = UiThemeHelper.CreateStyledLabel(
                $"{item.DisplayName}{upgTag}{temperTag}",
                UiThemeHelper.GetRarityColor(item.Rarity),
                12,
                wrap: true);
            nameLbl.MouseFilter = MouseFilterEnum.Ignore;
            nameLbl.SizeFlagsVertical = SizeFlags.ExpandFill;
            inner.AddChild(nameLbl);

            ItemData? baseline = GetComparisonEquippedItem(character, item);
            bool classAllowed = item.CanBeEquippedBy(character.ClassType);
            int itemEffPwr = item.EffectiveItemPower;
            int pwrDelta = baseline is null ? itemEffPwr : itemEffPwr - baseline.EffectiveItemPower;
            string deltaBadge = !classAllowed
                ? ""
                : pwrDelta > 0
                    ? $" ▲+{pwrDelta}"
                    : pwrDelta < 0
                        ? $" ▼{pwrDelta}"
                        : "";
            string lockTag = !classAllowed
                ? $" ({(item.RequiredClass == CharacterClassType.Warrior ? "Warrior Only" : "Sorcerer Only")})"
                : character.Level >= item.RequiredLevel
                    ? ""
                    : " (Locked)";
            string slotTypeLabel = item.GetItemTypeDisplayName();

            Color subColor = !classAllowed || character.Level < item.RequiredLevel
                ? UiThemeHelper.DangerRed
                : pwrDelta > 0
                    ? new Color(0.42f, 0.88f, 0.52f)
                    : UiThemeHelper.MutedText;

            Label subLbl = UiThemeHelper.CreateStyledLabel(
                $"{slotTypeLabel} • iPwr {itemEffPwr}{deltaBadge} • Lv {item.RequiredLevel}{lockTag}",
                subColor,
                11);
            subLbl.MouseFilter = MouseFilterEnum.Ignore;
            inner.AddChild(subLbl);

            _inventoryGrid.AddChild(btn);
        }
    }

    private List<ItemData> ApplyFilterAndSort(List<ItemData> source)
    {
        IEnumerable<ItemData> query = source.Where(item => _activeFilter switch
        {
            BagCategoryFilter.Weapons => item.Slot is EquipmentSlot.MainHand or EquipmentSlot.OffHand,
            BagCategoryFilter.Armor => item.Slot is EquipmentSlot.Helm or EquipmentSlot.Chest or EquipmentSlot.Gloves or EquipmentSlot.Pants or EquipmentSlot.Boots,
            BagCategoryFilter.Jewelry => item.Slot is EquipmentSlot.Amulet or EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Relic,
            _ => true
        });

        query = _activeSort switch
        {
            BagSortMode.RarityDesc => query
                .OrderByDescending(i => i.Rarity)
                .ThenByDescending(i => i.EffectiveItemPower)
                .ThenBy(i => NormalizeSlotGroupOrder(i.Slot)),
            BagSortMode.SlotGroup => query
                .OrderBy(i => NormalizeSlotGroupOrder(i.Slot))
                .ThenByDescending(i => i.EffectiveItemPower)
                .ThenByDescending(i => i.Rarity),
            BagSortMode.LevelDesc => query
                .OrderByDescending(i => i.RequiredLevel)
                .ThenByDescending(i => i.EffectiveItemPower),
            _ => query
                .OrderByDescending(i => i.EffectiveItemPower)
                .ThenByDescending(i => i.Rarity)
                .ThenBy(i => NormalizeSlotGroupOrder(i.Slot))
        };

        return query.ToList();
    }

    private static int NormalizeSlotGroupOrder(EquipmentSlot slot)
    {
        return slot switch
        {
            EquipmentSlot.MainHand => 0,
            EquipmentSlot.OffHand => 1,
            EquipmentSlot.Helm => 2,
            EquipmentSlot.Chest => 3,
            EquipmentSlot.Gloves => 4,
            EquipmentSlot.Pants => 5,
            EquipmentSlot.Boots => 6,
            EquipmentSlot.Amulet => 7,
            EquipmentSlot.Ring1 or EquipmentSlot.Ring2 => 8,
            EquipmentSlot.Relic => 9,
            _ => 10
        };
    }

    private void ToggleRingCompareSlot()
    {
        _ringCompareSlot = _ringCompareSlot == EquipmentSlot.Ring1
            ? EquipmentSlot.Ring2
            : EquipmentSlot.Ring1;
        Refresh();
    }

    private ItemData? GetComparisonEquippedItem(CharacterSaveData character, ItemData bagItem)
    {
        if (bagItem.Slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2)
        {
            character.EquippedItems.TryGetValue(_ringCompareSlot, out ItemData? comparedRing);
            return comparedRing;
        }

        character.EquippedItems.TryGetValue(bagItem.Slot, out ItemData? equipped);
        return equipped;
    }

    private void RefreshInspectionAndCompare(CharacterSaveData character)
    {
        ItemData? item = ResolveSelectedItem(character, out bool isEquipped);

        bool inTownForForge = GameUiRoot.IsPlayerInTownForForge();
        bool canUseStash = GameUiRoot.IsPlayerAbleToUseStash();
        _sendToStashButton.Text = canUseStash ? "❖ Stash [B]" : "❖ Stash (Town)";
        _sendToStashButton.TooltipText = canUseStash
            ? (ChallengeDungeonService.IsPlayerInsideDungeon
                ? "Open your Victory Personal Strongbox inside the cleared Challenge Rift."
                : "Open Rovakylä Class-Shared Town Storage Strongbox.")
            : "Return to Rovakylä Village (or slay the Challenge Rift Boss) to store gear in your Class Strongbox.";
        _sendToStashButton.Disabled = !canUseStash;

        _sendToForgeButton.Text = inTownForForge ? "Forge Mod →" : "Forge (Town Only)";
        _sendToForgeButton.TooltipText = inTownForForge
            ? "Send this item to Seppä Ilmari's Blacksmith Forge."
            : "Return to Rovakylä Village to salvage or temper gear at the Blacksmith Forge.";

        if (item is null)
        {
            _inspectionShowcase.Visible = false;
            _compareShowcase.Visible = false;
            _inspectionPanel.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 1, 4, 12, 10));
            _inspectionText.Text = "[color=#96948c]Select an equipped slot or an item from your bag to inspect stats and compare against your equipped gear.[/color]";
            _comparePanel.Visible = false;
            _switchRingCompareButton.Visible = false;
            _equipUnequipButton.Text = "Equip";
            _equipUnequipButton.Disabled = true;
            _equipRing2Button.Visible = false;
            _dropItemButton.Disabled = true;
            _sendToForgeButton.Disabled = true;
            _actionHintLabel.Visible = false;
            return;
        }

        ItemData? compareTarget = isEquipped ? null : GetComparisonEquippedItem(character, item);

        // Large fixed square Norse item painting (matching compare showcase size whenever comparing side-by-side)
        _inspectionShowcase.CustomMinimumSize = isEquipped ? SingleInspectArtSize : CompareInspectArtSize;
        _compareShowcase.CustomMinimumSize = CompareInspectArtSize;
        _inspectionShowcase.SetItem(item, item.Slot);
        _inspectionShowcase.Visible = true;

        _inspectionPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.GetRarityBorderColor(item.Rarity), 2, 4, 8, 6));
        EquipmentComparisonDelta? swapDelta = null;
        if (!isEquipped)
        {
            EquipmentSlot targetSlot = item.Slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2
                ? _ringCompareSlot
                : item.Slot;
            swapDelta = StatCalculator.SimulateEquipDelta(character, item, targetSlot);
        }
        _inspectionText.Text = UiThemeHelper.BuildItemRichBbcode(
            item,
            character.Level,
            isEquipped,
            compareTarget,
            comparisonDelta: swapDelta,
            viewerClass: character.ClassType);

        _sendToForgeButton.Disabled = !inTownForForge;

        if (isEquipped)
        {
            _comparePanel.Visible = false;
            _switchRingCompareButton.Visible = false;
            _equipUnequipButton.Text = "Unequip";
            UiThemeHelper.ApplyButtonTheme(_equipUnequipButton, isPrimary: true, fontSize: 15);
            _equipUnequipButton.Disabled = false;
            _equipRing2Button.Visible = false;
            _dropItemButton.Disabled = true;
            _actionHintLabel.Visible = false;
            return;
        }

        _dropItemButton.Disabled = false;

        // Side-by-side comparison card for Bag items!
        _comparePanel.Visible = true;
        bool isRing = item.Slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2;
        _switchRingCompareButton.Visible = isRing;

        if (isRing)
        {
            EquipmentSlot activeSlot = _ringCompareSlot;
            EquipmentSlot otherSlot = activeSlot == EquipmentSlot.Ring1 ? EquipmentSlot.Ring2 : EquipmentSlot.Ring1;
            string activeLabel = activeSlot == EquipmentSlot.Ring1 ? "RING 1 (LEFT FINGER)" : "RING 2 (RIGHT FINGER)";
            string otherShort = otherSlot == EquipmentSlot.Ring1 ? "Ring 1" : "Ring 2";

            _switchRingCompareButton.Text = $"⇄ Compare Other Slot ({otherShort})  [Tab]";

            character.EquippedItems.TryGetValue(activeSlot, out ItemData? activeRing);
            character.EquippedItems.TryGetValue(otherSlot, out ItemData? otherRing);
            _compareShowcase.SetItem(activeRing, activeSlot);
            _compareShowcase.Visible = activeRing is not null;

            Color compareBorder = activeRing is not null
                ? UiThemeHelper.GetRarityBorderColor(activeRing.Rarity)
                : UiThemeHelper.IronBorder;
            _comparePanel.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, compareBorder, 1, 4, 8, 6));

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[font_size=11][b][color=#d8b455]COMPARING AGAINST {activeLabel}[/color][/b][/font_size]");
            if (activeRing is not null)
            {
                sb.AppendLine(UiThemeHelper.BuildItemRichBbcode(activeRing, character.Level, isEquipped: true, viewerClass: character.ClassType));
            }
            else
            {
                sb.AppendLine();
                sb.AppendLine("[color=#5ee27a][b]This finger slot is currently Empty![/b][/color]");
                sb.AppendLine("[color=#96948c]Equipping here adds 100% of this ring's stats.[/color]");
            }

            sb.AppendLine();
            sb.AppendLine("[color=#6e6d68]────────────────────────────────────[/color]");
            AppendCompactRingSummary(sb, $"Other Finger ({otherShort})", otherRing, character.Level);
            _compareText.Text = sb.ToString();
        }
        else if (compareTarget is not null)
        {
            _compareShowcase.SetItem(compareTarget, compareTarget.Slot);
            _compareShowcase.Visible = true;
            _comparePanel.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.GetRarityBorderColor(compareTarget.Rarity), 1, 4, 8, 6));
            _compareText.Text =
                "[b][color=#d8b455]CURRENTLY EQUIPPED IN SLOT[/color][/b]\n" +
                UiThemeHelper.BuildItemRichBbcode(compareTarget, character.Level, isEquipped: true, viewerClass: character.ClassType);
        }
        else
        {
            _compareShowcase.Visible = false;
            _comparePanel.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 12, 10));
            _compareText.Text =
                $"[b][color=#d8b455]CURRENTLY EQUIPPED ({UiThemeHelper.FormatSlotName(item.Slot).ToUpperInvariant()})[/color][/b]\n\n" +
                "[color=#5ee27a][b]Slot is currently Empty![/b][/color]\n" +
                "[color=#96948c]Equipping this item grants 100% of its power with no lost stats.[/color]";
        }

        bool meetsLevel = character.Level >= item.RequiredLevel;
        bool meetsClass = item.CanBeEquippedBy(character.ClassType);
        bool canEquip = meetsLevel && meetsClass;
        if (isRing)
        {
            _equipUnequipButton.Text = "Equip to Ring 1";
            UiThemeHelper.ApplyButtonTheme(_equipUnequipButton, isPrimary: _ringCompareSlot == EquipmentSlot.Ring1, fontSize: 15);
            _equipUnequipButton.Disabled = !canEquip;
            _equipRing2Button.Visible = true;
            _equipRing2Button.Text = "Equip to Ring 2";
            UiThemeHelper.ApplyButtonTheme(_equipRing2Button, isPrimary: _ringCompareSlot == EquipmentSlot.Ring2, fontSize: 15);
            _equipRing2Button.Disabled = !canEquip;
        }
        else
        {
            _equipUnequipButton.Text = "Equip";
            UiThemeHelper.ApplyButtonTheme(_equipUnequipButton, isPrimary: true, fontSize: 15);
            _equipUnequipButton.Disabled = !canEquip;
            _equipRing2Button.Visible = false;
        }

        _actionHintLabel.Visible = !canEquip;
        _actionHintLabel.Text = !meetsClass
            ? $"Only a {(item.RequiredClass == CharacterClassType.Warrior ? "Warrior (Soturi)" : "Sorcerer (Tietäjä)")} can equip a {item.GetItemTypeDisplayName()}."
            : $"Requires Level {item.RequiredLevel} to equip.";
    }

    private static void AppendCompactRingSummary(
        System.Text.StringBuilder sb,
        string slotHeading,
        ItemData? ring,
        int playerLevel)
    {
        sb.AppendLine($"[b][color=#96948c]{slotHeading}:[/color][/b]");
        if (ring is null)
        {
            sb.AppendLine("[color=#5ee27a]• Empty Finger Slot[/color]");
            return;
        }

        string hex = UiThemeHelper.GetRarityHex(ring.Rarity);
        string upgTag = ring.UpgradeRank > 0 ? $" [color=#5ee27a][lb]+{ring.UpgradeRank}[rb][/color]" : "";
        sb.AppendLine($"[b][color=#{hex}]{UiThemeHelper.EscapeBbcode(ring.DisplayName)}[/color][/b]{upgTag}  [color=#d8b455](iPwr {ring.EffectiveItemPower})[/color]");
        sb.AppendLine($"[color=#f0dcad]+{ring.EffectiveBaseStatValue:0.#}% Elemental Resist[/color]");
        if (ring.Affixes is { Count: > 0 })
        {
            foreach (ItemAffix affix in ring.Affixes)
            {
                float effVal = ring.GetEffectiveAffixValue(affix);
                string star = affix.IsCrafted ? "★ " : "";
                string col = affix.IsCrafted ? "5ce8ff" : "c5d4ec";
                sb.AppendLine($"[color=#{col}]• {star}{UiThemeHelper.EscapeBbcode(LootGenerator.FormatStatLabel(affix.StatId, effVal))}[/color]");
            }
        }
    }

    private ItemData? ResolveSelectedItem(CharacterSaveData character, out bool isEquipped)
    {
        if (_selectedEquippedSlot is { } slot && character.EquippedItems.TryGetValue(slot, out ItemData? equipped))
        {
            isEquipped = true;
            return equipped;
        }

        if (_selectedItemId is { } bagId)
        {
            foreach (ItemData inv in character.InventoryItems)
            {
                if (inv.InstanceId == bagId)
                {
                    isEquipped = false;
                    return inv;
                }
            }
        }

        List<ItemData> visibleBag = ApplyFilterAndSort(character.InventoryItems);
        if (visibleBag.Count > 0)
        {
            _selectedEquippedSlot = null;
            _selectedItemId = visibleBag[0].InstanceId;
            isEquipped = false;
            return visibleBag[0];
        }

        if (character.EquippedItems.TryGetValue(EquipmentSlot.MainHand, out ItemData? mainHand))
        {
            _selectedEquippedSlot = EquipmentSlot.MainHand;
            _selectedItemId = mainHand.InstanceId;
            isEquipped = true;
            return mainHand;
        }

        isEquipped = false;
        return null;
    }

    private void OnEquippedSlotClicked(EquipmentSlot slot)
    {
        _selectedEquippedSlot = slot;
        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        if (character is not null && character.EquippedItems.TryGetValue(slot, out ItemData? equipped))
        {
            _selectedItemId = equipped.InstanceId;
        }
        else
        {
            _selectedItemId = null;
        }

        Refresh();
    }

    private void OnInventoryItemClicked(Guid itemId)
    {
        _selectedEquippedSlot = null;
        _selectedItemId = itemId;
        Refresh();
    }

    private void OnEquipOrUnequipPressed(EquipmentSlot? preferredRingSlot)
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is null || character is null)
        {
            return;
        }

        ItemData? selected = ResolveSelectedItem(character, out bool isEquipped);
        if (selected is null)
        {
            return;
        }

        if (isEquipped)
        {
            if (session.TryUnequipSlot(selected.Slot))
            {
                _selectedEquippedSlot = null;
                _selectedItemId = selected.InstanceId;
            }
        }
        else
        {
            EquipmentSlot? ringTarget = selected.Slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2
                ? (preferredRingSlot ?? EquipmentSlot.Ring1)
                : null;

            if (session.TryEquipInventoryItem(selected.InstanceId, out EquipmentSlot actualSlot, ringTarget))
            {
                _selectedEquippedSlot = actualSlot;
                _selectedItemId = selected.InstanceId;
            }
        }

        Refresh();
    }

    private void OnSendToForgePressed()
    {
        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        if (character is null)
        {
            return;
        }

        ItemData? item = ResolveSelectedItem(character, out _);
        OpenForgeRequested?.Invoke(item?.InstanceId);
    }

    private void OnSendToStashPressed()
    {
        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        if (character is null)
        {
            return;
        }

        ItemData? item = ResolveSelectedItem(character, out bool isEquipped);
        OpenStashRequested?.Invoke(isEquipped ? null : item?.InstanceId);
    }

    private void OnDropSelectedItemPressed()
    {
        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        GameSession? session = GameSession.Instance;
        if (character is null || session is null)
        {
            return;
        }

        ItemData? item = ResolveSelectedItem(character, out bool isEquipped);
        if (item is null || isEquipped)
        {
            return;
        }

        if (session.TryDropInventoryItem(item.InstanceId, out _))
        {
            _selectedItemId = null;
            Refresh();
        }
    }

    private void SubscribeEvents()
    {
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted += Refresh;
            session.StatsOrVitalsChanged += Refresh;
            session.InventoryOrEquipmentChanged += Refresh;
        }
    }

    private void UnsubscribeEvents()
    {
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted -= Refresh;
            session.StatsOrVitalsChanged -= Refresh;
            session.InventoryOrEquipmentChanged -= Refresh;
        }
    }
}

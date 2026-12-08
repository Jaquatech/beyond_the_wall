using System;
using System.Collections.Generic;
using System.Linq;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Rovakylä Class-Shared Town Storage Strongbox panel (<c>[B]</c> in town or <c>[E]</c> near the Strongbox).
/// Features 10 Gold-unlockable tabs (<c>24</c> individual 1-item-per-slot compartments per tab),
/// shared across all characters of the same <see cref="CharacterClassType"/>, with the same Category Filtering,
/// Sorting, and Side-by-Side Equipped Comparison as the <c>[C]</c> Character Sheet.
/// </summary>
public partial class TownStashPanel : Control
{
    private enum StashCategoryFilter
    {
        All = 0,
        Weapons = 1,
        Armor = 2,
        Jewelry = 3
    }

    private enum StashSortMode
    {
        SlotOrder = 0,
        ItemPowerDesc = 1,
        RarityDesc = 2,
        SlotGroup = 3,
        LevelDesc = 4
    }

    public event Action? CloseRequested;

    private Label _headerTitleLabel = null!;
    private Label _headerMetaLabel = null!;
    private HBoxContainer _tabButtonsRow = null!;
    private Button _unlockNextTabButton = null!;

    private readonly Dictionary<StashCategoryFilter, Button> _filterButtons = new();
    private readonly Dictionary<StashSortMode, Button> _sortButtons = new();

    private Label _activeTabSummaryLabel = null!;
    private Button _withdrawAllTabButton = null!;
    private GridContainer _stashSlotsGrid = null!;

    private Label _bagSummaryLabel = null!;
    private Button _storeAllBagButton = null!;
    private GridContainer _bagGrid = null!;
    private Label _emptyBagLabel = null!;

    private PanelContainer _inspectPanel = null!;
    private ItemArtworkShowcaseControl _inspectShowcase = null!;
    private RichTextLabel _inspectText = null!;
    private PanelContainer _comparePanel = null!;
    private ItemArtworkShowcaseControl _compareShowcase = null!;
    private RichTextLabel _compareText = null!;
    private Label _statusLabel = null!;
    private Button _transferActionButton = null!;

    private int _activeTabIndex;
    private StashCategoryFilter _activeFilter = StashCategoryFilter.All;
    private StashSortMode _activeSort = StashSortMode.SlotOrder;

    // Selection state: either a Stash slot in _activeTabIndex OR a Backpack item Guid
    private int? _selectedStashSlotIndex;
    private Guid? _selectedBagItemId;
    private string _lastFeedbackText = string.Empty;
    private Color _lastFeedbackColor = UiThemeHelper.PaleGoldText;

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
    /// Preselects a backpack item when opening Town Storage from the Character Sheet.
    /// </summary>
    public void PreselectBagItem(Guid? bagItemId)
    {
        if (bagItemId.HasValue && bagItemId.Value != Guid.Empty)
        {
            _selectedBagItemId = bagItemId.Value;
            _selectedStashSlotIndex = null;
        }
        Refresh();
    }

    /// <summary>
    /// Rebuilds the 10-tab bar, 24-slot strongbox grid, 20-item carry pack list, and item comparison pane.
    /// </summary>
    public void Refresh()
    {
        if (_stashSlotsGrid is null || !Visible)
        {
            return;
        }

        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        TownStashSaveData? stash = session?.ActiveClassStash;

        if (session is null || character is null || stash is null)
        {
            _headerTitleLabel.Text = "ROVAKYLÄ TOWN STORAGE STRONGBOX";
            _headerMetaLabel.Text = "No active hero.";
            return;
        }

        stash.Normalize();
        if (_activeTabIndex < 0 || _activeTabIndex >= stash.UnlockedTabCount)
        {
            _activeTabIndex = 0;
        }

        string classBanner = character.ClassType == CharacterClassType.Warrior
            ? "SOTURI WARRIOR SHARED STRONGBOX"
            : "TIETÄJÄ SORCERER SHARED STRONGBOX";
        float curWeight = session.GetCurrentBagWeightKg(character);
        float maxWeight = session.GetMaxCarryWeightKg(character);

        _headerTitleLabel.Text = $"❖ ROVAKYLÄ TOWN STORAGE  —  {classBanner}";
        _headerMetaLabel.Text =
            $"Gold: {character.Gold:N0}   •   Pack: {character.InventoryItems.Count}/{GameSession.MaxInventoryCapacity}   •   Wt {curWeight:0.0}/{maxWeight:0.0} kg";

        RefreshTabsBar(character, stash);
        RefreshFilterAndSortStyles();
        RefreshStashGrid(character, stash);
        RefreshBackpackColumn(session, character);
        RefreshInspectionColumn(session, character, stash);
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
        outerMargin.AddThemeConstantOverride("margin_left", 56);
        outerMargin.AddThemeConstantOverride("margin_right", 56);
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

        // Title Header Row
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 12);
        rootVBox.AddChild(headerRow);

        _headerTitleLabel = UiThemeHelper.CreateSectionHeader("ROVAKYLÄ TOWN STORAGE STRONGBOX", 20);
        _headerTitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(_headerTitleLabel);

        _headerMetaLabel = UiThemeHelper.CreateStyledLabel("Gold: 0", UiThemeHelper.GoldAccent, 14);
        headerRow.AddChild(_headerMetaLabel);

        var closeBtn = new Button { Text = "Close [B / Esc]" };
        UiThemeHelper.ApplyButtonTheme(closeBtn, fontSize: 13);
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        headerRow.AddChild(closeBtn);

        // Painted Rovakylä Village Banner + Class-Shared Info Strip
        var bannerCard = new PanelContainer { CustomMinimumSize = new Vector2(0f, 68f) };
        bannerCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.GoldAccent, 1, 4, 2, 2));
        rootVBox.AddChild(bannerCard);

        var villageArt = new FramedArtBannerControl
        {
            ArtResPath = "res://Assets/Storyboards/story_rovakyla_village.jpg",
            FrameColor = UiThemeHelper.BronzeBorder,
            BottomScrimFraction = 0.70f,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        bannerCard.AddChild(villageArt);

        var bannerOverlay = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        bannerOverlay.AddThemeConstantOverride("margin_left", 12);
        bannerOverlay.AddThemeConstantOverride("margin_right", 12);
        bannerOverlay.AddThemeConstantOverride("margin_bottom", 6);
        bannerCard.AddChild(bannerOverlay);

        Label sharedHint = UiThemeHelper.CreateStyledLabel(
            "FAST TRANSFER:  Hover any item to inspect & compare   •   Left-Click any Strongbox or Pack item to immediately Withdraw / Store!",
            UiThemeHelper.PaleGoldText,
            12,
            wrap: true);
        sharedHint.VerticalAlignment = VerticalAlignment.Bottom;
        sharedHint.SizeFlagsVertical = SizeFlags.ExpandFill;
        bannerOverlay.AddChild(sharedHint);

        // 10-Tab Bar + Unlock Next Tab Button
        var tabsBarWrapper = new HBoxContainer();
        tabsBarWrapper.AddThemeConstantOverride("separation", 8);
        rootVBox.AddChild(tabsBarWrapper);

        _tabButtonsRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _tabButtonsRow.AddThemeConstantOverride("separation", 4);
        tabsBarWrapper.AddChild(_tabButtonsRow);

        _unlockNextTabButton = new Button
        {
            Text = "+ Unlock Next Tab",
            CustomMinimumSize = new Vector2(215f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(_unlockNextTabButton, isPrimary: true, fontSize: 12);
        _unlockNextTabButton.Pressed += OnUnlockNextTabPressed;
        tabsBarWrapper.AddChild(_unlockNextTabButton);

        // Filter & Sort Bar (Same filtering & sorting as Character Sheet!)
        var filterSortRow = new HBoxContainer();
        filterSortRow.AddThemeConstantOverride("separation", 6);
        rootVBox.AddChild(filterSortRow);

        filterSortRow.AddChild(UiThemeHelper.CreateStyledLabel("Filter:", UiThemeHelper.MutedText, 12));
        AddFilterButton(filterSortRow, StashCategoryFilter.All, "All");
        AddFilterButton(filterSortRow, StashCategoryFilter.Weapons, "Weapons");
        AddFilterButton(filterSortRow, StashCategoryFilter.Armor, "Armor");
        AddFilterButton(filterSortRow, StashCategoryFilter.Jewelry, "Rings & Relics");

        filterSortRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        filterSortRow.AddChild(UiThemeHelper.CreateStyledLabel("Sort:", UiThemeHelper.MutedText, 12));
        AddSortButton(filterSortRow, StashSortMode.SlotOrder, "Slot #");
        AddSortButton(filterSortRow, StashSortMode.ItemPowerDesc, "Power ▼");
        AddSortButton(filterSortRow, StashSortMode.RarityDesc, "Rarity ▼");
        AddSortButton(filterSortRow, StashSortMode.SlotGroup, "Type");
        AddSortButton(filterSortRow, StashSortMode.LevelDesc, "Lv ▼");

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.BronzeBorder, 1.5f));

        // 3-Column Body: Stash Slots (Left) | Hero Carry Pack (Center) | Item Inspection & Actions (Right)
        var split = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        split.AddThemeConstantOverride("separation", 14);
        rootVBox.AddChild(split);

        split.AddChild(BuildLeftStashSlotsColumn());
        split.AddChild(BuildCenterBackpackColumn());
        split.AddChild(BuildRightInspectionColumn());
    }

    private Control BuildLeftStashSlotsColumn()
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

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        panel.AddChild(vbox);

        var tabHdrRow = new HBoxContainer();
        tabHdrRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(tabHdrRow);

        _activeTabSummaryLabel = UiThemeHelper.CreateSectionHeader("STRONGBOX TAB I (0 / 24 SLOTS)", 13);
        _activeTabSummaryLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        tabHdrRow.AddChild(_activeTabSummaryLabel);

        _withdrawAllTabButton = new Button
        {
            Text = "▲ Take All Shown",
            CustomMinimumSize = new Vector2(132f, 28f),
            TooltipText = "Withdraw as many visible items from this tab as your Carry Pack can hold."
        };
        UiThemeHelper.ApplyButtonTheme(_withdrawAllTabButton, fontSize: 11);
        _withdrawAllTabButton.Pressed += OnWithdrawAllShownPressed;
        tabHdrRow.AddChild(_withdrawAllTabButton);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        vbox.AddChild(scroll);

        _stashSlotsGrid = new GridContainer
        {
            Columns = 3,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _stashSlotsGrid.AddThemeConstantOverride("h_separation", 7);
        _stashSlotsGrid.AddThemeConstantOverride("v_separation", 7);
        scroll.AddChild(_stashSlotsGrid);

        return panel;
    }

    private Control BuildCenterBackpackColumn()
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.92f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 12, 10));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        panel.AddChild(vbox);

        var bagHdrRow = new HBoxContainer();
        bagHdrRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(bagHdrRow);

        _bagSummaryLabel = UiThemeHelper.CreateSectionHeader("HERO CARRY PACK (0 / 20)", 13);
        _bagSummaryLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bagHdrRow.AddChild(_bagSummaryLabel);

        _storeAllBagButton = new Button
        {
            Text = "▼ Store All Shown",
            CustomMinimumSize = new Vector2(132f, 28f),
            TooltipText = "Deposit all visible Carry Pack items (matching the active filter) into the Strongbox."
        };
        UiThemeHelper.ApplyButtonTheme(_storeAllBagButton, fontSize: 11);
        _storeAllBagButton.Pressed += OnStoreAllShownPressed;
        bagHdrRow.AddChild(_storeAllBagButton);

        _emptyBagLabel = UiThemeHelper.CreateStyledLabel(
            "Your carry pack is empty.",
            UiThemeHelper.MutedText,
            12,
            wrap: true);
        vbox.AddChild(_emptyBagLabel);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        vbox.AddChild(scroll);

        _bagGrid = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _bagGrid.AddThemeConstantOverride("h_separation", 7);
        _bagGrid.AddThemeConstantOverride("v_separation", 7);
        scroll.AddChild(_bagGrid);

        return panel;
    }

    private Control BuildRightInspectionColumn()
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.96f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.BronzeBorder, 1, 4, 12, 10));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("SELECTED ITEM & EQUIPPED COMPARISON", 14));

        _inspectPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.0f
        };
        _inspectPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 2, 4, 10, 8));
        vbox.AddChild(_inspectPanel);

        var inspectHBox = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        inspectHBox.AddThemeConstantOverride("separation", 12);
        _inspectPanel.AddChild(inspectHBox);

        _inspectShowcase = new ItemArtworkShowcaseControl
        {
            CustomMinimumSize = new Vector2(186f, 152f),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Frameless = true,
            ShowArchetypeCaption = false,
            Visible = false
        };
        inspectHBox.AddChild(_inspectShowcase);

        var inspectScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        inspectHBox.AddChild(inspectScroll);

        _inspectText = CreateRichBox();
        inspectScroll.AddChild(_inspectText);

        _comparePanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.0f,
            Visible = false
        };
        _comparePanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 10, 8));
        vbox.AddChild(_comparePanel);

        var compareHBox = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        compareHBox.AddThemeConstantOverride("separation", 12);
        _comparePanel.AddChild(compareHBox);

        _compareShowcase = new ItemArtworkShowcaseControl
        {
            CustomMinimumSize = new Vector2(186f, 152f),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Frameless = true,
            ShowArchetypeCaption = false,
            Visible = false
        };
        compareHBox.AddChild(_compareShowcase);

        var compareScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        compareHBox.AddChild(compareScroll);

        _compareText = CreateRichBox();
        compareScroll.AddChild(_compareText);

        _statusLabel = UiThemeHelper.CreateStyledLabel(
            "Select a Strongbox slot or Carry Pack item to inspect or transfer.",
            UiThemeHelper.PaleGoldText,
            12,
            wrap: true);
        vbox.AddChild(_statusLabel);

        _transferActionButton = new Button
        {
            Text = "Select an Item",
            CustomMinimumSize = new Vector2(0f, 44f),
            Disabled = true
        };
        UiThemeHelper.ApplyButtonTheme(_transferActionButton, isPrimary: true, fontSize: 15);
        _transferActionButton.Pressed += OnTransferActionPressed;
        vbox.AddChild(_transferActionButton);

        return panel;
    }

    private static RichTextLabel CreateRichBox()
    {
        var rtl = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false
        };
        rtl.AddThemeFontSizeOverride("normal_font_size", 12);
        rtl.AddThemeFontSizeOverride("bold_font_size", 13);
        rtl.AddThemeFontSizeOverride("italics_font_size", 12);
        return rtl;
    }

    private void AddFilterButton(HBoxContainer parent, StashCategoryFilter filter, string text)
    {
        var btn = new Button { Text = text };
        UiThemeHelper.ApplyButtonTheme(btn, fontSize: 12);
        btn.Pressed += () =>
        {
            _activeFilter = filter;
            Refresh();
        };
        _filterButtons[filter] = btn;
        parent.AddChild(btn);
    }

    private void AddSortButton(HBoxContainer parent, StashSortMode mode, string text)
    {
        var btn = new Button { Text = text };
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

    private void RefreshTabsBar(CharacterSaveData character, TownStashSaveData stash)
    {
        foreach (Node child in _tabButtonsRow.GetChildren())
        {
            child.QueueFree();
        }

        for (int t = 0; t < TownStashSaveData.MaxTabCount; t++)
        {
            int capturedTab = t;
            bool unlocked = t < stash.UnlockedTabCount;
            bool isCurrent = t == _activeTabIndex;
            int count = stash.Tabs[t].OccupiedSlots.Count;
            string numeral = TownStashSaveData.GetDefaultTabTitle(t).Replace("Tab ", "");

            var tabBtn = new Button
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 34f),
                Text = unlocked ? $"{numeral} ({count}/{TownStashSaveData.SlotsPerTab})" : $"[×] {numeral}"
            };

            if (unlocked)
            {
                UiThemeHelper.ApplyButtonTheme(tabBtn, isPrimary: isCurrent, fontSize: 12);
                tabBtn.TooltipText = $"{TownStashSaveData.GetDefaultTabTitle(t)}: {count} / {TownStashSaveData.SlotsPerTab} slots used.";
                tabBtn.Pressed += () =>
                {
                    _activeTabIndex = capturedTab;
                    _selectedStashSlotIndex = null;
                    Refresh();
                };
            }
            else
            {
                long cost = TownStashSaveData.GetTabUnlockGoldCost(t);
                UiThemeHelper.ApplyButtonTheme(tabBtn, isPrimary: false, fontSize: 11);
                tabBtn.Modulate = new Color(0.72f, 0.72f, 0.76f, 0.88f);
                tabBtn.TooltipText = t == stash.UnlockedTabCount
                    ? $"Click 'Unlock {TownStashSaveData.GetDefaultTabTitle(t)}' ({cost:N0} Gold) to expand Strongbox!"
                    : $"Unlock earlier tabs first ({TownStashSaveData.GetDefaultTabTitle(t)} costs {cost:N0} Gold).";
                tabBtn.Disabled = t != stash.UnlockedTabCount || character.Gold < cost;
                if (t == stash.UnlockedTabCount)
                {
                    tabBtn.Pressed += OnUnlockNextTabPressed;
                }
            }

            _tabButtonsRow.AddChild(tabBtn);
        }

        if (stash.UnlockedTabCount >= TownStashSaveData.MaxTabCount)
        {
            _unlockNextTabButton.Text = "✓ All 10 Tabs Unlocked";
            _unlockNextTabButton.Disabled = true;
            UiThemeHelper.ApplyButtonTheme(_unlockNextTabButton, isPrimary: false, fontSize: 12);
        }
        else
        {
            int nextIdx = stash.UnlockedTabCount;
            long cost = TownStashSaveData.GetTabUnlockGoldCost(nextIdx);
            bool canAfford = character.Gold >= cost;
            _unlockNextTabButton.Text = $"+ Buy {TownStashSaveData.GetDefaultTabTitle(nextIdx)} ({cost:N0}g)";
            _unlockNextTabButton.Disabled = !canAfford;
            UiThemeHelper.ApplyButtonTheme(_unlockNextTabButton, isPrimary: canAfford, fontSize: 12);
        }
    }

    private void RefreshStashGrid(CharacterSaveData character, TownStashSaveData stash)
    {
        foreach (Node child in _stashSlotsGrid.GetChildren())
        {
            child.QueueFree();
        }

        TownStashTabData tab = stash.Tabs[_activeTabIndex];
        _activeTabSummaryLabel.Text =
            $"{TownStashSaveData.GetDefaultTabTitle(_activeTabIndex).ToUpperInvariant()}  ({tab.OccupiedSlots.Count}/{TownStashSaveData.SlotsPerTab}  •  {stash.GetTotalStoredItemCount()} STORED)";
        if (_withdrawAllTabButton is not null)
        {
            bool hasMatching = tab.OccupiedSlots.Any(e => e.Item is not null && MatchesCategory(e.Item, _activeFilter));
            _withdrawAllTabButton.Disabled = !hasMatching || character.InventoryItems.Count >= GameSession.MaxInventoryCapacity;
        }

        // When showing SlotOrder + All filter, render all 24 physical compartments (occupied or empty) so 1-item-per-slot is tactile!
        if (_activeFilter == StashCategoryFilter.All && _activeSort == StashSortMode.SlotOrder)
        {
            for (int slotIdx = 0; slotIdx < TownStashSaveData.SlotsPerTab; slotIdx++)
            {
                ItemData? item = stash.GetItemAt(_activeTabIndex, slotIdx);
                _stashSlotsGrid.AddChild(CreateStashSlotCell(character, slotIdx, item));
            }
            return;
        }

        // Filtered and/or Sorted view of occupied slots in the active tab
        IEnumerable<TownStashSlotEntry> query = tab.OccupiedSlots
            .Where(e => e.Item is not null && MatchesCategory(e.Item, _activeFilter));

        query = ApplySortToStashEntries(query);
        var entries = query.ToList();

        if (entries.Count == 0)
        {
            _stashSlotsGrid.AddChild(UiThemeHelper.CreateStyledLabel(
                "No items in this tab match the active filter.",
                UiThemeHelper.MutedText,
                12,
                wrap: true));
            return;
        }

        foreach (TownStashSlotEntry entry in entries)
        {
            _stashSlotsGrid.AddChild(CreateStashSlotCell(character, entry.SlotIndex, entry.Item));
        }
    }

    private Control CreateStashSlotCell(CharacterSaveData character, int slotIdx, ItemData? item)
    {
        bool isSelected = _selectedBagItemId is null && _selectedStashSlotIndex == slotIdx;
        var btn = new Button
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 76f)
        };

        if (item is null)
        {
            UiThemeHelper.ApplyCardButtonTheme(btn, new Color(0.24f, 0.25f, 0.28f, 0.75f), isSelected: isSelected, paddingH: 6, paddingV: 4);
            btn.Disabled = true;

            var emptyLbl = UiThemeHelper.CreateStyledLabel($"Slot #{slotIdx + 1}\nEmpty", new Color(0.45f, 0.46f, 0.50f), 11);
            emptyLbl.HorizontalAlignment = HorizontalAlignment.Center;
            emptyLbl.VerticalAlignment = VerticalAlignment.Center;
            emptyLbl.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            emptyLbl.MouseFilter = MouseFilterEnum.Ignore;
            btn.AddChild(emptyLbl);
            return btn;
        }

        UiThemeHelper.ApplyCardButtonTheme(btn, UiThemeHelper.GetRarityBorderColor(item.Rarity), isSelected: isSelected, paddingH: 6, paddingV: 4);
        btn.ButtonMask = MouseButtonMask.Left | MouseButtonMask.Right;
        btn.TooltipText = "Left-Click: Withdraw to Carry Pack  •  Hover / Right-Click: Inspect & Compare";
        int capturedSlot = slotIdx;
        btn.MouseEntered += () =>
        {
            if (_selectedStashSlotIndex != capturedSlot || _selectedBagItemId is not null)
            {
                _selectedStashSlotIndex = capturedSlot;
                _selectedBagItemId = null;
                if (GameSession.Instance is { ActiveCharacter: { } c, ActiveClassStash: { } s } sess)
                {
                    RefreshInspectionColumn(sess, c, s);
                }
            }
        };
        btn.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
            {
                _selectedStashSlotIndex = capturedSlot;
                _selectedBagItemId = null;
                Refresh();
                btn.AcceptEvent();
            }
        };
        btn.Pressed += () =>
        {
            if (GameSession.Instance is not { } sess)
            {
                return;
            }

            if (sess.TryWithdrawStashItemToBag(_activeTabIndex, capturedSlot, out string msg))
            {
                BeyondTheWall.Core.Audio.NordicAudioService.Play(BeyondTheWall.Core.Audio.NordicSfxKind.LootDropPing, 0.55f);
                _selectedStashSlotIndex = null;
                _lastFeedbackText = $"▲ {msg}";
                _lastFeedbackColor = UiThemeHelper.SuccessGreen;
            }
            else
            {
                _selectedStashSlotIndex = capturedSlot;
                _selectedBagItemId = null;
                _lastFeedbackText = msg;
                _lastFeedbackColor = UiThemeHelper.DangerRed;
            }
            Refresh();
        };

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 6);
        margin.AddThemeConstantOverride("margin_right", 6);
        margin.AddThemeConstantOverride("margin_top", 4);
        margin.AddThemeConstantOverride("margin_bottom", 4);
        btn.AddChild(margin);

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 6);
        margin.AddChild(row);

        var icon = new ItemSlotIconControl
        {
            CustomMinimumSize = new Vector2(54f, 54f),
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        icon.Configure(item, item.Slot);
        row.AddChild(icon);

        var textCol = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        textCol.AddThemeConstantOverride("separation", 1);
        row.AddChild(textCol);

        string upgTag = item.UpgradeRank > 0 ? $" [+{item.UpgradeRank}]" : "";
        string temperTag = item.IsTempered ? " ★" : "";
        Label nameLbl = UiThemeHelper.CreateStyledLabel(
            $"{item.DisplayName}{upgTag}{temperTag}",
            UiThemeHelper.GetRarityColor(item.Rarity),
            11,
            wrap: true);
        nameLbl.MouseFilter = MouseFilterEnum.Ignore;
        nameLbl.SizeFlagsVertical = SizeFlags.ExpandFill;
        textCol.AddChild(nameLbl);

        Label subLbl = UiThemeHelper.CreateStyledLabel(
            $"#{slotIdx + 1} • iPwr {item.EffectiveItemPower} • Lv {item.RequiredLevel} • {item.WeightKg:0.0}kg",
            character.Level < item.RequiredLevel ? UiThemeHelper.DangerRed : UiThemeHelper.MutedText,
            10);
        subLbl.MouseFilter = MouseFilterEnum.Ignore;
        textCol.AddChild(subLbl);

        return btn;
    }

    private void RefreshBackpackColumn(GameSession session, CharacterSaveData character)
    {
        foreach (Node child in _bagGrid.GetChildren())
        {
            child.QueueFree();
        }

        float curW = session.GetCurrentBagWeightKg(character);
        float maxW = session.GetMaxCarryWeightKg(character);
        _bagSummaryLabel.Text =
            $"CARRY PACK ({character.InventoryItems.Count} / {GameSession.MaxInventoryCapacity}  •  Wt {curW:0.0} / {maxW:0.0} KG)";

        IEnumerable<ItemData> query = character.InventoryItems.Where(i => MatchesCategory(i, _activeFilter));
        query = ApplySortToItems(query);
        var filteredBag = query.ToList();

        if (_storeAllBagButton is not null)
        {
            _storeAllBagButton.Disabled = filteredBag.Count == 0;
        }

        _emptyBagLabel.Visible = filteredBag.Count == 0;
        _emptyBagLabel.Text = character.InventoryItems.Count == 0
            ? "Carry pack is empty — ready for frontier looting!"
            : "No pack items match this category filter.";

        foreach (ItemData item in filteredBag)
        {
            bool isSelected = _selectedStashSlotIndex is null && _selectedBagItemId == item.InstanceId;
            var btn = new Button
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 74f)
            };
            UiThemeHelper.ApplyCardButtonTheme(btn, UiThemeHelper.GetRarityBorderColor(item.Rarity), isSelected: isSelected, paddingH: 6, paddingV: 4);
            btn.ButtonMask = MouseButtonMask.Left | MouseButtonMask.Right;
            btn.TooltipText = "Left-Click: Store in Strongbox  •  Hover / Right-Click: Inspect & Compare";
            Guid capturedId = item.InstanceId;
            btn.MouseEntered += () =>
            {
                if (_selectedBagItemId != capturedId || _selectedStashSlotIndex is not null)
                {
                    _selectedBagItemId = capturedId;
                    _selectedStashSlotIndex = null;
                    if (GameSession.Instance is { ActiveCharacter: { } c, ActiveClassStash: { } s } sess)
                    {
                        RefreshInspectionColumn(sess, c, s);
                    }
                }
            };
            btn.GuiInput += @event =>
            {
                if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
                {
                    _selectedBagItemId = capturedId;
                    _selectedStashSlotIndex = null;
                    Refresh();
                    btn.AcceptEvent();
                }
            };
            btn.Pressed += () =>
            {
                if (GameSession.Instance is not { } sess)
                {
                    return;
                }

                if (sess.TryStoreInventoryItemInStash(capturedId, _activeTabIndex, out string msg))
                {
                    BeyondTheWall.Core.Audio.NordicAudioService.Play(BeyondTheWall.Core.Audio.NordicSfxKind.LootDropPing, 0.55f);
                    _selectedBagItemId = null;
                    _lastFeedbackText = $"▼ {msg}";
                    _lastFeedbackColor = UiThemeHelper.CraftedCyan;
                }
                else
                {
                    _selectedBagItemId = capturedId;
                    _selectedStashSlotIndex = null;
                    _lastFeedbackText = msg;
                    _lastFeedbackColor = UiThemeHelper.DangerRed;
                }
                Refresh();
            };

            var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 6);
            margin.AddThemeConstantOverride("margin_right", 6);
            margin.AddThemeConstantOverride("margin_top", 4);
            margin.AddThemeConstantOverride("margin_bottom", 4);
            btn.AddChild(margin);

            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 6);
            margin.AddChild(row);

            var icon = new ItemSlotIconControl
            {
                CustomMinimumSize = new Vector2(54f, 54f),
                SizeFlagsVertical = SizeFlags.ShrinkCenter
            };
            icon.Configure(item, item.Slot);
            row.AddChild(icon);

            var textCol = new VBoxContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            textCol.AddThemeConstantOverride("separation", 1);
            row.AddChild(textCol);

            string upgTag = item.UpgradeRank > 0 ? $" [+{item.UpgradeRank}]" : "";
            Label nameLbl = UiThemeHelper.CreateStyledLabel(
                $"{item.DisplayName}{upgTag}",
                UiThemeHelper.GetRarityColor(item.Rarity),
                11,
                wrap: true);
            nameLbl.MouseFilter = MouseFilterEnum.Ignore;
            nameLbl.SizeFlagsVertical = SizeFlags.ExpandFill;
            textCol.AddChild(nameLbl);

            Label subLbl = UiThemeHelper.CreateStyledLabel(
                $"iPwr {item.EffectiveItemPower} • {item.WeightKg:0.0} kg",
                UiThemeHelper.MutedText,
                10);
            subLbl.MouseFilter = MouseFilterEnum.Ignore;
            textCol.AddChild(subLbl);

            _bagGrid.AddChild(btn);
        }
    }

    private void RefreshInspectionColumn(GameSession session, CharacterSaveData character, TownStashSaveData stash)
    {
        ItemData? selectedItem = null;
        bool fromStash = false;

        if (_selectedStashSlotIndex is { } slotIdx)
        {
            selectedItem = stash.GetItemAt(_activeTabIndex, slotIdx);
            fromStash = selectedItem is not null;
        }
        else if (_selectedBagItemId is { } bagId)
        {
            selectedItem = character.InventoryItems.FirstOrDefault(i => i.InstanceId == bagId);
            fromStash = false;
        }

        // Auto-select first bag item or first stash item if nothing selected
        if (selectedItem is null)
        {
            if (character.InventoryItems.Count > 0)
            {
                selectedItem = character.InventoryItems[0];
                _selectedBagItemId = selectedItem.InstanceId;
                _selectedStashSlotIndex = null;
                fromStash = false;
            }
            else if (stash.Tabs[_activeTabIndex].OccupiedSlots.Count > 0)
            {
                TownStashSlotEntry first = stash.Tabs[_activeTabIndex].OccupiedSlots[0];
                selectedItem = first.Item;
                _selectedStashSlotIndex = first.SlotIndex;
                _selectedBagItemId = null;
                fromStash = true;
            }
        }

        if (!string.IsNullOrWhiteSpace(_lastFeedbackText))
        {
            _statusLabel.Text = _lastFeedbackText;
            _statusLabel.AddThemeColorOverride("font_color", _lastFeedbackColor);
        }
        else
        {
            _statusLabel.Text = "Left-Click any Strongbox slot to Withdraw or any Pack item to Store (Hover to compare!).";
            _statusLabel.AddThemeColorOverride("font_color", UiThemeHelper.PaleGoldText);
        }

        if (selectedItem is null)
        {
            _inspectShowcase.Visible = false;
            _compareShowcase.Visible = false;
            _inspectPanel.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 1, 4, 10, 8));
            _inspectText.Text = "[color=#96948c]Select an item in the Strongbox or your Carry Pack to inspect stats and transfer.[/color]";
            _comparePanel.Visible = false;
            _transferActionButton.Text = "Select an Item";
            _transferActionButton.Disabled = true;
            return;
        }

        EquipmentSlot cmpSlot = selectedItem.Slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2
            ? EquipmentSlot.Ring1
            : selectedItem.Slot;
        character.EquippedItems.TryGetValue(cmpSlot, out ItemData? equippedCompare);

        string locBadge = fromStash
            ? $"[color=#61dbf5][lb]IN {TownStashSaveData.GetDefaultTabTitle(_activeTabIndex).ToUpperInvariant()}[rb][/color]"
            : "[color=#96948c][lb]IN CARRY PACK[rb][/color]";

        _inspectShowcase.SetItem(selectedItem, selectedItem.Slot);
        _inspectShowcase.Visible = true;
        _inspectPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.GetRarityBorderColor(selectedItem.Rarity), 2, 4, 8, 6));
        _inspectText.Text = UiThemeHelper.BuildItemRichBbcode(
            selectedItem,
            character.Level,
            isEquipped: false,
            compareAgainst: equippedCompare,
            customLocationTag: locBadge);

        _comparePanel.Visible = true;
        if (equippedCompare is not null)
        {
            _compareShowcase.SetItem(equippedCompare, cmpSlot);
            _compareShowcase.Visible = true;
            _comparePanel.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.GetRarityBorderColor(equippedCompare.Rarity), 1, 4, 8, 6));
            _compareText.Text =
                "[b][color=#d8b455]CURRENTLY EQUIPPED IN SLOT[/color][/b]\n" +
                UiThemeHelper.BuildItemRichBbcode(equippedCompare, character.Level, isEquipped: true);
        }
        else
        {
            _compareShowcase.Visible = false;
            _comparePanel.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 10, 8));
            _compareText.Text =
                $"[b][color=#d8b455]CURRENTLY EQUIPPED ({UiThemeHelper.FormatSlotName(cmpSlot).ToUpperInvariant()})[/color][/b]\n" +
                "[color=#5ee27a]Slot is currently Empty.[/color]";
        }

        if (fromStash)
        {
            bool canCarry = session.CanCarryAdditionalItem(selectedItem, out string carryReason);
            _transferActionButton.Text = canCarry
                ? $"▲ Withdraw to Carry Pack ({selectedItem.WeightKg:0.0} kg)"
                : "Pack Full / Too Heavy";
            _transferActionButton.Disabled = !canCarry;
            _transferActionButton.TooltipText = canCarry ? "Move this item into your 20-slot Carry Pack." : carryReason;
            UiThemeHelper.ApplyButtonTheme(_transferActionButton, isPrimary: canCarry, fontSize: 14);
        }
        else
        {
            bool tabHasSpace = stash.FindFirstFreeSlotInTab(_activeTabIndex) >= 0;
            bool anyTabSpace = tabHasSpace;
            if (!anyTabSpace)
            {
                for (int t = 0; t < stash.UnlockedTabCount; t++)
                {
                    if (stash.FindFirstFreeSlotInTab(t) >= 0)
                    {
                        anyTabSpace = true;
                        break;
                    }
                }
            }

            _transferActionButton.Text = tabHasSpace
                ? $"▼ Store in {TownStashSaveData.GetDefaultTabTitle(_activeTabIndex)} (-{selectedItem.WeightKg:0.0} kg)"
                : anyTabSpace
                    ? "▼ Store in Next Free Unlocked Tab"
                    : "Strongbox Full — Unlock Tab";
            _transferActionButton.Disabled = !anyTabSpace;
            UiThemeHelper.ApplyButtonTheme(_transferActionButton, isPrimary: anyTabSpace, fontSize: 14);
        }
    }

    private void OnUnlockNextTabPressed()
    {
        if (GameSession.Instance is not { } session)
        {
            return;
        }

        if (session.TryUnlockNextStashTab(out string msg))
        {
            _activeTabIndex = (session.ActiveClassStash?.UnlockedTabCount ?? 1) - 1;
            _lastFeedbackText = msg;
            _lastFeedbackColor = UiThemeHelper.SuccessGreen;
        }
        else
        {
            _lastFeedbackText = msg;
            _lastFeedbackColor = UiThemeHelper.DangerRed;
        }
        Refresh();
    }

    private void OnTransferActionPressed()
    {
        if (GameSession.Instance is not { } session)
        {
            return;
        }

        if (_selectedStashSlotIndex is { } slotIdx)
        {
            if (session.TryWithdrawStashItemToBag(_activeTabIndex, slotIdx, out string msg))
            {
                _selectedStashSlotIndex = null;
                _lastFeedbackText = msg;
                _lastFeedbackColor = UiThemeHelper.SuccessGreen;
            }
            else
            {
                _lastFeedbackText = msg;
                _lastFeedbackColor = UiThemeHelper.DangerRed;
            }
        }
        else if (_selectedBagItemId is { } bagId)
        {
            if (session.TryStoreInventoryItemInStash(bagId, _activeTabIndex, out string msg))
            {
                _selectedBagItemId = null;
                _lastFeedbackText = msg;
                _lastFeedbackColor = UiThemeHelper.CraftedCyan;
            }
            else
            {
                _lastFeedbackText = msg;
                _lastFeedbackColor = UiThemeHelper.DangerRed;
            }
        }

        Refresh();
    }

    private void OnWithdrawAllShownPressed()
    {
        if (GameSession.Instance is not { ActiveClassStash: { } stash } session)
        {
            return;
        }

        TownStashTabData tab = stash.Tabs[_activeTabIndex];
        List<int> matchingSlots = ApplySortToStashEntries(
                tab.OccupiedSlots.Where(e => e.Item is not null && MatchesCategory(e.Item, _activeFilter)))
            .Select(e => e.SlotIndex)
            .ToList();

        int moved = 0;
        string lastMsg = "No matching items in this tab.";
        foreach (int slotIdx in matchingSlots)
        {
            if (session.TryWithdrawStashItemToBag(_activeTabIndex, slotIdx, out string msg))
            {
                moved++;
                lastMsg = msg;
            }
            else
            {
                lastMsg = msg;
                break;
            }
        }

        if (moved > 0)
        {
            BeyondTheWall.Core.Audio.NordicAudioService.Play(BeyondTheWall.Core.Audio.NordicSfxKind.GoldCoinChime, 0.75f);
            _selectedStashSlotIndex = null;
            _lastFeedbackText = moved == 1 ? $"▲ {lastMsg}" : $"▲ Withdrew {moved} items to Carry Pack!";
            _lastFeedbackColor = UiThemeHelper.SuccessGreen;
        }
        else
        {
            _lastFeedbackText = lastMsg;
            _lastFeedbackColor = UiThemeHelper.DangerRed;
        }
        Refresh();
    }

    private void OnStoreAllShownPressed()
    {
        if (GameSession.Instance is not { ActiveCharacter: { } character } session)
        {
            return;
        }

        List<Guid> matchingIds = ApplySortToItems(
                character.InventoryItems.Where(i => MatchesCategory(i, _activeFilter)))
            .Select(i => i.InstanceId)
            .ToList();

        int moved = 0;
        string lastMsg = "No matching items in Carry Pack.";
        foreach (Guid id in matchingIds)
        {
            if (session.TryStoreInventoryItemInStash(id, _activeTabIndex, out string msg))
            {
                moved++;
                lastMsg = msg;
            }
            else
            {
                lastMsg = msg;
                break;
            }
        }

        if (moved > 0)
        {
            BeyondTheWall.Core.Audio.NordicAudioService.Play(BeyondTheWall.Core.Audio.NordicSfxKind.GoldCoinChime, 0.75f);
            _selectedBagItemId = null;
            _lastFeedbackText = moved == 1 ? $"▼ {lastMsg}" : $"▼ Stored {moved} items into Strongbox!";
            _lastFeedbackColor = UiThemeHelper.CraftedCyan;
        }
        else
        {
            _lastFeedbackText = lastMsg;
            _lastFeedbackColor = UiThemeHelper.DangerRed;
        }
        Refresh();
    }

    private static bool MatchesCategory(ItemData item, StashCategoryFilter filter) => filter switch
    {
        StashCategoryFilter.Weapons => item.Slot is EquipmentSlot.MainHand or EquipmentSlot.OffHand,
        StashCategoryFilter.Armor => item.Slot is EquipmentSlot.Helm or EquipmentSlot.Chest or EquipmentSlot.Gloves or EquipmentSlot.Pants or EquipmentSlot.Boots,
        StashCategoryFilter.Jewelry => item.Slot is EquipmentSlot.Amulet or EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Relic,
        _ => true
    };

    private IEnumerable<TownStashSlotEntry> ApplySortToStashEntries(IEnumerable<TownStashSlotEntry> source) => _activeSort switch
    {
        StashSortMode.ItemPowerDesc => source
            .OrderByDescending(e => e.Item!.EffectiveItemPower)
            .ThenByDescending(e => e.Item!.Rarity),
        StashSortMode.RarityDesc => source
            .OrderByDescending(e => e.Item!.Rarity)
            .ThenByDescending(e => e.Item!.EffectiveItemPower),
        StashSortMode.SlotGroup => source
            .OrderBy(e => NormalizeSlotOrder(e.Item!.Slot))
            .ThenByDescending(e => e.Item!.EffectiveItemPower),
        StashSortMode.LevelDesc => source
            .OrderByDescending(e => e.Item!.RequiredLevel)
            .ThenByDescending(e => e.Item!.EffectiveItemPower),
        _ => source.OrderBy(e => e.SlotIndex)
    };

    private IEnumerable<ItemData> ApplySortToItems(IEnumerable<ItemData> source) => _activeSort switch
    {
        StashSortMode.RarityDesc => source
            .OrderByDescending(i => i.Rarity)
            .ThenByDescending(i => i.EffectiveItemPower),
        StashSortMode.SlotGroup => source
            .OrderBy(i => NormalizeSlotOrder(i.Slot))
            .ThenByDescending(i => i.EffectiveItemPower),
        StashSortMode.LevelDesc => source
            .OrderByDescending(i => i.RequiredLevel)
            .ThenByDescending(i => i.EffectiveItemPower),
        _ => source
            .OrderByDescending(i => i.EffectiveItemPower)
            .ThenByDescending(i => i.Rarity)
    };

    private static int NormalizeSlotOrder(EquipmentSlot slot) => slot switch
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

    private void SubscribeEvents()
    {
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted += Refresh;
            session.StatsOrVitalsChanged += Refresh;
            session.InventoryOrEquipmentChanged += Refresh;
            session.StashChanged += Refresh;
        }
    }

    private void UnsubscribeEvents()
    {
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted -= Refresh;
            session.StatsOrVitalsChanged -= Refresh;
            session.InventoryOrEquipmentChanged -= Refresh;
            session.StashChanged -= Refresh;
        }
    }
}

using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Diablo IV / Mobalytics inspired Character Equipment, Computed Stats, and Inventory Bag panel
/// toggled via the <c>toggle_character</c> (<c>[C]</c>) action.
/// </summary>
public partial class CharacterInventoryPanel : Control
{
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

    /// <summary>
    /// Raised when the player clicks the Close button on the Character &amp; Inventory panel.
    /// </summary>
    public event Action? CloseRequested;

    /// <summary>
    /// Raised when the player clicks the Forge shortcut on a selected item.
    /// </summary>
    public event Action<Guid?>? OpenForgeRequested;

    private Label _headerTitleLabel = null!;
    private Label _headerGoldLabel = null!;
    private Label _heroBadgeLabel = null!;

    private readonly Dictionary<EquipmentSlot, Button> _slotButtons = new();
    private GridContainer _statsGrid = null!;
    private Label _inventoryCountLabel = null!;
    private GridContainer _inventoryGrid = null!;
    private Label _emptyBagLabel = null!;

    private PanelContainer _inspectionPanel = null!;
    private RichTextLabel _inspectionText = null!;
    private Label _actionHintLabel = null!;
    private Button _equipUnequipButton = null!;
    private Button _sendToForgeButton = null!;

    private Guid? _selectedItemId;
    private EquipmentSlot? _selectedEquippedSlot;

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
    /// Rebuilds the equipment slots, stat readout, inventory bag grid, and selected item tooltip.
    /// </summary>
    public void Refresh()
    {
        if (_statsGrid is null)
        {
            return;
        }

        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        if (character is null)
        {
            _headerTitleLabel.Text = "CHARACTER & INVENTORY";
            _headerGoldLabel.Text = "0 Gold";
            _inspectionText.Text = "[color=#96948c]No active character loaded.[/color]";
            _equipUnequipButton.Disabled = true;
            _sendToForgeButton.Disabled = true;
            return;
        }

        _headerTitleLabel.Text = $"{character.CharacterName}  —  Level {character.Level} {UiThemeHelper.FormatClassName(character.ClassType)}";
        _headerGoldLabel.Text = $"{character.Gold:N0} Gold";

        ComputedCharacterStats stats = StatCalculator.Recalculate(character);
        string resLabel = character.ClassType == CharacterClassType.Warrior ? "Fury" : "Mana";
        _heroBadgeLabel.Text =
            $"{character.CharacterName}\n" +
            $"Lv {character.Level}\n" +
            $"{(character.ClassType == CharacterClassType.Warrior ? "Soturi" : "Tietäjä")}\n\n" +
            $"Atk {stats.AttackPower:0}\n" +
            $"Arm {stats.Armor:0}\n" +
            $"HP {stats.MaxHealth:0}\n" +
            $"{resLabel} {stats.MaxResource:0}";

        RefreshEquipmentSlots(character);
        RefreshStatsReadout(character, stats);
        RefreshInventoryBag(character);
        RefreshInspectionCard(character);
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
        outerMargin.AddThemeConstantOverride("margin_left", 96);
        outerMargin.AddThemeConstantOverride("margin_right", 96);
        outerMargin.AddThemeConstantOverride("margin_top", 56);
        outerMargin.AddThemeConstantOverride("margin_bottom", 56);
        AddChild(outerMargin);

        var masterPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        masterPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.BronzeBorder, 2, 6, 20, 18));
        outerMargin.AddChild(masterPanel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 12);
        masterPanel.AddChild(rootVBox);

        // Header bar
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

        // Main Split Columns
        var split = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        split.AddThemeConstantOverride("separation", 20);
        rootVBox.AddChild(split);

        split.AddChild(BuildLeftCharacterColumn());
        split.AddChild(BuildRightInventoryColumn());
    }

    private Control BuildLeftCharacterColumn()
    {
        var leftPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.95f
        };
        leftPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 14));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 12);
        leftPanel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("EQUIPMENT & ATTRIBUTES", 16));

        // Paperdoll layout: Left 5 slots | Center Hero Emblem + MainHand | Right 5 slots
        var paperdollRow = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.15f
        };
        paperdollRow.AddThemeConstantOverride("separation", 12);
        vbox.AddChild(paperdollRow);

        var leftCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        leftCol.AddThemeConstantOverride("separation", 8);
        paperdollRow.AddChild(leftCol);

        foreach (EquipmentSlot slot in LeftColumnSlots)
        {
            Button slotBtn = CreateEquipmentSlotButton(slot);
            _slotButtons[slot] = slotBtn;
            leftCol.AddChild(slotBtn);
        }

        // Center column: Nordic crest + MainHand weapon slot
        var centerCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.85f
        };
        centerCol.AddThemeConstantOverride("separation", 10);
        paperdollRow.AddChild(centerCol);

        var emblemCard = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        emblemCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.BronzeBorder, 1, 4, 10, 10));
        centerCol.AddChild(emblemCard);

        _heroBadgeLabel = UiThemeHelper.CreateStyledLabel("HERO", UiThemeHelper.PaleGoldText, 14, wrap: true);
        _heroBadgeLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _heroBadgeLabel.VerticalAlignment = VerticalAlignment.Center;
        emblemCard.AddChild(_heroBadgeLabel);

        Button mainHandBtn = CreateEquipmentSlotButton(EquipmentSlot.MainHand);
        mainHandBtn.CustomMinimumSize = new Vector2(0f, 84f);
        _slotButtons[EquipmentSlot.MainHand] = mainHandBtn;
        centerCol.AddChild(mainHandBtn);

        var rightCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        rightCol.AddThemeConstantOverride("separation", 8);
        paperdollRow.AddChild(rightCol);

        foreach (EquipmentSlot slot in RightColumnSlots)
        {
            Button slotBtn = CreateEquipmentSlotButton(slot);
            _slotButtons[slot] = slotBtn;
            rightCol.AddChild(slotBtn);
        }

        vbox.AddChild(UiThemeHelper.CreateDivider());
        vbox.AddChild(UiThemeHelper.CreateSectionHeader("CHARACTER STATS", 16));

        var statsPanel = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.72f
        };
        statsPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 12, 10));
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
        _statsGrid.AddThemeConstantOverride("h_separation", 18);
        _statsGrid.AddThemeConstantOverride("v_separation", 6);
        statsScroll.AddChild(_statsGrid);

        return leftPanel;
    }

    private Button CreateEquipmentSlotButton(EquipmentSlot slot)
    {
        var button = new Button
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 64f)
        };
        UiThemeHelper.ApplyCardButtonTheme(button, UiThemeHelper.IronBorder, isSelected: false, paddingH: 8, paddingV: 6);
        button.Pressed += () => OnEquippedSlotClicked(slot);

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 8);
        margin.AddThemeConstantOverride("margin_right", 8);
        margin.AddThemeConstantOverride("margin_top", 5);
        margin.AddThemeConstantOverride("margin_bottom", 5);
        button.AddChild(margin);

        var inner = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        inner.AddThemeConstantOverride("separation", 2);
        margin.AddChild(inner);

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
            SizeFlagsStretchRatio = 1.08f
        };
        rightPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 14));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        rightPanel.AddChild(vbox);

        var invHeaderRow = new HBoxContainer();
        vbox.AddChild(invHeaderRow);

        Label invTitle = UiThemeHelper.CreateSectionHeader("INVENTORY BAG", 16);
        invTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        invHeaderRow.AddChild(invTitle);

        _inventoryCountLabel = UiThemeHelper.CreateStyledLabel("0 items", UiThemeHelper.MutedText, 13);
        invHeaderRow.AddChild(_inventoryCountLabel);

        var bagFrame = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.0f
        };
        bagFrame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 10, 10));
        vbox.AddChild(bagFrame);

        var bagVBox = new VBoxContainer();
        bagFrame.AddChild(bagVBox);

        _emptyBagLabel = UiThemeHelper.CreateStyledLabel(
            "Your pack is empty. Defeat enemies across the Lapland Frontier to claim loot.",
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

        // Selected Item Inspection Card
        vbox.AddChild(UiThemeHelper.CreateSectionHeader("ITEM INSPECTION", 16));

        _inspectionPanel = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.85f
        };
        _inspectionPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 2, 4, 14, 12));
        vbox.AddChild(_inspectionPanel);

        var inspectVBox = new VBoxContainer();
        inspectVBox.AddThemeConstantOverride("separation", 10);
        _inspectionPanel.AddChild(inspectVBox);

        var inspectScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        inspectVBox.AddChild(inspectScroll);

        _inspectionText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false
        };
        _inspectionText.AddThemeFontSizeOverride("normal_font_size", 14);
        _inspectionText.AddThemeFontSizeOverride("bold_font_size", 15);
        _inspectionText.AddThemeFontSizeOverride("italics_font_size", 14);
        inspectScroll.AddChild(_inspectionText);

        _actionHintLabel = UiThemeHelper.CreateStyledLabel(string.Empty, UiThemeHelper.DangerRed, 12, wrap: true);
        _actionHintLabel.Visible = false;
        inspectVBox.AddChild(_actionHintLabel);

        var actionRow = new HBoxContainer();
        actionRow.AddThemeConstantOverride("separation", 10);
        inspectVBox.AddChild(actionRow);

        _equipUnequipButton = new Button
        {
            Text = "Equip",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Disabled = true
        };
        UiThemeHelper.ApplyButtonTheme(_equipUnequipButton, isPrimary: true, fontSize: 15);
        _equipUnequipButton.Pressed += OnEquipOrUnequipPressed;
        actionRow.AddChild(_equipUnequipButton);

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

    private void RefreshEquipmentSlots(CharacterSaveData character)
    {
        foreach (KeyValuePair<EquipmentSlot, Button> kvp in _slotButtons)
        {
            EquipmentSlot slot = kvp.Key;
            Button btn = kvp.Value;

            bool isSelected = _selectedEquippedSlot == slot;
            if (character.EquippedItems.TryGetValue(slot, out ItemData? item))
            {
                Color rarityBorder = UiThemeHelper.GetRarityBorderColor(item.Rarity);
                Color rarityColor = UiThemeHelper.GetRarityColor(item.Rarity);
                UiThemeHelper.ApplyCardButtonTheme(btn, rarityBorder, isSelected: isSelected, paddingH: 8, paddingV: 6);
                SetSlotButtonText(btn, $"{UiThemeHelper.FormatSlotName(slot).ToUpperInvariant()}  •  iPwr {item.ItemPower}", item.DisplayName, rarityColor);
            }
            else
            {
                UiThemeHelper.ApplyCardButtonTheme(btn, UiThemeHelper.IronBorder, isSelected: isSelected, paddingH: 8, paddingV: 6);
                SetSlotButtonText(btn, UiThemeHelper.FormatSlotName(slot).ToUpperInvariant(), "Empty", UiThemeHelper.MutedText);
            }
        }
    }

    private static void SetSlotButtonText(Button button, string tagText, string nameText, Color nameColor)
    {
        if (button.GetChildCount() == 0)
        {
            return;
        }

        if (button.GetChild(0) is MarginContainer margin && margin.GetChildCount() > 0 && margin.GetChild(0) is VBoxContainer inner)
        {
            if (inner.GetNodeOrNull<Label>("SlotTag") is { } tagLabel)
            {
                tagLabel.Text = tagText;
            }
            if (inner.GetNodeOrNull<Label>("ItemName") is { } itemLabel)
            {
                itemLabel.Text = nameText;
                itemLabel.AddThemeColorOverride("font_color", nameColor);
            }
        }
    }

    private void RefreshStatsReadout(CharacterSaveData character, ComputedCharacterStats stats)
    {
        foreach (Node child in _statsGrid.GetChildren())
        {
            child.QueueFree();
        }

        string resourceName = character.ClassType == CharacterClassType.Warrior ? "Max Fury" : "Max Mana";
        AddStatRow("Attack Power", $"{stats.AttackPower:0.#}", UiThemeHelper.PaleGoldText);
        AddStatRow("Armor", $"{stats.Armor:0.#}", UiThemeHelper.ParchmentText);
        AddStatRow("Max Health", $"{stats.MaxHealth:0}", UiThemeHelper.CrimsonHealthBright);
        AddStatRow(resourceName, $"{stats.MaxResource:0}", character.ClassType == CharacterClassType.Warrior ? UiThemeHelper.WarriorFuryAmber : UiThemeHelper.SorcererManaCyan);
        AddStatRow("Strength (Voima)", $"{stats.Strength:0}", UiThemeHelper.ParchmentText);
        AddStatRow("Intelligence (Viisaus)", $"{stats.Intelligence:0}", UiThemeHelper.ParchmentText);
        AddStatRow("Willpower (Sisu)", $"{stats.Willpower:0}", UiThemeHelper.ParchmentText);
        AddStatRow("Dexterity (Ketteryys)", $"{stats.Dexterity:0}", UiThemeHelper.ParchmentText);
        AddStatRow("Crit Chance", $"{stats.CritChance * 100f:0.0}%", UiThemeHelper.GoldAccent);
        AddStatRow("Crit Damage", $"{stats.CritDamageMultiplier * 100f:0}%", UiThemeHelper.GoldAccent);
        AddStatRow("Cold Resist (Pakkanen)", $"{stats.ColdResistance * 100f:0.0}%", UiThemeHelper.CraftedCyan);
        AddStatRow("Lightning Resist", $"{stats.LightningResistance * 100f:0.0}%", UiThemeHelper.SorcererManaCyan);
        AddStatRow("Cooldown Reduction", $"{stats.CooldownReduction * 100f:0.0}%", UiThemeHelper.ParchmentText);
        AddStatRow("Move Speed", $"{stats.MoveSpeedMultiplier * 100f:0}%", UiThemeHelper.ParchmentText);
    }

    private void AddStatRow(string labelText, string valueText, Color valueColor)
    {
        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _statsGrid.AddChild(row);

        Label nameLbl = UiThemeHelper.CreateStyledLabel(labelText, UiThemeHelper.MutedText, 13);
        nameLbl.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(nameLbl);

        Label valLbl = UiThemeHelper.CreateStyledLabel(valueText, valueColor, 14);
        valLbl.HorizontalAlignment = HorizontalAlignment.Right;
        row.AddChild(valLbl);
    }

    private void RefreshInventoryBag(CharacterSaveData character)
    {
        foreach (Node child in _inventoryGrid.GetChildren())
        {
            child.QueueFree();
        }

        _inventoryCountLabel.Text = $"{character.InventoryItems.Count} items";
        _emptyBagLabel.Visible = character.InventoryItems.Count == 0;

        foreach (ItemData item in character.InventoryItems)
        {
            bool isSelected = _selectedEquippedSlot is null && _selectedItemId == item.InstanceId;
            var btn = new Button
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 76f)
            };
            Color borderColor = UiThemeHelper.GetRarityBorderColor(item.Rarity);
            UiThemeHelper.ApplyCardButtonTheme(btn, borderColor, isSelected: isSelected, paddingH: 8, paddingV: 6);
            Guid itemId = item.InstanceId;
            btn.Pressed += () => OnInventoryItemClicked(itemId);

            var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 8);
            margin.AddThemeConstantOverride("margin_right", 8);
            margin.AddThemeConstantOverride("margin_top", 6);
            margin.AddThemeConstantOverride("margin_bottom", 6);
            btn.AddChild(margin);

            var inner = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            inner.AddThemeConstantOverride("separation", 2);
            margin.AddChild(inner);

            Label nameLbl = UiThemeHelper.CreateStyledLabel(
                item.DisplayName,
                UiThemeHelper.GetRarityColor(item.Rarity),
                12,
                wrap: true);
            nameLbl.MouseFilter = MouseFilterEnum.Ignore;
            nameLbl.SizeFlagsVertical = SizeFlags.ExpandFill;
            inner.AddChild(nameLbl);

            string reqColorHex = character.Level >= item.RequiredLevel ? "" : " (Locked)";
            Label subLbl = UiThemeHelper.CreateStyledLabel(
                $"{UiThemeHelper.FormatSlotName(item.Slot)} • iPwr {item.ItemPower} • Lv {item.RequiredLevel}{reqColorHex}",
                character.Level >= item.RequiredLevel ? UiThemeHelper.MutedText : UiThemeHelper.DangerRed,
                11);
            subLbl.MouseFilter = MouseFilterEnum.Ignore;
            inner.AddChild(subLbl);

            _inventoryGrid.AddChild(btn);
        }
    }

    private void RefreshInspectionCard(CharacterSaveData character)
    {
        ItemData? item = ResolveSelectedItem(character, out bool isEquipped);

        if (item is null)
        {
            _inspectionPanel.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 1, 4, 14, 12));
            _inspectionText.Text = "[color=#96948c]Select an equipped slot or an item from your bag to inspect its stats, affixes, and mythic lore.[/color]";
            _equipUnequipButton.Text = "Equip";
            _equipUnequipButton.Disabled = true;
            _sendToForgeButton.Disabled = true;
            _actionHintLabel.Visible = false;
            return;
        }

        _inspectionPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.GetRarityBorderColor(item.Rarity), 2, 4, 14, 12));
        _inspectionText.Text = UiThemeHelper.BuildItemRichBbcode(item, character.Level, isEquipped);

        _sendToForgeButton.Disabled = false;

        if (isEquipped)
        {
            _equipUnequipButton.Text = "Unequip";
            _equipUnequipButton.Disabled = false;
            _actionHintLabel.Visible = false;
        }
        else
        {
            bool meetsLevel = character.Level >= item.RequiredLevel;
            _equipUnequipButton.Text = "Equip";
            _equipUnequipButton.Disabled = !meetsLevel;
            _actionHintLabel.Visible = !meetsLevel;
            _actionHintLabel.Text = $"Requires Level {item.RequiredLevel} to equip.";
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

        // Auto-select MainHand or first item if nothing valid is currently selected
        if (character.InventoryItems.Count > 0)
        {
            _selectedEquippedSlot = null;
            _selectedItemId = character.InventoryItems[0].InstanceId;
            isEquipped = false;
            return character.InventoryItems[0];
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

    private void OnEquipOrUnequipPressed()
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
            if (session.TryEquipInventoryItem(selected.InstanceId))
            {
                _selectedEquippedSlot = selected.Slot;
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

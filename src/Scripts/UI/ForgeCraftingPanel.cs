using System;
using System.Collections.Generic;
using System.Text;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Rovakylä Blacksmith Forge overlay supporting item salvaging (<em>Hajota</em>) into Finnish crafting materials
/// and deterministic level-gated mod tempering (<em>Taonta</em>) via <see cref="CraftingService"/>.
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
    /// Raised whenever an item is salvaged or tempered so sibling panels can refresh immediately.
    /// </summary>
    public event Action? GearModified;

    private Label _materialsHeaderLabel = null!;
    private VBoxContainer _equippedList = null!;
    private VBoxContainer _inventoryList = null!;
    private Label _emptyInventoryLabel = null!;

    private PanelContainer _targetItemPanel = null!;
    private RichTextLabel _targetItemText = null!;
    private VBoxContainer _recipesList = null!;
    private Label _statusBannerLabel = null!;

    private Guid? _selectedItemId;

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
    /// Preselects a specific equipped or inventory item ID as the Forge tempering target and refreshes the panel.
    /// </summary>
    public void SelectItem(Guid? itemId)
    {
        _selectedItemId = itemId;
        Refresh();
    }

    /// <summary>
    /// Refreshes crafting material counts, salvageable inventory rows, target item preview, and recipe availability.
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
        RefreshGearLists(character, target?.InstanceId);
        RefreshTargetCard(character, target, isEquipped);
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

        // Header row
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 14);
        rootVBox.AddChild(headerRow);

        Label titleLabel = UiThemeHelper.CreateSectionHeader("ROVAKYLÄ BLACKSMITH FORGE — TAONTA & HAJOTUS", 21);
        titleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(titleLabel);

        var closeBtn = new Button { Text = "Close [F / Esc]" };
        UiThemeHelper.ApplyButtonTheme(closeBtn, fontSize: 14);
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        headerRow.AddChild(closeBtn);

        // Materials strip
        var matStrip = new PanelContainer();
        matStrip.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 8));
        rootVBox.AddChild(matStrip);

        _materialsHeaderLabel = UiThemeHelper.CreateStyledLabel("Gold: 0", UiThemeHelper.PaleGoldText, 14, wrap: true);
        matStrip.AddChild(_materialsHeaderLabel);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        // Main Split Columns
        var split = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        split.AddThemeConstantOverride("separation", 20);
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
            SizeFlagsStretchRatio = 0.96f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 14));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("SELECT ITEM OR SALVAGE (HAJOTA)", 16));
        vbox.AddChild(UiThemeHelper.CreateStyledLabel(
            "Click any Equipped or Bag item to temper it on the anvil, or Salvage unwanted bag loot into materials.",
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
        scrollVBox.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(scrollVBox);

        scrollVBox.AddChild(UiThemeHelper.CreateStyledLabel("EQUIPPED GEAR", UiThemeHelper.GoldAccent, 13));
        _equippedList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _equippedList.AddThemeConstantOverride("separation", 6);
        scrollVBox.AddChild(_equippedList);

        scrollVBox.AddChild(UiThemeHelper.CreateDivider());
        scrollVBox.AddChild(UiThemeHelper.CreateStyledLabel("INVENTORY BAG (SELECT OR SALVAGE)", UiThemeHelper.GoldAccent, 13));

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
            SizeFlagsStretchRatio = 1.04f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 14));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("ANVIL TARGET ITEM", 16));

        _targetItemPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0f, 175f)
        };
        _targetItemPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 2, 4, 14, 10));
        vbox.AddChild(_targetItemPanel);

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
        _targetItemText.AddThemeFontSizeOverride("italics_font_size", 13);
        targetScroll.AddChild(_targetItemText);

        _statusBannerLabel = UiThemeHelper.CreateStyledLabel(
            "Select an item and choose a tempering recipe below.",
            UiThemeHelper.PaleGoldText,
            13,
            wrap: true);
        vbox.AddChild(_statusBannerLabel);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("TEMPERING RECIPES (TAONTA)", 16));

        var recipeScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        vbox.AddChild(recipeScroll);

        _recipesList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _recipesList.AddThemeConstantOverride("separation", 8);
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
            CustomMinimumSize = new Vector2(0f, 52f)
        };
        UiThemeHelper.ApplyCardButtonTheme(
            selectBtn,
            UiThemeHelper.GetRarityBorderColor(item.Rarity),
            isSelected: isSelected,
            paddingH: 10,
            paddingV: 6);
        Guid itemId = item.InstanceId;
        selectBtn.Pressed += () =>
        {
            _selectedItemId = itemId;
            Refresh();
        };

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

        Label nameLbl = UiThemeHelper.CreateStyledLabel(
            item.DisplayName,
            UiThemeHelper.GetRarityColor(item.Rarity),
            13,
            wrap: true);
        nameLbl.MouseFilter = MouseFilterEnum.Ignore;
        inner.AddChild(nameLbl);

        string tag = isEquipped ? "[Equipped]" : "[Bag]";
        Label metaLbl = UiThemeHelper.CreateStyledLabel(
            $"{tag} {UiThemeHelper.FormatSlotName(item.Slot)} • iPwr {item.ItemPower} • {item.Affixes.Count} affixes",
            UiThemeHelper.MutedText,
            11);
        metaLbl.MouseFilter = MouseFilterEnum.Ignore;
        inner.AddChild(metaLbl);

        row.AddChild(selectBtn);

        if (!isEquipped)
        {
            var salvageBtn = new Button
            {
                Text = "Salvage\n(Hajota)",
                CustomMinimumSize = new Vector2(104f, 52f)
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
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 1, 4, 14, 10));
            _targetItemText.Text = "[color=#96948c]Select an equipped or inventory item on the left to temper a mod.[/color]";
            return;
        }

        _targetItemPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.GetRarityBorderColor(target.Rarity), 2, 4, 14, 10));
        _targetItemText.Text = UiThemeHelper.BuildItemRichBbcode(target, character.Level, isEquipped);
    }

    private void RefreshRecipes(CharacterSaveData character, ItemData? target)
    {
        foreach (Node child in _recipesList.GetChildren())
        {
            child.QueueFree();
        }

        IReadOnlyList<CraftingRecipeOption> recipes = CraftingService.GetAvailableRecipes(character.Level);
        if (recipes.Count == 0)
        {
            _recipesList.AddChild(UiThemeHelper.CreateStyledLabel(
                "No tempering recipes unlocked at your current level.",
                UiThemeHelper.MutedText,
                14,
                wrap: true));
            return;
        }

        foreach (CraftingRecipeOption recipe in recipes)
        {
            _recipesList.AddChild(CreateRecipeRow(character, target, recipe));
        }
    }

    private Control CreateRecipeRow(
        CharacterSaveData character,
        ItemData? target,
        CraftingRecipeOption recipe)
    {
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        card.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.IronBorder, 1, 4, 12, 10));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        card.AddChild(row);

        var infoCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        infoCol.AddThemeConstantOverride("separation", 3);
        row.AddChild(infoCol);

        string titleText = FormatRecipeTitle(recipe);
        Label titleLbl = UiThemeHelper.CreateStyledLabel(
            titleText,
            UiThemeHelper.PaleGoldText,
            14,
            wrap: true);
        infoCol.AddChild(titleLbl);

        string matName = CraftingService.GetMaterialDisplayName(recipe.MaterialId);
        int ownedMat = character.CraftingMaterials.TryGetValue(recipe.MaterialId, out int qty) ? qty : 0;

        string reason;
        bool canCraft;
        if (target is null)
        {
            canCraft = false;
            reason = "Select an item first.";
        }
        else
        {
            canCraft = CraftingService.CanCraftMod(character, target, recipe, out reason);
            if (canCraft)
            {
                reason = "Ready to forge.";
            }
        }

        Label costLbl = UiThemeHelper.CreateStyledLabel(
            $"Req Lv {recipe.RequiredCharacterLevel}  •  {recipe.MaterialCost}x {matName} (Owned: {ownedMat})  •  {recipe.GoldCost} Gold",
            UiThemeHelper.MutedText,
            12,
            wrap: true);
        infoCol.AddChild(costLbl);

        Label reasonLbl = UiThemeHelper.CreateStyledLabel(
            reason,
            canCraft ? UiThemeHelper.SuccessGreen : UiThemeHelper.DangerRed,
            12,
            wrap: true);
        infoCol.AddChild(reasonLbl);

        var forgeBtn = new Button
        {
            Text = "Forge Mod\n(Taonta)",
            CustomMinimumSize = new Vector2(124f, 54f),
            Disabled = !canCraft
        };
        UiThemeHelper.ApplyButtonTheme(forgeBtn, isPrimary: canCraft, fontSize: 13);
        forgeBtn.Pressed += () => OnCraftRecipePressed(target, recipe);
        row.AddChild(forgeBtn);

        return card;
    }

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
        _statusBannerLabel.Text = msg;
        _statusBannerLabel.AddThemeColorOverride("font_color", UiThemeHelper.GoldAccent);
        session.PostNotification(msg);

        GearModified?.Invoke();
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
        _statusBannerLabel.Text = message;
        _statusBannerLabel.AddThemeColorOverride("font_color", success ? UiThemeHelper.CraftedCyan : UiThemeHelper.DangerRed);

        if (success)
        {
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

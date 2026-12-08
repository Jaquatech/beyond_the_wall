using System;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Settings modal for configuring top-to-bottom Loot Filter rules (Hide All, Show, and Recolor
/// with Item Power, Item Type, Min Rarity, and Required Stat filters).
/// </summary>
public partial class LootFilterPanel : Control
{
    public event Action? BackRequested;

    private Button _masterToggleBtn = null!;
    private OptionButton _actionOption = null!;
    private SpinBox _minPowerSpin = null!;
    private OptionButton _typeOption = null!;
    private OptionButton _rarityOption = null!;
    private OptionButton _statOption = null!;
    private OptionButton _colorOption = null!;
    private ColorRect _colorSwatch = null!;
    private VBoxContainer _rulesListVBox = null!;

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        BuildLayout();
        Refresh();
    }

    public void Refresh()
    {
        if (_masterToggleBtn is null)
        {
            return;
        }

        LootFilterConfig cfg = LootFilterService.Config;
        _masterToggleBtn.Text = cfg.Enabled ? "Filter: ON" : "Filter: OFF";
        UiThemeHelper.ApplyButtonTheme(_masterToggleBtn, isPrimary: cfg.Enabled, fontSize: 13);

        RebuildRulesList();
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

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Stop };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(860f, 640f)
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.BronzeBorder, 2, 6, 22, 18));
        center.AddChild(panel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(rootVBox);

        // Header Row
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 10);
        rootVBox.AddChild(headerRow);

        Label titleLabel = UiThemeHelper.CreateSectionHeader("✦ LOOT FILTER RULES", 20);
        titleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(titleLabel);

        _masterToggleBtn = new Button
        {
            Text = "Filter: OFF",
            CustomMinimumSize = new Vector2(118f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(_masterToggleBtn, fontSize: 13);
        _masterToggleBtn.Pressed += () =>
        {
            LootFilterService.SetEnabled(!LootFilterService.Config.Enabled);
            Refresh();
        };
        headerRow.AddChild(_masterToggleBtn);

        var hideAllBtn = new Button
        {
            Text = "+ Hide All Items",
            CustomMinimumSize = new Vector2(148f, 34f),
            TooltipText = "Adds a catch-all Hide rule at the bottom so only your Show / Recolor rules appear."
        };
        UiThemeHelper.ApplyButtonTheme(hideAllBtn, fontSize: 13);
        hideAllBtn.Pressed += () =>
        {
            LootFilterService.AddHideAllRule();
            Refresh();
        };
        headerRow.AddChild(hideAllBtn);

        var clearAllBtn = new Button
        {
            Text = "Clear All",
            CustomMinimumSize = new Vector2(102f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(clearAllBtn, isDanger: true, fontSize: 13);
        clearAllBtn.Pressed += () =>
        {
            LootFilterService.ClearAllRules();
            Refresh();
        };
        headerRow.AddChild(clearAllBtn);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        // Add New Rule Builder Card
        var builderCard = new PanelContainer();
        builderCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.BronzeBorder, 1, 4, 14, 10));
        rootVBox.AddChild(builderCard);

        var builderVBox = new VBoxContainer();
        builderVBox.AddThemeConstantOverride("separation", 8);
        builderCard.AddChild(builderVBox);

        builderVBox.AddChild(UiThemeHelper.CreateStyledLabel("ADD NEW RULE", UiThemeHelper.GoldAccent, 13));

        var row1 = new HBoxContainer();
        row1.AddThemeConstantOverride("separation", 10);
        builderVBox.AddChild(row1);

        row1.AddChild(UiThemeHelper.CreateStyledLabel("Action:", UiThemeHelper.ParchmentText, 12));
        _actionOption = new OptionButton { CustomMinimumSize = new Vector2(128f, 32f) };
        _actionOption.AddItem("Show", (int)LootFilterAction.Show);
        _actionOption.AddItem("Recolor", (int)LootFilterAction.Recolor);
        _actionOption.AddItem("Hide", (int)LootFilterAction.Hide);
        _actionOption.Selected = 0;
        UiThemeHelper.ApplyButtonTheme(_actionOption, fontSize: 12);
        _actionOption.ItemSelected += _ => UpdateRecolorOptionState();
        row1.AddChild(_actionOption);

        row1.AddChild(UiThemeHelper.CreateStyledLabel("Min Power (iPwr ≥):", UiThemeHelper.ParchmentText, 12));
        _minPowerSpin = new SpinBox
        {
            MinValue = 0,
            MaxValue = 999,
            Step = 5,
            Value = 0,
            CustomMinimumSize = new Vector2(96f, 32f),
            TooltipText = "0 matches any Item Power."
        };
        row1.AddChild(_minPowerSpin);

        row1.AddChild(UiThemeHelper.CreateStyledLabel("Item Type:", UiThemeHelper.ParchmentText, 12));
        _typeOption = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(180f, 32f) };
        foreach ((_, string label) in LootFilterService.ItemTypeOptions)
        {
            _typeOption.AddItem(label);
        }
        UiThemeHelper.ApplyButtonTheme(_typeOption, fontSize: 12);
        row1.AddChild(_typeOption);

        var row2 = new HBoxContainer();
        row2.AddThemeConstantOverride("separation", 10);
        builderVBox.AddChild(row2);

        row2.AddChild(UiThemeHelper.CreateStyledLabel("Rarity:", UiThemeHelper.ParchmentText, 12));
        _rarityOption = new OptionButton { CustomMinimumSize = new Vector2(138f, 32f) };
        foreach ((_, string label) in LootFilterService.RarityOptions)
        {
            _rarityOption.AddItem(label);
        }
        UiThemeHelper.ApplyButtonTheme(_rarityOption, fontSize: 12);
        row2.AddChild(_rarityOption);

        row2.AddChild(UiThemeHelper.CreateStyledLabel("Stat:", UiThemeHelper.ParchmentText, 12));
        _statOption = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(165f, 32f) };
        foreach ((_, string label) in LootFilterService.StatOptions)
        {
            _statOption.AddItem(label);
        }
        UiThemeHelper.ApplyButtonTheme(_statOption, fontSize: 12);
        row2.AddChild(_statOption);

        row2.AddChild(UiThemeHelper.CreateStyledLabel("Color:", UiThemeHelper.ParchmentText, 12));
        _colorSwatch = new ColorRect
        {
            CustomMinimumSize = new Vector2(22f, 22f),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Color = LootFilterService.ColorOptions[0].Color
        };
        row2.AddChild(_colorSwatch);

        _colorOption = new OptionButton { CustomMinimumSize = new Vector2(142f, 32f) };
        foreach ((_, string label, _) in LootFilterService.ColorOptions)
        {
            _colorOption.AddItem(label);
        }
        UiThemeHelper.ApplyButtonTheme(_colorOption, fontSize: 12);
        _colorOption.ItemSelected += idx =>
        {
            int ci = Math.Clamp((int)idx, 0, LootFilterService.ColorOptions.Length - 1);
            _colorSwatch.Color = LootFilterService.ColorOptions[ci].Color;
        };
        row2.AddChild(_colorOption);

        var addRuleBtn = new Button
        {
            Text = "+ Add Rule",
            CustomMinimumSize = new Vector2(124f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(addRuleBtn, isPrimary: true, fontSize: 13);
        addRuleBtn.Pressed += OnAddRulePressed;
        row2.AddChild(addRuleBtn);

        UpdateRecolorOptionState();

        // Active Rules List Card
        var listPanel = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        listPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 10, 8));
        rootVBox.AddChild(listPanel);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        listPanel.AddChild(scroll);

        _rulesListVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _rulesListVBox.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_rulesListVBox);

        // Footer Row
        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 12);
        rootVBox.AddChild(footerRow);

        Label tipLabel = UiThemeHelper.CreateStyledLabel(
            "Evaluated top-to-bottom (first match wins). Applies live to ground loot; Gold & Potions are never hidden.",
            UiThemeHelper.MutedText,
            11,
            wrap: true);
        tipLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footerRow.AddChild(tipLabel);

        var backBtn = new Button
        {
            Text = "← Back to Settings",
            CustomMinimumSize = new Vector2(176f, 38f)
        };
        UiThemeHelper.ApplyButtonTheme(backBtn, isPrimary: true, fontSize: 14);
        backBtn.Pressed += () => BackRequested?.Invoke();
        footerRow.AddChild(backBtn);
    }

    private void UpdateRecolorOptionState()
    {
        bool isRecolor = _actionOption.GetSelectedId() == (int)LootFilterAction.Recolor;
        _colorOption.Disabled = !isRecolor;
        _colorSwatch.Modulate = isRecolor ? Colors.White : new Color(0.5f, 0.5f, 0.5f, 0.45f);
    }

    private void OnAddRulePressed()
    {
        var action = (LootFilterAction)_actionOption.GetSelectedId();
        int typeIdx = Math.Clamp(_typeOption.Selected, 0, LootFilterService.ItemTypeOptions.Length - 1);
        int rarityIdx = Math.Clamp(_rarityOption.Selected, 0, LootFilterService.RarityOptions.Length - 1);
        int statIdx = Math.Clamp(_statOption.Selected, 0, LootFilterService.StatOptions.Length - 1);
        int colorIdx = Math.Clamp(_colorOption.Selected, 0, LootFilterService.ColorOptions.Length - 1);

        var rule = new LootFilterRule
        {
            Enabled = true,
            Action = action,
            MinItemPower = Mathf.RoundToInt((float)_minPowerSpin.Value),
            ItemTypeFilter = LootFilterService.ItemTypeOptions[typeIdx].Key,
            MinRarity = LootFilterService.RarityOptions[rarityIdx].Key,
            RequiredStatId = LootFilterService.StatOptions[statIdx].Key,
            RecolorPreset = LootFilterService.ColorOptions[colorIdx].Preset
        };

        LootFilterService.AddRule(rule);
        Refresh();
    }

    private void RebuildRulesList()
    {
        foreach (Node child in _rulesListVBox.GetChildren())
        {
            child.QueueFree();
        }

        var rules = LootFilterService.Config.Rules;
        if (rules.Count == 0)
        {
            Label emptyLabel = UiThemeHelper.CreateStyledLabel(
                "No rules yet. Click '+ Hide All Items' to hide clutter, then add Show or Recolor rules above it!",
                UiThemeHelper.MutedText,
                13,
                wrap: true);
            emptyLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _rulesListVBox.AddChild(emptyLabel);
            return;
        }

        for (int i = 0; i < rules.Count; i++)
        {
            LootFilterRule rule = rules[i];
            string ruleId = rule.Id;

            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.IronBorder, 1, 3, 10, 6));
            _rulesListVBox.AddChild(card);

            var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 8);
            card.AddChild(row);

            var enabledBox = new CheckBox
            {
                ButtonPressed = rule.Enabled,
                TooltipText = "Enable or disable this rule"
            };
            enabledBox.Toggled += on =>
            {
                LootFilterService.SetRuleEnabled(ruleId, on);
                Refresh();
            };
            row.AddChild(enabledBox);

            Label prioLabel = UiThemeHelper.CreateStyledLabel($"#{i + 1}", UiThemeHelper.MutedText, 12);
            prioLabel.CustomMinimumSize = new Vector2(28f, 0f);
            row.AddChild(prioLabel);

            (string badgeText, Color badgeColor) = rule.Action switch
            {
                LootFilterAction.Hide => ("HIDE", UiThemeHelper.DangerRed),
                LootFilterAction.Recolor => ("RECOLOR", LootFilterService.GetPresetColor(rule.RecolorPreset)),
                _ => ("SHOW", UiThemeHelper.SuccessGreen)
            };

            if (rule.Action == LootFilterAction.Recolor)
            {
                row.AddChild(new ColorRect
                {
                    CustomMinimumSize = new Vector2(14f, 14f),
                    SizeFlagsVertical = SizeFlags.ShrinkCenter,
                    Color = badgeColor
                });
            }

            Label badgeLabel = UiThemeHelper.CreateStyledLabel(badgeText, badgeColor, 12);
            badgeLabel.CustomMinimumSize = new Vector2(74f, 0f);
            row.AddChild(badgeLabel);

            Label summaryLabel = UiThemeHelper.CreateStyledLabel(
                LootFilterService.FormatRuleSummary(rule),
                rule.Enabled ? UiThemeHelper.ParchmentText : UiThemeHelper.MutedText,
                13,
                wrap: true);
            summaryLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(summaryLabel);

            var upBtn = new Button
            {
                Text = "▲",
                CustomMinimumSize = new Vector2(30f, 26f),
                Disabled = i == 0
            };
            UiThemeHelper.ApplyButtonTheme(upBtn, fontSize: 11);
            upBtn.Pressed += () =>
            {
                LootFilterService.MoveRule(ruleId, -1);
                Refresh();
            };
            row.AddChild(upBtn);

            var downBtn = new Button
            {
                Text = "▼",
                CustomMinimumSize = new Vector2(30f, 26f),
                Disabled = i == rules.Count - 1
            };
            UiThemeHelper.ApplyButtonTheme(downBtn, fontSize: 11);
            downBtn.Pressed += () =>
            {
                LootFilterService.MoveRule(ruleId, 1);
                Refresh();
            };
            row.AddChild(downBtn);

            var delBtn = new Button
            {
                Text = "✕",
                CustomMinimumSize = new Vector2(30f, 26f)
            };
            UiThemeHelper.ApplyButtonTheme(delBtn, isDanger: true, fontSize: 11);
            delBtn.Pressed += () =>
            {
                LootFilterService.RemoveRule(ruleId);
                Refresh();
            };
            row.AddChild(delBtn);
        }
    }
}

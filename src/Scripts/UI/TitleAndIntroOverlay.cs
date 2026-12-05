using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Core.Save;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Full-screen Nordic title, saved-hero roster, new-hero creation, and
/// <em>The Myth of the Routamuuri</em> prologue overlay presented on launch.
/// </summary>
public partial class TitleAndIntroOverlay : Control
{
    private const string DefaultWarriorName = "Väinö";
    private const string DefaultSorcererName = "Aino";

    private VBoxContainer _characterListContainer = null!;
    private Label _emptyRosterLabel = null!;
    private Button _warriorCardButton = null!;
    private Button _sorcererCardButton = null!;
    private LineEdit _nameEdit = null!;
    private Label _validationLabel = null!;
    private Button _enterFrontierButton = null!;

    private CharacterClassType _selectedClass = CharacterClassType.Warrior;
    private bool _hasUserEditedName;
    private Guid _pendingDeleteCharacterId = Guid.Empty;

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        BuildLayout();
        SelectClass(CharacterClassType.Warrior, overwriteDefaultName: true);
        RefreshCharacters();
    }

    /// <summary>
    /// Reloads the saved character roster from <see cref="SaveManager.Instance"/>.
    /// </summary>
    public void RefreshCharacters()
    {
        RefreshCharactersInternal(Guid.Empty);
    }

    private void RefreshCharactersInternal(Guid pendingDeleteId)
    {
        if (_characterListContainer is null)
        {
            return;
        }

        foreach (Node child in _characterListContainer.GetChildren())
        {
            child.QueueFree();
        }

        _pendingDeleteCharacterId = pendingDeleteId;

        List<CharacterSaveData> characters = SaveManager.Instance?.ListCharacters() ?? new List<CharacterSaveData>();
        _emptyRosterLabel.Visible = characters.Count == 0;

        foreach (CharacterSaveData character in characters)
        {
            _characterListContainer.AddChild(CreateSavedCharacterRow(character));
        }
    }

    private void BuildLayout()
    {
        var backdrop = new ColorRect
        {
            Color = new Color(0.025f, 0.028f, 0.036f, 0.96f),
            MouseFilter = MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);

        var centerMargin = new MarginContainer();
        centerMargin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        centerMargin.AddThemeConstantOverride("margin_left", 64);
        centerMargin.AddThemeConstantOverride("margin_right", 64);
        centerMargin.AddThemeConstantOverride("margin_top", 44);
        centerMargin.AddThemeConstantOverride("margin_bottom", 44);
        AddChild(centerMargin);

        var masterFrame = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        masterFrame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.BronzeBorder, 2, 6, 28, 24));
        centerMargin.AddChild(masterFrame);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 18);
        masterFrame.AddChild(rootVBox);

        // Title Banner
        var headerBox = new VBoxContainer();
        headerBox.AddThemeConstantOverride("separation", 4);
        rootVBox.AddChild(headerBox);

        var titleLabel = new Label
        {
            Text = "BEYOND THE WALL",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        titleLabel.AddThemeColorOverride("font_color", UiThemeHelper.GoldAccent);
        titleLabel.AddThemeFontSizeOverride("font_size", 44);
        headerBox.AddChild(titleLabel);

        var subtitleLabel = new Label
        {
            Text = "A Mythic Finnish Lapland Action RPG  •  South of the Routamuuri",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        subtitleLabel.AddThemeColorOverride("font_color", UiThemeHelper.PaleGoldText);
        subtitleLabel.AddThemeFontSizeOverride("font_size", 16);
        headerBox.AddChild(subtitleLabel);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        // 3-Column Body
        var columns = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        columns.AddThemeConstantOverride("separation", 22);
        rootVBox.AddChild(columns);

        columns.AddChild(BuildSavedRosterColumn());
        columns.AddChild(BuildNewHeroColumn());
        columns.AddChild(BuildPrologueColumn());

        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 12);
        rootVBox.AddChild(footerRow);

        Label footerHint = UiThemeHelper.CreateStyledLabel(
            "Saves are stored in your user profile directory.",
            UiThemeHelper.MutedText,
            12);
        footerHint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footerRow.AddChild(footerHint);

        var exitDesktopButton = new Button
        {
            Text = "Exit to Desktop",
            CustomMinimumSize = new Vector2(180f, 38f)
        };
        UiThemeHelper.ApplyButtonTheme(exitDesktopButton, isDanger: true, fontSize: 14);
        exitDesktopButton.Pressed += () => GetTree().Quit(0);
        footerRow.AddChild(exitDesktopButton);
    }

    private Control BuildSavedRosterColumn()
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.95f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 16, 16));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vbox);

        var headerRow = new HBoxContainer();
        vbox.AddChild(headerRow);

        Label header = UiThemeHelper.CreateSectionHeader("SAVED CHAMPIONS", 19);
        header.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(header);

        var refreshBtn = new Button { Text = "Refresh" };
        UiThemeHelper.ApplyButtonTheme(refreshBtn, fontSize: 13);
        refreshBtn.Pressed += RefreshCharacters;
        headerRow.AddChild(refreshBtn);

        vbox.AddChild(UiThemeHelper.CreateDivider());

        _emptyRosterLabel = UiThemeHelper.CreateStyledLabel(
            "No champions forged yet.\nCreate your Warrior or Sorcerer in the center forge to enter Lapland.",
            UiThemeHelper.MutedText,
            14,
            wrap: true);
        vbox.AddChild(_emptyRosterLabel);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        vbox.AddChild(scroll);

        _characterListContainer = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _characterListContainer.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_characterListContainer);

        return panel;
    }

    private Control CreateSavedCharacterRow(CharacterSaveData character)
    {
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        card.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 1, 4, 12, 10));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        card.AddChild(vbox);

        var topRow = new HBoxContainer();
        vbox.AddChild(topRow);

        Label nameLabel = UiThemeHelper.CreateStyledLabel(
            character.CharacterName,
            UiThemeHelper.PaleGoldText,
            17);
        nameLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        topRow.AddChild(nameLabel);

        Label levelLabel = UiThemeHelper.CreateStyledLabel(
            $"Lv {character.Level}",
            UiThemeHelper.GoldAccent,
            15);
        topRow.AddChild(levelLabel);

        string gateState = character.GateTrialCompleted ? "Gate Unsealed" : "Act I: Lapland Frontier";
        Label metaLabel = UiThemeHelper.CreateStyledLabel(
            $"{UiThemeHelper.FormatClassName(character.ClassType)}  •  {character.Gold} Gold  •  {gateState}",
            UiThemeHelper.MutedText,
            13,
            wrap: true);
        vbox.AddChild(metaLabel);

        var actionsRow = new HBoxContainer();
        actionsRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(actionsRow);

        var continueButton = new Button
        {
            Text = "Continue",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyButtonTheme(continueButton, isPrimary: true, fontSize: 14);
        continueButton.Pressed += () => StartGameWithCharacter(character);
        actionsRow.AddChild(continueButton);

        bool awaitingConfirm = _pendingDeleteCharacterId == character.CharacterId;
        var deleteButton = new Button
        {
            Text = awaitingConfirm ? "Confirm Delete?" : "Delete"
        };
        UiThemeHelper.ApplyButtonTheme(deleteButton, isDanger: true, fontSize: 13);
        deleteButton.Pressed += () => OnDeleteCharacterClicked(character.CharacterId);
        actionsRow.AddChild(deleteButton);

        return card;
    }

    private Control BuildNewHeroColumn()
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.15f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.BronzeBorder, 2, 4, 18, 16));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 12);
        panel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("NEW HERO CREATION", 19));
        vbox.AddChild(UiThemeHelper.CreateDivider());

        vbox.AddChild(UiThemeHelper.CreateStyledLabel("1. Choose Your Archetype", UiThemeHelper.PaleGoldText, 15));

        var classRow = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        classRow.AddThemeConstantOverride("separation", 12);
        vbox.AddChild(classRow);

        _warriorCardButton = CreateClassCardButton(
            "WARRIOR\nSoturi",
            "Bog-Iron & Fury\nHammer of the Ancients",
            "• Heavy 2H Mauls & Fortified Armor\n• Resource: Fury (Raivo) built in melee\n• Earth-shattering slams, warcries & leaps",
            UiThemeHelper.WarriorFuryAmber,
            () => SelectClass(CharacterClassType.Warrior, overwriteDefaultName: false));
        classRow.AddChild(_warriorCardButton);

        _sorcererCardButton = CreateClassCardButton(
            "SORCERER\nTietäjä",
            "Runic Väki\nChain Lightning",
            "• Runic Staves & Elemental Wards\n• Resource: Mana (Väki) rapid regen\n• Arcing lightning, frost blinks & blizzards",
            UiThemeHelper.SorcererManaCyan,
            () => SelectClass(CharacterClassType.Sorcerer, overwriteDefaultName: false));
        classRow.AddChild(_sorcererCardButton);

        vbox.AddChild(UiThemeHelper.CreateStyledLabel("2. Name Your Champion", UiThemeHelper.PaleGoldText, 15));

        _nameEdit = new LineEdit
        {
            PlaceholderText = "Enter hero name...",
            MaxLength = 24,
            Text = DefaultWarriorName
        };
        UiThemeHelper.ApplyLineEditTheme(_nameEdit, 18);
        _nameEdit.TextChanged += OnNameTextChanged;
        _nameEdit.TextSubmitted += _ => OnEnterFrontierPressed();
        vbox.AddChild(_nameEdit);

        _validationLabel = UiThemeHelper.CreateStyledLabel(string.Empty, UiThemeHelper.DangerRed, 13, wrap: true);
        _validationLabel.Visible = false;
        vbox.AddChild(_validationLabel);

        _enterFrontierButton = new Button
        {
            Text = "Enter the Lapland Frontier",
            CustomMinimumSize = new Vector2(0f, 52f)
        };
        UiThemeHelper.ApplyButtonTheme(_enterFrontierButton, isPrimary: true, fontSize: 18);
        _enterFrontierButton.Pressed += OnEnterFrontierPressed;
        vbox.AddChild(_enterFrontierButton);

        return panel;
    }

    private static Button CreateClassCardButton(
        string title,
        string subtitle,
        string bullets,
        Color accentColor,
        Action onPressed)
    {
        var button = new Button
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 220f)
        };
        UiThemeHelper.ApplyCardButtonTheme(button, accentColor, isSelected: false, paddingH: 12, paddingV: 12);
        button.Pressed += onPressed;

        var margin = new MarginContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_top", 12);
        margin.AddThemeConstantOverride("margin_bottom", 12);
        button.AddChild(margin);

        var inner = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        inner.AddThemeConstantOverride("separation", 8);
        margin.AddChild(inner);

        Label titleLbl = UiThemeHelper.CreateStyledLabel(title, UiThemeHelper.PaleGoldText, 18);
        titleLbl.HorizontalAlignment = HorizontalAlignment.Center;
        titleLbl.MouseFilter = MouseFilterEnum.Ignore;
        inner.AddChild(titleLbl);

        Label subLbl = UiThemeHelper.CreateStyledLabel(subtitle, accentColor, 14, wrap: true);
        subLbl.HorizontalAlignment = HorizontalAlignment.Center;
        subLbl.MouseFilter = MouseFilterEnum.Ignore;
        inner.AddChild(subLbl);

        inner.AddChild(UiThemeHelper.CreateDivider(accentColor, 1f));

        Label bodyLbl = UiThemeHelper.CreateStyledLabel(bullets, UiThemeHelper.ParchmentText, 13, wrap: true);
        bodyLbl.MouseFilter = MouseFilterEnum.Ignore;
        bodyLbl.SizeFlagsVertical = SizeFlags.ExpandFill;
        inner.AddChild(bodyLbl);

        return button;
    }

    private Control BuildPrologueColumn()
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.05f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 18, 16));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("THE MYTH OF THE ROUTAMUURI", 19));
        vbox.AddChild(UiThemeHelper.CreateDivider());

        var storyFrame = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        storyFrame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.BronzeBorder, 1, 4, 14, 14));
        vbox.AddChild(storyFrame);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        storyFrame.AddChild(scroll);

        var prologueLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false
        };
        prologueLabel.AddThemeFontSizeOverride("normal_font_size", 15);
        prologueLabel.AddThemeFontSizeOverride("italics_font_size", 15);
        prologueLabel.Text =
            "[color=#e2ddd2][i]Long ago, overconfident smiths in Pohjola forged the Sampo—a world-mill of free grain and gold—immediately fought over it, and dropped it onto an Arctic fell. Where its cursed shards punched into the permafrost, the dead forgot how to stay dead, and things buried under six meters of ice and spruce-sawdust started scratching from below.[/i]\n\n" +
            "[i]Instead of moving somewhere warm, our stubborn ancestors built a forty-meter wall of granite and blood-runes—the [b][color=#dfb455]Routamuuri[/color][/b]—and settled right next door in Rovakylä to complain about the draft.[/i][/color]\n\n" +
            "[color=#96948c]Survive the Lapland Frontier (Lv 1–20), temper honest bog-iron at Rovakylä, and put down [color=#f0dcad]Vorna, the Iron-Antlered Warden[/color] at the Gate.[/color]";
        scroll.AddChild(prologueLabel);

        var watchStoryBtn = new Button
        {
            Text = "📖 View Illustrated Routamuuri Storyboard",
            CustomMinimumSize = new Vector2(0f, 38f)
        };
        UiThemeHelper.ApplyButtonTheme(watchStoryBtn, isPrimary: false, fontSize: 13);
        watchStoryBtn.Pressed += () => GameUiRoot.Instance?.OpenStoryScreen(NordicStoryCatalog.PrologueStoryId);
        vbox.AddChild(watchStoryBtn);

        var controlsCard = new PanelContainer();
        controlsCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.IronBorder, 1, 4, 12, 10));
        vbox.AddChild(controlsCard);

        var controlsText = UiThemeHelper.CreateStyledLabel(
            "Controls (Keyboard/Mouse ↔ Gamepad Auto-Switch):\n" +
            "Move: [WASD] / (LS)   •   Dodge: [Shift] / (B)   •   Potion: [R] / (D-Up)\n" +
            "Skills: [LMB] [RMB] [1-4] / (X) (RT) (LB/RB/LT/Y)   •   Hide/Show Quests: [Q]\n" +
            "Menus: [Esc] Full Menu   •   [C] Character   [K] Skills   [J] Quests   [M] Map   [F] Forge",
            UiThemeHelper.MutedText,
            12,
            wrap: true);
        controlsCard.AddChild(controlsText);

        return panel;
    }

    private void SelectClass(CharacterClassType classType, bool overwriteDefaultName)
    {
        _selectedClass = classType;

        UiThemeHelper.ApplyCardButtonTheme(
            _warriorCardButton,
            UiThemeHelper.WarriorFuryAmber,
            isSelected: classType == CharacterClassType.Warrior);
        UiThemeHelper.ApplyCardButtonTheme(
            _sorcererCardButton,
            UiThemeHelper.SorcererManaCyan,
            isSelected: classType == CharacterClassType.Sorcerer);

        if (overwriteDefaultName || !_hasUserEditedName)
        {
            _nameEdit.Text = classType == CharacterClassType.Warrior
                ? DefaultWarriorName
                : DefaultSorcererName;
        }

        _validationLabel.Visible = false;
    }

    private void OnNameTextChanged(string newText)
    {
        string trimmed = newText.Trim();
        _hasUserEditedName = !string.IsNullOrEmpty(trimmed)
            && !string.Equals(trimmed, DefaultWarriorName, StringComparison.Ordinal)
            && !string.Equals(trimmed, DefaultSorcererName, StringComparison.Ordinal);
        _validationLabel.Visible = false;
    }

    private void OnDeleteCharacterClicked(Guid characterId)
    {
        if (_pendingDeleteCharacterId != characterId)
        {
            RefreshCharactersInternal(characterId);
            return;
        }

        SaveManager.Instance?.DeleteCharacter(characterId);
        RefreshCharacters();
    }

    private void OnEnterFrontierPressed()
    {
        string trimmedName = _nameEdit.Text.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            _validationLabel.Text = "Please enter a champion name before crossing the frontier.";
            _validationLabel.Visible = true;
            return;
        }

        if (SaveManager.Instance is null)
        {
            _validationLabel.Text = "SaveManager is unavailable.";
            _validationLabel.Visible = true;
            return;
        }

        CharacterSaveData created = SaveManager.Instance.CreateNewCharacter(trimmedName, _selectedClass);
        StartGameWithCharacter(created);
        GameUiRoot.Instance?.OpenStoryScreen(NordicStoryCatalog.PrologueStoryId);
    }

    private void StartGameWithCharacter(CharacterSaveData character)
    {
        if (GameSession.Instance is null)
        {
            _validationLabel.Text = "GameSession is unavailable.";
            _validationLabel.Visible = true;
            return;
        }

        _validationLabel.Visible = false;
        GameSession.Instance.StartWithCharacter(character);
    }
}

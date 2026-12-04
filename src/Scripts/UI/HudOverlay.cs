using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Input;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Diablo IV inspired combat and exploration HUD displaying the Boss Health Bar, Zone &amp; Objective Banner,
/// bottom-center Life/Resource/XP/6-Slot Skill Action Bar with live cooldowns and input glyphs,
/// contextual Forge prompt, and fading notification toasts.
/// </summary>
public partial class HudOverlay : Control
{
    private static readonly string[] SkillActions =
    {
        "skill_primary",
        "skill_core",
        "skill_1",
        "skill_2",
        "skill_3",
        "skill_4"
    };

    private sealed class SkillSlotWidget
    {
        public required string ActionName { get; init; }
        public required PanelContainer Frame { get; init; }
        public required Label NameLabel { get; init; }
        public required ColorRect CooldownFill { get; init; }
        public required Label CooldownLabel { get; init; }
        public required Label GlyphLabel { get; init; }
    }

    private sealed class ToastEntry
    {
        public required PanelContainer Panel { get; init; }
        public required Label Label { get; init; }
        public float RemainingSeconds { get; set; }
    }

    // Events for quick-shortcut HUD buttons
    public event Action? CharacterButtonPressed;
    public event Action? SkillsButtonPressed;
    public event Action? ForgeButtonPressed;
    public event Action? MapButtonPressed;
    public event Action? QuestsButtonPressed;
    public event Action<NpcDefinition>? NpcInteractPressed;

    // Boss bar
    private PanelContainer _bossPanel = null!;
    private Label _bossNameLabel = null!;
    private ProgressBar _bossHealthBar = null!;
    private Label _bossPercentLabel = null!;

    // Zone & Objective banner
    private Label _zoneLocationLabel = null!;
    private Label _objectiveLabel = null!;
    private Button _charShortcutButton = null!;
    private Button _skillsShortcutButton = null!;
    private Button _forgeShortcutButton = null!;
    private Button _pauseShortcutButton = null!;
    private Button _menuShortcutButton = null!;

    // Pause banner
    private PanelContainer _pauseBannerPanel = null!;

    // Bottom Action Bar
    private ProgressBar _xpBar = null!;
    private Label _levelLabel = null!;
    private Label _xpTextLabel = null!;
    private Label _goldLabel = null!;
    private Button _potionButton = null!;

    private ProgressBar _healthBar = null!;
    private Label _healthTitleLabel = null!;
    private Label _healthValueLabel = null!;

    private ProgressBar _resourceBar = null!;
    private Label _resourceTitleLabel = null!;
    private Label _resourceValueLabel = null!;

    private readonly List<SkillSlotWidget> _skillSlots = new();

    // Contextual Forge/NPC prompts, Quest Tracker & Toasts
    private PanelContainer _questTrackerPanel = null!;
    private RichTextLabel _questTrackerText = null!;
    private PanelContainer _forgePromptPanel = null!;
    private Button _forgePromptButton = null!;
    private PanelContainer _npcPromptPanel = null!;
    private Button _npcPromptButton = null!;
    private NpcDefinition? _nearbyNpc;
    private VBoxContainer _toastContainer = null!;
    private readonly List<ToastEntry> _activeToasts = new();

    private CharacterClassType? _cachedSkillClass;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        BuildLayout();
        SubscribeEvents();
        RefreshAll();
        RefreshDeviceGlyphs();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        UnsubscribeEvents();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        float dt = (float)delta;
        UpdatePauseBanner();
        UpdateZoneAndCompass();
        UpdateBossBar();
        UpdateSkillCooldowns();
        UpdateContextualForgePrompt();
        UpdateToasts(dt);
    }

    /// <summary>
    /// Refreshes all HUD readouts from <see cref="GameSession.Instance"/>.
    /// </summary>
    public void RefreshAll()
    {
        if (_xpBar is null)
        {
            return;
        }

        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;

        if (session is null || character is null)
        {
            _bossPanel.Visible = false;
            _forgePromptPanel.Visible = false;
            return;
        }

        ComputedCharacterStats stats = session.Stats;
        bool isWarrior = character.ClassType == CharacterClassType.Warrior;

        // Objective banner
        _objectiveLabel.Text = character.GateTrialCompleted
            ? "Gate Unsealed — Beyond the Wall Awaits!"
            : "Act I: Lapland Frontier — Reach Lv 20 & Defeat Vorna at the Routamuuri Gate";
        _objectiveLabel.AddThemeColorOverride(
            "font_color",
            character.GateTrialCompleted ? UiThemeHelper.GoldAccent : UiThemeHelper.PaleGoldText);

        // Unspent skill point hint on shortcut button
        RefreshShortcutLabels(character);

        // XP, Level, Gold, Potions
        long nextXp = Math.Max(1L, session.GetExperienceForNextLevel(character.Level));
        _levelLabel.Text = $"LV {character.Level}";
        if (character.Level >= 60)
        {
            _xpBar.MaxValue = 1.0;
            _xpBar.Value = 1.0;
            _xpTextLabel.Text = "MAX LEVEL";
        }
        else
        {
            _xpBar.MaxValue = nextXp;
            _xpBar.Value = Math.Clamp(character.Experience, 0L, nextXp);
            _xpTextLabel.Text = $"XP {character.Experience:N0} / {nextXp:N0}";
        }

        _goldLabel.Text = $"{character.Gold:N0} Gold";
        string potionGlyph = InputDeviceManager.Instance?.GetPromptGlyph("use_potion") ?? "[Q]";
        _potionButton.Text = $"{potionGlyph} Potion x{character.PotionCount}";
        _potionButton.Disabled = character.PotionCount <= 0;

        // Health bar
        float maxHp = Math.Max(1f, stats.MaxHealth);
        _healthBar.MaxValue = maxHp;
        _healthBar.Value = Math.Clamp(session.CurrentHealth, 0f, maxHp);
        _healthTitleLabel.Text = "LIFE";
        _healthValueLabel.Text = $"{Mathf.CeilToInt(session.CurrentHealth)} / {Mathf.RoundToInt(maxHp)}";

        // Resource bar (Fury vs Mana)
        float maxRes = Math.Max(1f, stats.MaxResource);
        _resourceBar.MaxValue = maxRes;
        _resourceBar.Value = Math.Clamp(session.CurrentResource, 0f, maxRes);
        _resourceTitleLabel.Text = isWarrior ? "FURY" : "MANA";
        _resourceValueLabel.Text = $"{Mathf.FloorToInt(session.CurrentResource)} / {Mathf.RoundToInt(maxRes)}";

        Color resourceColor = isWarrior ? UiThemeHelper.WarriorFuryAmber : UiThemeHelper.SorcererManaCyan;
        UiThemeHelper.ApplyProgressBarTheme(_resourceBar, resourceColor, borderColor: resourceColor, cornerRadius: 4);
        _resourceTitleLabel.AddThemeColorOverride("font_color", resourceColor);

        if (_cachedSkillClass != character.ClassType)
        {
            _cachedSkillClass = character.ClassType;
            RefreshSkillNames(character.ClassType);
        }
        RefreshSkillBarState(character);

        RefreshQuestTracker(character);
        UpdateBossBar();
    }

    private void BuildLayout()
    {
        BuildBossBar();
        BuildPauseBanner();
        BuildZoneObjectiveBanner();
        BuildQuestTrackerCard();
        BuildMinimapRadar();
        BuildBottomActionBar();
        BuildContextualForgePrompt();
        BuildToastFeed();
    }

    private void BuildQuestTrackerCard()
    {
        _questTrackerPanel = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Stop
        };
        _questTrackerPanel.SetAnchorsPreset(LayoutPreset.TopRight);
        _questTrackerPanel.OffsetLeft = -420f;
        _questTrackerPanel.OffsetRight = -18f;
        _questTrackerPanel.OffsetTop = 166f;
        _questTrackerPanel.OffsetBottom = 310f;
        _questTrackerPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.05f, 0.055f, 0.07f, 0.86f), UiThemeHelper.IronBorder, 1, 4, 12, 10));
        AddChild(_questTrackerPanel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        _questTrackerPanel.AddChild(vbox);

        var topRow = new HBoxContainer();
        vbox.AddChild(topRow);

        Label hdr = UiThemeHelper.CreateStyledLabel("ACTIVE QUEST", UiThemeHelper.GoldAccent, 11);
        hdr.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        topRow.AddChild(hdr);

        var pinBtn = new Button { Text = "📍 Guide", CustomMinimumSize = new Vector2(68f, 22f) };
        UiThemeHelper.ApplyButtonTheme(pinBtn, fontSize: 11);
        pinBtn.Pressed += () =>
        {
            CharacterSaveData? c = GameSession.Instance?.ActiveCharacter;
            if (QuestService.GetTrackedQuestGuidanceXZ(c) is { } gz)
            {
                WorldMapService.SetCustomWaypoint(gz);
                GameSession.Instance?.PostNotification("📍 Quest target pinned on Minimap & World Map!");
            }
        };
        topRow.AddChild(pinBtn);

        var journalBtn = new Button { Text = "[J] Log", CustomMinimumSize = new Vector2(58f, 22f) };
        UiThemeHelper.ApplyButtonTheme(journalBtn, fontSize: 11);
        journalBtn.Pressed += () => QuestsButtonPressed?.Invoke();
        topRow.AddChild(journalBtn);

        _questTrackerText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _questTrackerText.AddThemeFontSizeOverride("normal_font_size", 12);
        _questTrackerText.AddThemeFontSizeOverride("bold_font_size", 13);
        vbox.AddChild(_questTrackerText);
    }

    private void RefreshQuestTracker(CharacterSaveData character)
    {
        if (_questTrackerText is null)
        {
            return;
        }

        QuestService.EnsureInitialized(character);
        QuestDefinition? tracked = !string.IsNullOrWhiteSpace(character.TrackedQuestId)
            ? QuestCatalog.GetQuest(character.TrackedQuestId)
            : null;

        if (tracked is null || !QuestService.IsQuestActive(character, tracked.QuestId))
        {
            _questTrackerText.Text = "[color=#ffca45]! Speak to villagers in Rovakylä ([lb]E[rb]) or open [lb]J[rb] Quests to take on new tasks.[/color]";
            return;
        }

        bool ready = QuestService.AreAllObjectivesComplete(character, tracked);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"[b][color=#f0dcad]{UiThemeHelper.EscapeBbcode(tracked.Title)}[/color][/b]");

        if (ready)
        {
            NpcDefinition? npc = QuestCatalog.GetNpc(tracked.TurnInNpcId);
            sb.AppendLine($"[color=#5ee27a][b]★ Return to {UiThemeHelper.EscapeBbcode(npc?.DisplayName ?? "Villager")} ([lb]E[rb]) to claim reward![/b][/color]");
        }
        else
        {
            for (int i = 0; i < tracked.Objectives.Count; i++)
            {
                QuestObjectiveDefinition obj = tracked.Objectives[i];
                int cur = QuestService.GetObjectiveProgress(character, tracked.QuestId, i);
                bool done = cur >= obj.RequiredCount;
                string col = done ? "5ee27a" : "d0d8e8";
                string sym = done ? "✓" : "•";
                sb.AppendLine($"[color=#{col}]{sym} {UiThemeHelper.EscapeBbcode(obj.Description)} ({cur}/{obj.RequiredCount})[/color]");
            }
        }

        _questTrackerText.Text = sb.ToString();
    }

    private void BuildMinimapRadar()
    {
        var minimap = new MinimapWidget { Name = "MinimapWidget" };
        minimap.OpenFullMapRequested += () => MapButtonPressed?.Invoke();
        AddChild(minimap);
    }

    private void BuildPauseBanner()
    {
        var center = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        center.SetAnchorsPreset(LayoutPreset.TopWide);
        center.OffsetTop = 112f;
        center.OffsetBottom = 160f;
        AddChild(center);

        _pauseBannerPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _pauseBannerPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 2, 6, 22, 10));
        center.AddChild(_pauseBannerPanel);

        Label label = UiThemeHelper.CreateStyledLabel(
            "⏸ GAME PAUSED — Inspect Gear / Press [P] or Close Menu to Resume",
            UiThemeHelper.GoldAccent,
            16);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.MouseFilter = MouseFilterEnum.Ignore;
        _pauseBannerPanel.AddChild(label);
    }

    private void BuildBossBar()
    {
        var topCenter = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        topCenter.SetAnchorsPreset(LayoutPreset.TopWide);
        topCenter.OffsetTop = 18f;
        topCenter.OffsetBottom = 104f;
        AddChild(topCenter);

        _bossPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(680f, 70f),
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _bossPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.CrimsonHealthBright, 2, 4, 18, 10));
        topCenter.AddChild(_bossPanel);

        var vbox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        vbox.AddThemeConstantOverride("separation", 6);
        _bossPanel.AddChild(vbox);

        var titleRow = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        vbox.AddChild(titleRow);

        _bossNameLabel = UiThemeHelper.CreateStyledLabel("BOSS", UiThemeHelper.PaleGoldText, 18);
        _bossNameLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _bossNameLabel.MouseFilter = MouseFilterEnum.Ignore;
        titleRow.AddChild(_bossNameLabel);

        _bossPercentLabel = UiThemeHelper.CreateStyledLabel("100%", UiThemeHelper.CrimsonHealthBright, 15);
        _bossPercentLabel.MouseFilter = MouseFilterEnum.Ignore;
        titleRow.AddChild(_bossPercentLabel);

        _bossHealthBar = new ProgressBar
        {
            CustomMinimumSize = new Vector2(0f, 18f),
            ShowPercentage = false,
            MinValue = 0.0,
            MaxValue = 1.0,
            Value = 1.0,
            MouseFilter = MouseFilterEnum.Ignore
        };
        UiThemeHelper.ApplyProgressBarTheme(
            _bossHealthBar,
            UiThemeHelper.CrimsonHealthBright,
            borderColor: UiThemeHelper.BronzeBorder,
            cornerRadius: 3);
        vbox.AddChild(_bossHealthBar);
    }

    private void BuildZoneObjectiveBanner()
    {
        var topRight = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Stop
        };
        topRight.SetAnchorsPreset(LayoutPreset.TopRight);
        topRight.OffsetLeft = -590f;
        topRight.OffsetRight = -18f;
        topRight.OffsetTop = 18f;
        topRight.OffsetBottom = 156f;
        topRight.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.BronzeBorder, 1, 4, 14, 10));
        AddChild(topRight);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        topRight.AddChild(vbox);

        _zoneLocationLabel = UiThemeHelper.CreateStyledLabel(
            "Rovakylä Frontier Camp  •  Camp 0m  |  Gate 725m",
            UiThemeHelper.GoldAccent,
            13,
            wrap: true);
        vbox.AddChild(_zoneLocationLabel);

        _objectiveLabel = UiThemeHelper.CreateStyledLabel(
            "Act I: Lapland Frontier — Reach Lv 20 & Defeat Vorna at the Routamuuri Gate",
            UiThemeHelper.PaleGoldText,
            12,
            wrap: true);
        vbox.AddChild(_objectiveLabel);

        var shortcutRow = new HBoxContainer();
        shortcutRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(shortcutRow);

        _charShortcutButton = new Button
        {
            Text = "[C] Character",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyButtonTheme(_charShortcutButton, fontSize: 12);
        _charShortcutButton.Pressed += () => CharacterButtonPressed?.Invoke();
        shortcutRow.AddChild(_charShortcutButton);

        _skillsShortcutButton = new Button
        {
            Text = "[K] Skills",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyButtonTheme(_skillsShortcutButton, fontSize: 12);
        _skillsShortcutButton.Pressed += () => SkillsButtonPressed?.Invoke();
        shortcutRow.AddChild(_skillsShortcutButton);

        _forgeShortcutButton = new Button
        {
            Text = "[F] Forge",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyButtonTheme(_forgeShortcutButton, fontSize: 12);
        _forgeShortcutButton.Pressed += () => ForgeButtonPressed?.Invoke();
        shortcutRow.AddChild(_forgeShortcutButton);

        var questsShortcutBtn = new Button
        {
            Text = "[J] Quests",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyButtonTheme(questsShortcutBtn, fontSize: 12);
        questsShortcutBtn.Pressed += () => QuestsButtonPressed?.Invoke();
        shortcutRow.AddChild(questsShortcutBtn);

        var mapShortcutBtn = new Button
        {
            Text = "[M] Map",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyButtonTheme(mapShortcutBtn, fontSize: 12);
        mapShortcutBtn.Pressed += () => MapButtonPressed?.Invoke();
        shortcutRow.AddChild(mapShortcutBtn);

        _pauseShortcutButton = new Button
        {
            Text = "[P] Pause",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyButtonTheme(_pauseShortcutButton, fontSize: 12);
        _pauseShortcutButton.Pressed += () => GameUiRoot.Instance?.ToggleManualPause();
        shortcutRow.AddChild(_pauseShortcutButton);

        _menuShortcutButton = new Button
        {
            Text = "[Esc] Menu",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyButtonTheme(_menuShortcutButton, fontSize: 12);
        _menuShortcutButton.Pressed += () => GameUiRoot.Instance?.ToggleSystemMenu();
        shortcutRow.AddChild(_menuShortcutButton);
    }

    private void BuildBottomActionBar()
    {
        var bottomCenter = new Control
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        bottomCenter.SetAnchorsPreset(LayoutPreset.BottomWide);
        bottomCenter.OffsetTop = -172f;
        bottomCenter.OffsetBottom = -16f;
        AddChild(bottomCenter);

        var centerWrapper = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        centerWrapper.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bottomCenter.AddChild(centerWrapper);

        var barPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(960f, 144f),
            MouseFilter = MouseFilterEnum.Stop
        };
        barPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.BronzeBorder, 2, 6, 16, 10));
        centerWrapper.AddChild(barPanel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 8);
        barPanel.AddChild(rootVBox);

        // Top strip: Level | XP bar | Gold | Potion
        var topStrip = new HBoxContainer();
        topStrip.AddThemeConstantOverride("separation", 12);
        rootVBox.AddChild(topStrip);

        _levelLabel = UiThemeHelper.CreateStyledLabel("LV 1", UiThemeHelper.GoldAccent, 15);
        _levelLabel.CustomMinimumSize = new Vector2(64f, 0f);
        topStrip.AddChild(_levelLabel);

        var xpStack = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 20f)
        };
        topStrip.AddChild(xpStack);

        _xpBar = new ProgressBar
        {
            ShowPercentage = false,
            MinValue = 0.0,
            MaxValue = 100.0,
            Value = 0.0
        };
        _xpBar.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        UiThemeHelper.ApplyProgressBarTheme(_xpBar, UiThemeHelper.XpGold, borderColor: UiThemeHelper.BronzeBorder, cornerRadius: 3);
        xpStack.AddChild(_xpBar);

        _xpTextLabel = UiThemeHelper.CreateStyledLabel("XP 0 / 100", UiThemeHelper.PaleGoldText, 12);
        _xpTextLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _xpTextLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        xpStack.AddChild(_xpTextLabel);

        _goldLabel = UiThemeHelper.CreateStyledLabel("0 Gold", UiThemeHelper.GoldAccent, 14);
        _goldLabel.CustomMinimumSize = new Vector2(105f, 0f);
        _goldLabel.HorizontalAlignment = HorizontalAlignment.Right;
        topStrip.AddChild(_goldLabel);

        _potionButton = new Button
        {
            Text = "[Q] Potion x3",
            CustomMinimumSize = new Vector2(138f, 28f)
        };
        UiThemeHelper.ApplyButtonTheme(_potionButton, isPrimary: false, fontSize: 13);
        _potionButton.Pressed += () => GameSession.Instance?.TryUsePotion();
        topStrip.AddChild(_potionButton);

        // Main row: Life | 6 Skill Slots | Fury/Mana
        var mainRow = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        mainRow.AddThemeConstantOverride("separation", 14);
        rootVBox.AddChild(mainRow);

        // Left: Life bar
        mainRow.AddChild(BuildVitalColumn(
            title: "LIFE",
            titleColor: UiThemeHelper.CrimsonHealthBright,
            fillColor: UiThemeHelper.CrimsonHealth,
            out _healthBar,
            out _healthTitleLabel,
            out _healthValueLabel));

        // Center: 6 Skill Slots
        var skillsRow = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        skillsRow.AddThemeConstantOverride("separation", 8);
        mainRow.AddChild(skillsRow);

        foreach (string actionName in SkillActions)
        {
            SkillSlotWidget widget = CreateSkillSlotWidget(actionName);
            string capturedAction = actionName;
            widget.Frame.GuiInput += (@event) =>
            {
                if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                {
                    CharacterSaveData? c = GameSession.Instance?.ActiveCharacter;
                    if (SkillTreeCatalog.GetAllocatedActionSkillRank(c, capturedAction) <= 0)
                    {
                        SkillsButtonPressed?.Invoke();
                    }
                }
            };
            _skillSlots.Add(widget);
            skillsRow.AddChild(widget.Frame);
        }

        // Right: Resource bar
        mainRow.AddChild(BuildVitalColumn(
            title: "FURY",
            titleColor: UiThemeHelper.WarriorFuryAmber,
            fillColor: UiThemeHelper.WarriorFuryAmber,
            out _resourceBar,
            out _resourceTitleLabel,
            out _resourceValueLabel));
    }

    private static Control BuildVitalColumn(
        string title,
        Color titleColor,
        Color fillColor,
        out ProgressBar bar,
        out Label titleLabel,
        out Label valueLabel)
    {
        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(170f, 82f)
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 10, 8));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 4);
        panel.AddChild(vbox);

        titleLabel = UiThemeHelper.CreateStyledLabel(title, titleColor, 13);
        titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(titleLabel);

        bar = new ProgressBar
        {
            CustomMinimumSize = new Vector2(0f, 24f),
            ShowPercentage = false,
            MinValue = 0.0,
            MaxValue = 100.0,
            Value = 100.0
        };
        UiThemeHelper.ApplyProgressBarTheme(bar, fillColor, borderColor: fillColor, cornerRadius: 4);
        vbox.AddChild(bar);

        valueLabel = UiThemeHelper.CreateStyledLabel("100 / 100", UiThemeHelper.ParchmentText, 13);
        valueLabel.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(valueLabel);

        return panel;
    }

    private static SkillSlotWidget CreateSkillSlotWidget(string actionName)
    {
        var frame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(88f, 84f)
        };
        bool isCore = string.Equals(actionName, "skill_core", StringComparison.Ordinal);
        frame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(
                UiThemeHelper.CardBg,
                isCore ? UiThemeHelper.GoldAccent : UiThemeHelper.BronzeBorder,
                isCore ? 2 : 1,
                4,
                5,
                5));

        var overlayRoot = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        frame.AddChild(overlayRoot);

        var cooldownFill = new ColorRect
        {
            Color = new Color(0.02f, 0.025f, 0.04f, 0.80f),
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        cooldownFill.SetAnchorsPreset(LayoutPreset.BottomWide);
        overlayRoot.AddChild(cooldownFill);

        var vbox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        vbox.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        vbox.AddThemeConstantOverride("separation", 2);
        overlayRoot.AddChild(vbox);

        var nameLabel = new Label
        {
            Text = actionName,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        nameLabel.AddThemeColorOverride("font_color", UiThemeHelper.ParchmentText);
        nameLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(nameLabel);

        var glyphLabel = new Label
        {
            Text = "[?]",
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        glyphLabel.AddThemeColorOverride("font_color", UiThemeHelper.GoldAccent);
        glyphLabel.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(glyphLabel);

        var cooldownLabel = new Label
        {
            Text = string.Empty,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        cooldownLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        cooldownLabel.AddThemeColorOverride("font_color", UiThemeHelper.PaleGoldText);
        cooldownLabel.AddThemeFontSizeOverride("font_size", 17);
        overlayRoot.AddChild(cooldownLabel);

        return new SkillSlotWidget
        {
            ActionName = actionName,
            Frame = frame,
            NameLabel = nameLabel,
            CooldownFill = cooldownFill,
            CooldownLabel = cooldownLabel,
            GlyphLabel = glyphLabel
        };
    }

    private void BuildContextualForgePrompt()
    {
        var promptAnchor = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        promptAnchor.SetAnchorsPreset(LayoutPreset.BottomWide);
        promptAnchor.OffsetTop = -224f;
        promptAnchor.OffsetBottom = -178f;
        AddChild(promptAnchor);

        var promptRow = new HBoxContainer();
        promptRow.AddThemeConstantOverride("separation", 12);
        promptAnchor.AddChild(promptRow);

        _npcPromptPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop
        };
        _npcPromptPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, new Color(0.50f, 0.94f, 0.58f), 2, 4, 14, 6));
        promptRow.AddChild(_npcPromptPanel);

        _npcPromptButton = new Button
        {
            Text = "Press [E] — Talk to Villager"
        };
        UiThemeHelper.ApplyButtonTheme(_npcPromptButton, isPrimary: true, fontSize: 15);
        _npcPromptButton.Pressed += () =>
        {
            if (_nearbyNpc is not null)
            {
                NpcInteractPressed?.Invoke(_nearbyNpc);
            }
        };
        _npcPromptPanel.AddChild(_npcPromptButton);

        _forgePromptPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop
        };
        _forgePromptPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 2, 4, 14, 6));
        promptRow.AddChild(_forgePromptPanel);

        _forgePromptButton = new Button
        {
            Text = "Press [F] — Open Rovakylä Blacksmith Forge"
        };
        UiThemeHelper.ApplyButtonTheme(_forgePromptButton, isPrimary: true, fontSize: 15);
        _forgePromptButton.Pressed += () => ForgeButtonPressed?.Invoke();
        _forgePromptPanel.AddChild(_forgePromptButton);
    }

    private void BuildToastFeed()
    {
        var toastAnchor = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        toastAnchor.SetAnchorsPreset(LayoutPreset.TopWide);
        toastAnchor.OffsetTop = 114f;
        toastAnchor.OffsetBottom = 300f;
        AddChild(toastAnchor);

        _toastContainer = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(540f, 0f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _toastContainer.AddThemeConstantOverride("separation", 6);
        toastAnchor.AddChild(_toastContainer);
    }

    private void SubscribeEvents()
    {
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted += RefreshAll;
            session.StatsOrVitalsChanged += RefreshAll;
            session.InventoryOrEquipmentChanged += RefreshAll;
            session.SkillTreeChanged += RefreshAll;
            session.NotificationPosted += OnNotificationPosted;
        }

        QuestService.QuestsUpdated += RefreshAll;

        if (InputDeviceManager.Instance is { } input)
        {
            input.DeviceChanged += OnDeviceChanged;
        }
    }

    private void UnsubscribeEvents()
    {
        QuestService.QuestsUpdated -= RefreshAll;

        if (GameSession.Instance is { } session)
        {
            session.SessionStarted -= RefreshAll;
            session.StatsOrVitalsChanged -= RefreshAll;
            session.InventoryOrEquipmentChanged -= RefreshAll;
            session.SkillTreeChanged -= RefreshAll;
            session.NotificationPosted -= OnNotificationPosted;
        }

        if (InputDeviceManager.Instance is { } input)
        {
            input.DeviceChanged -= OnDeviceChanged;
        }
    }

    private void OnDeviceChanged(InputDeviceType _)
    {
        RefreshDeviceGlyphs();
        RefreshAll();
    }

    private void RefreshDeviceGlyphs()
    {
        InputDeviceManager? input = InputDeviceManager.Instance;
        foreach (SkillSlotWidget slot in _skillSlots)
        {
            slot.GlyphLabel.Text = input?.GetPromptGlyph(slot.ActionName) ?? $"[{slot.ActionName}]";
        }

        if (GameSession.Instance?.ActiveCharacter is { } character)
        {
            RefreshShortcutLabels(character);
        }
    }

    private void RefreshShortcutLabels(CharacterSaveData character)
    {
        InputDeviceManager? input = InputDeviceManager.Instance;
        string charGlyph = input?.GetPromptGlyph("toggle_character") ?? "[C]";
        string skillGlyph = input?.GetPromptGlyph("toggle_skills") ?? "[K]";

        _charShortcutButton.Text = $"{charGlyph} Character";
        _skillsShortcutButton.Text = character.UnspentSkillPoints > 0
            ? $"{skillGlyph} Skills (+{character.UnspentSkillPoints})"
            : $"{skillGlyph} Skills";

        if (character.UnspentSkillPoints > 0)
        {
            UiThemeHelper.ApplyButtonTheme(_skillsShortcutButton, isPrimary: true, fontSize: 12);
        }
        else
        {
            UiThemeHelper.ApplyButtonTheme(_skillsShortcutButton, isPrimary: false, fontSize: 12);
        }
    }

    private void RefreshSkillBarState(CharacterSaveData character)
    {
        foreach (SkillSlotWidget slot in _skillSlots)
        {
            SkillNodeDefinition? node = SkillTreeCatalog.GetNodeForActionSlot(character.ClassType, slot.ActionName);
            string displayName = node?.DisplayName ?? GetFallbackSkillName(character.ClassType, slot.ActionName);
            int rank = SkillTreeCatalog.GetAllocatedActionSkillRank(character, slot.ActionName);
            int maxRank = node?.MaxRank ?? 5;
            bool isCore = string.Equals(slot.ActionName, "skill_core", StringComparison.Ordinal);

            if (rank > 0)
            {
                slot.NameLabel.Text = $"{displayName}\nRk {rank}/{maxRank}";
                slot.NameLabel.AddThemeColorOverride("font_color", UiThemeHelper.ParchmentText);
                slot.GlyphLabel.AddThemeColorOverride("font_color", UiThemeHelper.GoldAccent);
                slot.Frame.TooltipText = $"{displayName} (Rank {rank}/{maxRank})";
                slot.Frame.AddThemeStyleboxOverride(
                    "panel",
                    UiThemeHelper.CreatePanelStyle(
                        UiThemeHelper.CardBg,
                        isCore ? UiThemeHelper.GoldAccent : UiThemeHelper.BronzeBorder,
                        isCore ? 2 : 1,
                        4,
                        5,
                        5));
            }
            else
            {
                int reqLv = node?.RequiredCharacterLevel ?? 2;
                bool canUnlockNow = node is not null && SkillTreeCatalog.CanAllocateNode(character, node.NodeId, out _);
                slot.NameLabel.Text = canUnlockNow
                    ? $"✨ {displayName}\n[K] Unlock"
                    : $"🔒 Lv {reqLv}\n{displayName}";
                slot.NameLabel.AddThemeColorOverride(
                    "font_color",
                    canUnlockNow ? UiThemeHelper.CraftedCyan : new Color(0.48f, 0.48f, 0.50f));
                slot.GlyphLabel.AddThemeColorOverride(
                    "font_color",
                    canUnlockNow ? UiThemeHelper.CraftedCyan : new Color(0.44f, 0.44f, 0.46f));
                slot.Frame.TooltipText = canUnlockNow
                    ? $"{displayName} is ready to unlock! Click or press [K] to learn."
                    : $"{displayName} — Unlocks in [K] Skill Tree at Level {reqLv}.";
                slot.Frame.AddThemeStyleboxOverride(
                    "panel",
                    UiThemeHelper.CreatePanelStyle(
                        UiThemeHelper.SlotEmptyBg,
                        canUnlockNow ? UiThemeHelper.CraftedCyan : UiThemeHelper.IronBorder,
                        1,
                        4,
                        5,
                        5));
            }
        }
    }

    private void RefreshSkillNames(CharacterClassType classType)
    {
        var slotNames = new Dictionary<string, string>(StringComparer.Ordinal);
        IReadOnlyList<SkillNodeDefinition> nodes = SkillTreeCatalog.GetNodesForClass(classType);
        foreach (SkillNodeDefinition node in nodes)
        {
            if (!string.IsNullOrWhiteSpace(node.ActionSlotBinding) && !slotNames.ContainsKey(node.ActionSlotBinding))
            {
                slotNames[node.ActionSlotBinding] = node.DisplayName;
            }
        }

        foreach (SkillSlotWidget slot in _skillSlots)
        {
            if (slotNames.TryGetValue(slot.ActionName, out string? catalogName))
            {
                slot.NameLabel.Text = catalogName;
            }
            else
            {
                slot.NameLabel.Text = GetFallbackSkillName(classType, slot.ActionName);
            }
        }
    }

    private static string GetFallbackSkillName(CharacterClassType classType, string actionName)
    {
        if (classType == CharacterClassType.Warrior)
        {
            return actionName switch
            {
                "skill_primary" => "Iron Bash",
                "skill_core" => "Hammer of Ancients",
                "skill_1" => "Rallying Warcry",
                "skill_2" => "Granite Skin",
                "skill_3" => "Fell Leap",
                "skill_4" => "Wrath of Kaleva",
                _ => actionName
            };
        }

        return actionName switch
        {
            "skill_primary" => "Spark Bolt",
            "skill_core" => "Chain Lightning",
            "skill_1" => "Frost-Mist Teleport",
            "skill_2" => "Permafrost Barrier",
            "skill_3" => "Blizzard",
            "skill_4" => "Tempest of Ukko",
            _ => actionName
        };
    }

    private void UpdateZoneAndCompass()
    {
        if (_zoneLocationLabel is null)
        {
            return;
        }

        PlayerController3D? player = PlayerController3D.Instance;
        if (player is null)
        {
            return;
        }

        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;
        Vector3 pos = player.GlobalPosition;
        string subZone = world?.GetSubZoneLabelAt(pos) ?? "Lapland Frontier";
        Vector3 town = world?.TownSpawnPoint ?? new Vector3(0f, 0f, 2f);
        Vector3 gate = world?.GateWorldPosition ?? new Vector3(0f, 0f, -725f);
        float campDist = new Vector2(pos.X - town.X, pos.Z - town.Z).Length();
        float gateDist = new Vector2(pos.X - gate.X, pos.Z - gate.Z).Length();

        string deathstoneSuffix = "";
        if (PlayerDeathstone3D.ActiveDeathstone is { } stone && IsInstanceValid(stone))
        {
            float stoneDist = new Vector2(pos.X - stone.GlobalPosition.X, pos.Z - stone.GlobalPosition.Z).Length();
            deathstoneSuffix = $"  |  ⚰ Deathstone {Mathf.RoundToInt(stoneDist)}m";
        }

        _zoneLocationLabel.Text = $"{subZone}  •  Camp {Mathf.RoundToInt(campDist)}m  |  Gate {Mathf.RoundToInt(gateDist)}m{deathstoneSuffix}";
    }

    private void UpdatePauseBanner()
    {
        bool paused = GameUiRoot.Instance?.IsWorldPaused == true;
        if (_pauseBannerPanel is not null)
        {
            _pauseBannerPanel.Visible = paused;
        }

        if (_pauseShortcutButton is not null)
        {
            string desiredText = paused ? "[P] Resume" : "[P] Pause";
            if (!string.Equals(_pauseShortcutButton.Text, desiredText, StringComparison.Ordinal))
            {
                _pauseShortcutButton.Text = desiredText;
                UiThemeHelper.ApplyButtonTheme(_pauseShortcutButton, isPrimary: paused, fontSize: 12);
            }
        }
    }

    private void UpdateBossBar()
    {
        GameSession? session = GameSession.Instance;
        if (session is null || string.IsNullOrWhiteSpace(session.CurrentBossName))
        {
            _bossPanel.Visible = false;
            return;
        }

        _bossPanel.Visible = true;
        _bossNameLabel.Text = session.CurrentBossName;
        float ratio = Mathf.Clamp(session.CurrentBossHealthRatio, 0.0f, 1.0f);
        _bossHealthBar.Value = ratio;
        _bossPercentLabel.Text = $"{Mathf.RoundToInt(ratio * 100.0f)}%";
    }

    private void UpdateSkillCooldowns()
    {
        PlayerController3D? player = PlayerController3D.Instance;
        foreach (SkillSlotWidget slot in _skillSlots)
        {
            float remaining = player?.GetCooldownRemaining(slot.ActionName) ?? 0.0f;
            float duration = player?.GetCooldownDuration(slot.ActionName) ?? 0.0f;

            if (remaining > 0.05f)
            {
                float ratio = duration > 0.01f ? Mathf.Clamp(remaining / duration, 0.0f, 1.0f) : 1.0f;
                float slotHeight = slot.Frame.Size.Y > 0.0f ? slot.Frame.Size.Y - 10.0f : 74.0f;
                slot.CooldownFill.Visible = true;
                slot.CooldownFill.OffsetTop = -slotHeight * ratio;
                slot.CooldownLabel.Visible = true;
                slot.CooldownLabel.Text = remaining >= 10.0f
                    ? $"{Mathf.CeilToInt(remaining)}s"
                    : $"{remaining:0.0}s";
            }
            else
            {
                slot.CooldownFill.Visible = false;
                slot.CooldownLabel.Visible = false;
            }
        }
    }

    private void UpdateContextualForgePrompt()
    {
        PlayerController3D? player = PlayerController3D.Instance;
        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;

        bool nearForge = player is not null
            && world is not null
            && world.IsPlayerNearForge(player.GlobalPosition);
        _forgePromptPanel.Visible = nearForge;

        QuestNpc3D? npcNode = player is not null && world is not null
            ? world.FindNearestNpc(player.GlobalPosition)
            : null;

        if (npcNode is not null)
        {
            _nearbyNpc = npcNode.Definition;
            NpcQuestMarkerKind marker = npcNode.CurrentMarkerState;
            string badge = marker == NpcQuestMarkerKind.ReadyToTurnIn
                ? " ★ Claim Quest Reward!"
                : marker == NpcQuestMarkerKind.AvailableQuest
                    ? " ! New Quest"
                    : "";
            _npcPromptButton.Text = $"Press [E] — Talk to {npcNode.Definition.DisplayName}{badge}";
            _npcPromptPanel.Visible = true;
        }
        else
        {
            _nearbyNpc = null;
            _npcPromptPanel.Visible = false;
        }
    }

    private void OnNotificationPosted(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || _toastContainer is null)
        {
            return;
        }

        // Cap visible toasts at 4
        while (_activeToasts.Count >= 4)
        {
            ToastEntry oldest = _activeToasts[0];
            _activeToasts.RemoveAt(0);
            oldest.Panel.QueueFree();
        }

        var panel = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 1, 4, 14, 7));

        Label label = UiThemeHelper.CreateStyledLabel(text, UiThemeHelper.PaleGoldText, 14, wrap: true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.MouseFilter = MouseFilterEnum.Ignore;
        panel.AddChild(label);

        _toastContainer.AddChild(panel);
        _activeToasts.Add(new ToastEntry
        {
            Panel = panel,
            Label = label,
            RemainingSeconds = 3.6f
        });
    }

    private void UpdateToasts(float dt)
    {
        for (int i = _activeToasts.Count - 1; i >= 0; i--)
        {
            ToastEntry entry = _activeToasts[i];
            entry.RemainingSeconds -= dt;
            if (entry.RemainingSeconds <= 0.0f)
            {
                entry.Panel.QueueFree();
                _activeToasts.RemoveAt(i);
                continue;
            }

            if (entry.RemainingSeconds < 0.8f)
            {
                float alpha = Mathf.Clamp(entry.RemainingSeconds / 0.8f, 0.0f, 1.0f);
                entry.Panel.Modulate = new Color(1.0f, 1.0f, 1.0f, alpha);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Bootstrap;
using BeyondTheWall.Core.Input;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.Save;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Escape-triggered Nordic system pause &amp; settings menu organized into 4 tabs:
/// Menu (Front Page with Navigation + Loot Filter + Save/Exit), Camera &amp; World, Sound, and Controls.
/// </summary>
public partial class SystemPausePanel : Control
{
    private enum SettingsTab
    {
        Main = 0,
        Camera = 1,
        Sound = 2,
        Controls = 3
    }

    private sealed class KeybindRowWidgets
    {
        public KeybindRowWidgets(string actionName, Label nameLabel, Button bindButton)
        {
            ActionName = actionName;
            NameLabel = nameLabel;
            BindButton = bindButton;
        }

        public string ActionName { get; }
        public Label NameLabel { get; }
        public Button BindButton { get; }
    }

    /// <summary>
    /// Raised when the player chooses to resume gameplay or closes the menu.
    /// </summary>
    public event Action? ResumeRequested;

    /// <summary>
    /// Raised when the player saves and returns to the character select title overlay.
    /// </summary>
    public event Action? ReturnToCharacterSelectRequested;

    public event Action? OpenCharacterRequested;
    public event Action? OpenSkillsRequested;
    public event Action? OpenForgeRequested;
    public event Action? OpenQuestsRequested;
    public event Action? OpenMapRequested;
    public event Action? OpenLootFilterRequested;

    private SettingsTab _activeTab = SettingsTab.Main;

    private Button _tabMainButton = null!;
    private Button _tabCameraButton = null!;
    private Button _tabSoundButton = null!;
    private Button _tabControlsButton = null!;

    private Control _tabMainPage = null!;
    private Control _tabCameraPage = null!;
    private Control _tabSoundPage = null!;
    private Control _tabControlsPage = null!;

    private Button _charMenuButton = null!;
    private Button _skillsMenuButton = null!;
    private Button _mapMenuButton = null!;
    private Button _forgeMenuButton = null!;
    private Button _lootFilterButton = null!;
    private Button? _abandonRiftButton;

    private Button _displayWindowedButton = null!;
    private Button _displayBorderlessButton = null!;
    private Button _displayFullscreenButton = null!;
    private OptionButton _resolutionOption = null!;

    private Button _combatCamAssistButton = null!;
    private Button _lightAutoButton = null!;
    private Button _lightDayButton = null!;
    private Button _lightDuskButton = null!;
    private Button _lightNightButton = null!;
    private Button _detailPerfButton = null!;
    private Button _detailBalButton = null!;
    private Button _detailHighButton = null!;
    private HSlider _usvaMistSlider = null!;
    private Label _usvaMistValueLabel = null!;
    private HSlider _sensitivitySlider = null!;
    private Label _sensitivityValueLabel = null!;

    private HSlider _masterVolumeSlider = null!;
    private Label _masterVolumeValueLabel = null!;
    private HSlider _musicVolumeSlider = null!;
    private Label _musicVolumeValueLabel = null!;
    private HSlider _sfxVolumeSlider = null!;
    private Label _sfxVolumeValueLabel = null!;

    private Label _controlsStatusLabel = null!;
    private readonly List<KeybindRowWidgets> _keybindRows = new();
    private string? _capturingActionName;
    private ulong _captureStartFrame;

    /// <summary>
    /// True while the Controls tab is waiting for the user to press a key or mouse button.
    /// </summary>
    public bool IsCapturingKeybind => !string.IsNullOrWhiteSpace(_capturingActionName);

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        BuildLayout();
        if (InputDeviceManager.Instance is { } input)
        {
            input.BindingsChanged += OnBindingsChanged;
        }
        Refresh();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (InputDeviceManager.Instance is { } input)
        {
            input.BindingsChanged -= OnBindingsChanged;
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!Visible || !IsCapturingKeybind)
        {
            return;
        }

        if (Engine.GetProcessFrames() == _captureStartFrame)
        {
            return;
        }

        if (@event is InputEventKey keyEv)
        {
            if (!keyEv.Pressed || keyEv.Echo)
            {
                return;
            }

            if (keyEv.Keycode == Key.Escape)
            {
                _capturingActionName = null;
                SetControlsStatus("Rebinding cancelled.", UiThemeHelper.MutedText);
                RefreshControlsRows();
                GetViewport().SetInputAsHandled();
                return;
            }

            HandleCapturedBindingEvent(keyEv);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseButton mbEv && mbEv.Pressed)
        {
            HandleCapturedBindingEvent(mbEv);
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>
    /// Cancels any active keybinding capture prompt.
    /// </summary>
    public void CancelKeybindCapture()
    {
        if (!IsCapturingKeybind)
        {
            return;
        }

        _capturingActionName = null;
        SetControlsStatus("Click any binding to reassign. Duplicate keys are rejected.", UiThemeHelper.MutedText);
        RefreshControlsRows();
    }

    /// <summary>
    /// Resets the selected tab back to the front Menu tab (called when opening <c>[Esc]</c>).
    /// </summary>
    public void ResetToMainTab()
    {
        _capturingActionName = null;
        SelectTab(SettingsTab.Main);
        SetControlsStatus("Click any binding to reassign. Duplicate keys are rejected.", UiThemeHelper.MutedText);
    }

    /// <summary>
    /// Synchronizes UI controls across all tabs from active camera, world, audio, loot filter, and input state.
    /// </summary>
    public void Refresh()
    {
        if (_sensitivitySlider is null)
        {
            return;
        }

        float mult = Mathf.Clamp(ThirdPersonCameraRig.Instance?.MouseSensitivityMultiplier ?? 0.70f, 0.4f, 2.2f);
        _sensitivitySlider.SetValueNoSignal(mult);
        _sensitivityValueLabel.Text = $"{mult:0.00}x";

        float mist = Mathf.Clamp(LaplandWorldBuilder.Instance?.UsvaMistIntensity ?? 1.0f, 0f, 1.5f);
        _usvaMistSlider?.SetValueNoSignal(mist);
        if (_usvaMistValueLabel is not null)
        {
            _usvaMistValueLabel.Text = $"{Mathf.RoundToInt(mist * 100f)}%";
        }

        float masterVol = Mathf.Clamp(NordicAudioService.Instance?.MasterVolume ?? 0.76f, 0f, 1f);
        _masterVolumeSlider?.SetValueNoSignal(masterVol);
        if (_masterVolumeValueLabel is not null)
        {
            _masterVolumeValueLabel.Text = $"{Mathf.RoundToInt(masterVol * 100f)}%";
        }

        float musicVol = Mathf.Clamp(NordicAudioService.Instance?.MusicVolume ?? 1.0f, 0f, 1f);
        _musicVolumeSlider?.SetValueNoSignal(musicVol);
        if (_musicVolumeValueLabel is not null)
        {
            _musicVolumeValueLabel.Text = $"{Mathf.RoundToInt(musicVol * 100f)}%";
        }

        float sfxVol = Mathf.Clamp(NordicAudioService.Instance?.SfxVolume ?? 1.0f, 0f, 1f);
        _sfxVolumeSlider?.SetValueNoSignal(sfxVol);
        if (_sfxVolumeValueLabel is not null)
        {
            _sfxVolumeValueLabel.Text = $"{Mathf.RoundToInt(sfxVol * 100f)}%";
        }

        InputDeviceManager? inputMgr = InputDeviceManager.Instance;
        string charGlyph = inputMgr?.GetPromptGlyph("toggle_character") ?? "[C]";
        string skillGlyph = inputMgr?.GetPromptGlyph("toggle_skills") ?? "[K]";
        string mapGlyph = inputMgr?.GetPromptGlyph("toggle_map") ?? "[M]";

        if (_charMenuButton is not null)
        {
            _charMenuButton.Text = $"Character & Gear {charGlyph}";
        }

        if (_mapMenuButton is not null)
        {
            _mapMenuButton.Text = $"World Map {mapGlyph}";
        }

        int unspent = GameSession.Instance?.ActiveCharacter?.UnspentSkillPoints ?? 0;
        if (_skillsMenuButton is not null)
        {
            _skillsMenuButton.Text = unspent > 0
                ? $"Skill Tree {skillGlyph} (+{unspent} Pt!)"
                : $"Skill Tree {skillGlyph}";
            UiThemeHelper.ApplyButtonTheme(_skillsMenuButton, isPrimary: unspent > 0, fontSize: 14);
        }

        if (_forgeMenuButton is not null)
        {
            bool inTown = GameUiRoot.IsPlayerInTownForForge();
            _forgeMenuButton.Text = inTown ? "Blacksmith Forge [F]" : "Forge [F] (Town Only)";
            _forgeMenuButton.Disabled = !inTown;
            _forgeMenuButton.TooltipText = inTown
                ? "Open Seppä Ilmari's Blacksmith Forge."
                : "Return to Rovakylä Village to salvage or temper gear.";
        }

        if (_abandonRiftButton is not null)
        {
            _abandonRiftButton.Visible = ChallengeDungeonService.IsPlayerInsideDungeon;
            _abandonRiftButton.Text = ChallengeDungeonService.IsVictoryReturnReady
                ? "❖ Return from Challenge Rift → Rovakylä"
                : "⚑ Abandon Challenge Rift → Return to Rovakylä";
        }

        if (_lootFilterButton is not null)
        {
            LootFilterConfig filterCfg = LootFilterService.Config;
            _lootFilterButton.Text = filterCfg.Enabled
                ? $"✦ Loot Filter Settings (ON • {filterCfg.Rules.Count} Rule{(filterCfg.Rules.Count == 1 ? "" : "s")})"
                : "✦ Loot Filter Settings (OFF)";
            UiThemeHelper.ApplyButtonTheme(_lootFilterButton, isPrimary: filterCfg.Enabled, fontSize: 14);
        }

        RefreshDisplayControls();
        RefreshLightingButtons();
        RefreshCombatAssistButton();
        RefreshControlsRows();
        UpdateTabButtonHighlights();
    }

    private void OnBindingsChanged()
    {
        if (!IsCapturingKeybind)
        {
            RefreshControlsRows();
        }

        if (Visible)
        {
            InputDeviceManager? inputMgr = InputDeviceManager.Instance;
            if (_charMenuButton is not null)
            {
                _charMenuButton.Text = $"Character & Gear {inputMgr?.GetPromptGlyph("toggle_character") ?? "[C]"}";
            }
            if (_mapMenuButton is not null)
            {
                _mapMenuButton.Text = $"World Map {inputMgr?.GetPromptGlyph("toggle_map") ?? "[M]"}";
            }
            if (_skillsMenuButton is not null)
            {
                int unspent = GameSession.Instance?.ActiveCharacter?.UnspentSkillPoints ?? 0;
                string skillGlyph = inputMgr?.GetPromptGlyph("toggle_skills") ?? "[K]";
                _skillsMenuButton.Text = unspent > 0
                    ? $"Skill Tree {skillGlyph} (+{unspent} Pt!)"
                    : $"Skill Tree {skillGlyph}";
            }
        }
    }

    private void HandleCapturedBindingEvent(InputEvent captured)
    {
        if (string.IsNullOrWhiteSpace(_capturingActionName))
        {
            return;
        }

        string targetAction = _capturingActionName;
        _capturingActionName = null;

        InputDeviceManager? inputMgr = InputDeviceManager.Instance;
        if (inputMgr is null)
        {
            SetControlsStatus("Input manager unavailable.", UiThemeHelper.DangerRed);
            RefreshControlsRows();
            return;
        }

        if (inputMgr.TryRebindAction(targetAction, captured, out string errorMsg))
        {
            string displayName = inputMgr.GetActionDisplayName(targetAction);
            string newGlyph = inputMgr.GetPromptGlyph(targetAction, InputDeviceType.KeyboardMouse);
            SetControlsStatus($"✓ Bound {displayName} to {newGlyph}.", UiThemeHelper.SuccessGreen);
        }
        else
        {
            SetControlsStatus($"⚠ {errorMsg}", UiThemeHelper.DangerRed);
        }

        RefreshControlsRows();
    }

    private void SelectTab(SettingsTab tab)
    {
        _activeTab = tab;
        CancelKeybindCapture();

        if (_tabMainPage is not null)
        {
            _tabMainPage.Visible = tab == SettingsTab.Main;
        }
        if (_tabCameraPage is not null)
        {
            _tabCameraPage.Visible = tab == SettingsTab.Camera;
        }
        if (_tabSoundPage is not null)
        {
            _tabSoundPage.Visible = tab == SettingsTab.Sound;
        }
        if (_tabControlsPage is not null)
        {
            _tabControlsPage.Visible = tab == SettingsTab.Controls;
        }

        UpdateTabButtonHighlights();
    }

    private void UpdateTabButtonHighlights()
    {
        if (_tabMainButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_tabMainButton, isPrimary: _activeTab == SettingsTab.Main, fontSize: 13);
        }
        if (_tabCameraButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_tabCameraButton, isPrimary: _activeTab == SettingsTab.Camera, fontSize: 13);
        }
        if (_tabSoundButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_tabSoundButton, isPrimary: _activeTab == SettingsTab.Sound, fontSize: 13);
        }
        if (_tabControlsButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_tabControlsButton, isPrimary: _activeTab == SettingsTab.Controls, fontSize: 13);
        }
    }

    private void RefreshDisplayControls()
    {
        string mode = DisplaySettingsService.ActiveDisplayMode;
        if (_displayWindowedButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_displayWindowedButton, isPrimary: string.Equals(mode, "Windowed", StringComparison.Ordinal), fontSize: 12);
        }
        if (_displayBorderlessButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_displayBorderlessButton, isPrimary: string.Equals(mode, "Borderless", StringComparison.Ordinal), fontSize: 12);
        }
        if (_displayFullscreenButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_displayFullscreenButton, isPrimary: string.Equals(mode, "Fullscreen", StringComparison.Ordinal), fontSize: 12);
        }
        if (_resolutionOption is not null)
        {
            int idx = DisplaySettingsService.FindClosestResolutionIndex(
                DisplaySettingsService.ActiveWidth,
                DisplaySettingsService.ActiveHeight);
            if (_resolutionOption.Selected != idx)
            {
                _resolutionOption.Select(idx);
            }
        }
    }

    private void RefreshCombatAssistButton()
    {
        if (_combatCamAssistButton is null)
        {
            return;
        }

        bool enabled = ThirdPersonCameraRig.Instance?.CombatCameraAssistEnabled ?? true;
        _combatCamAssistButton.Text = enabled ? "✦ Combat Auto-Camera: ON" : "Combat Auto-Camera: OFF";
        UiThemeHelper.ApplyButtonTheme(_combatCamAssistButton, isPrimary: enabled, fontSize: 12);
    }

    private void RefreshLightingButtons()
    {
        LaplandLightingMode mode = LaplandWorldBuilder.Instance?.LightingMode ?? LaplandLightingMode.AutoCycle;
        if (_lightAutoButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_lightAutoButton, isPrimary: mode == LaplandLightingMode.AutoCycle, fontSize: 12);
        }
        if (_lightDayButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_lightDayButton, isPrimary: mode == LaplandLightingMode.NordicDaySun, fontSize: 12);
        }
        if (_lightDuskButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_lightDuskButton, isPrimary: mode == LaplandLightingMode.RuskaGoldenDusk, fontSize: 12);
        }
        if (_lightNightButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_lightNightButton, isPrimary: mode == LaplandLightingMode.MoonlitAuroraNight, fontSize: 12);
        }

        LaplandDetailPreset detail = LaplandWorldBuilder.Instance?.ActiveDetailPreset ?? LaplandDetailPreset.Balanced;
        if (_detailPerfButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_detailPerfButton, isPrimary: detail == LaplandDetailPreset.Performance, fontSize: 12);
        }
        if (_detailBalButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_detailBalButton, isPrimary: detail == LaplandDetailPreset.Balanced, fontSize: 12);
        }
        if (_detailHighButton is not null)
        {
            UiThemeHelper.ApplyButtonTheme(_detailHighButton, isPrimary: detail == LaplandDetailPreset.High, fontSize: 12);
        }
    }

    private void RefreshControlsRows()
    {
        InputDeviceManager? inputMgr = InputDeviceManager.Instance;
        foreach (KeybindRowWidgets row in _keybindRows)
        {
            row.NameLabel.Text = inputMgr?.GetActionDisplayName(row.ActionName) ?? row.ActionName;
            bool isCapturing = string.Equals(_capturingActionName, row.ActionName, StringComparison.Ordinal);
            if (isCapturing)
            {
                row.BindButton.Text = "Press Key / Mouse...";
                UiThemeHelper.ApplyButtonTheme(row.BindButton, isPrimary: true, fontSize: 12);
            }
            else
            {
                string glyph = inputMgr?.GetPromptGlyph(row.ActionName, InputDeviceType.KeyboardMouse) ?? "[?]";
                row.BindButton.Text = glyph;
                UiThemeHelper.ApplyButtonTheme(row.BindButton, isPrimary: false, fontSize: 13);
            }
        }
    }

    private void SetControlsStatus(string message, Color color)
    {
        if (_controlsStatusLabel is null)
        {
            return;
        }

        _controlsStatusLabel.Text = message;
        _controlsStatusLabel.AddThemeColorOverride("font_color", color);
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

        var center = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Stop
        };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(680f, 0f)
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.BronzeBorder, 2, 6, 24, 18));
        center.AddChild(panel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(rootVBox);

        Label titleLabel = UiThemeHelper.CreateSectionHeader("BEYOND THE WALL — SYSTEM & SETTINGS", 20);
        titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        rootVBox.AddChild(titleLabel);

        var pauseArtBanner = new FramedArtBannerControl
        {
            ArtResPath = UiThemeHelper.TitleKeyArtPath,
            FrameColor = UiThemeHelper.GoldAccent,
            BottomScrimFraction = 0.25f,
            CustomMinimumSize = new Vector2(0f, 68f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        rootVBox.AddChild(pauseArtBanner);

        // Horizontal Settings Tab Bar
        var tabBar = new HBoxContainer();
        tabBar.AddThemeConstantOverride("separation", 8);
        rootVBox.AddChild(tabBar);

        _tabMainButton = CreateTabButton("❖ Menu", SettingsTab.Main);
        _tabCameraButton = CreateTabButton("◎ Display & World", SettingsTab.Camera);
        _tabSoundButton = CreateTabButton("♪ Sound", SettingsTab.Sound);
        _tabControlsButton = CreateTabButton("⌨ Controls", SettingsTab.Controls);
        tabBar.AddChild(_tabMainButton);
        tabBar.AddChild(_tabCameraButton);
        tabBar.AddChild(_tabSoundButton);
        tabBar.AddChild(_tabControlsButton);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        BuildMainTab(rootVBox);
        BuildCameraTab(rootVBox);
        BuildSoundTab(rootVBox);
        BuildControlsTab(rootVBox);

        SelectTab(SettingsTab.Main);
    }

    private void BuildMainTab(VBoxContainer parent)
    {
        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation", 10);
        parent.AddChild(page);
        _tabMainPage = page;

        // 1. Resume Adventure ([Esc])
        var resumeButton = new Button
        {
            Text = "Resume Adventure ([Esc])",
            CustomMinimumSize = new Vector2(0f, 44f)
        };
        UiThemeHelper.ApplyButtonTheme(resumeButton, isPrimary: true, fontSize: 16);
        resumeButton.Pressed += () => ResumeRequested?.Invoke();
        page.AddChild(resumeButton);

        // 2. Hero & Frontier Navigation Panels
        var navCard = new PanelContainer();
        navCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.BronzeBorder, 1, 4, 14, 12));
        page.AddChild(navCard);

        var navVBox = new VBoxContainer();
        navVBox.AddThemeConstantOverride("separation", 8);
        navCard.AddChild(navVBox);

        navVBox.AddChild(UiThemeHelper.CreateStyledLabel(
            "HERO & FRONTIER PANELS  (Also accessible anytime via Hotkeys)",
            UiThemeHelper.GoldAccent,
            12));

        var navRow1 = new HBoxContainer();
        navRow1.AddThemeConstantOverride("separation", 8);
        navVBox.AddChild(navRow1);

        _charMenuButton = CreateNavButton("Character & Gear [C]", () => OpenCharacterRequested?.Invoke());
        navRow1.AddChild(_charMenuButton);

        _skillsMenuButton = CreateNavButton("Skill Tree [K]", () => OpenSkillsRequested?.Invoke());
        navRow1.AddChild(_skillsMenuButton);

        var questsBtn = CreateNavButton("Quest Journal [J]", () => OpenQuestsRequested?.Invoke());
        navRow1.AddChild(questsBtn);

        var navRow2 = new HBoxContainer();
        navRow2.AddThemeConstantOverride("separation", 8);
        navVBox.AddChild(navRow2);

        _mapMenuButton = CreateNavButton("World Map [M]", () => OpenMapRequested?.Invoke());
        navRow2.AddChild(_mapMenuButton);

        _forgeMenuButton = CreateNavButton("Blacksmith Forge [F]", () => OpenForgeRequested?.Invoke());
        navRow2.AddChild(_forgeMenuButton);

        // 3. Loot Filter right on the Front Page for instant access
        var filterCard = new PanelContainer();
        filterCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 10));
        page.AddChild(filterCard);

        var filterVBox = new VBoxContainer();
        filterVBox.AddThemeConstantOverride("separation", 6);
        filterCard.AddChild(filterVBox);

        filterVBox.AddChild(UiThemeHelper.CreateStyledLabel(
            "LOOT FILTER & GROUND DROPS",
            UiThemeHelper.PaleGoldText,
            12));

        _lootFilterButton = new Button
        {
            Text = "✦ Loot Filter Settings (OFF)",
            CustomMinimumSize = new Vector2(0f, 40f)
        };
        UiThemeHelper.ApplyButtonTheme(_lootFilterButton, fontSize: 14);
        _lootFilterButton.Pressed += () => OpenLootFilterRequested?.Invoke();
        filterVBox.AddChild(_lootFilterButton);

        // 4. Rift Abandon + Character Select + Save & Exit
        _abandonRiftButton = new Button
        {
            Text = "⚑ Abandon Challenge Rift → Return to Rovakylä",
            CustomMinimumSize = new Vector2(0f, 40f),
            Visible = ChallengeDungeonService.IsPlayerInsideDungeon
        };
        UiThemeHelper.ApplyButtonTheme(_abandonRiftButton, isDanger: true, fontSize: 14);
        _abandonRiftButton.Pressed += OnAbandonRiftPressed;
        page.AddChild(_abandonRiftButton);

        var charSelectButton = new Button
        {
            Text = "Save & Return to Character Select",
            CustomMinimumSize = new Vector2(0f, 40f)
        };
        UiThemeHelper.ApplyButtonTheme(charSelectButton, fontSize: 15);
        charSelectButton.Pressed += OnReturnToCharacterSelectPressed;
        page.AddChild(charSelectButton);

        page.AddChild(UiThemeHelper.CreateDivider());

        var exitButton = new Button
        {
            Text = "Save & Exit to Desktop",
            CustomMinimumSize = new Vector2(0f, 44f)
        };
        UiThemeHelper.ApplyButtonTheme(exitButton, isDanger: true, fontSize: 15);
        exitButton.AddThemeStyleboxOverride(
            "normal",
            UiThemeHelper.CreateButtonStyle(new Color(0.26f, 0.07f, 0.08f, 0.98f), UiThemeHelper.GoldAccent, 2));
        exitButton.Pressed += OnSaveAndExitPressed;
        page.AddChild(exitButton);
    }

    private void BuildCameraTab(VBoxContainer parent)
    {
        var page = new VBoxContainer { Visible = false };
        page.AddThemeConstantOverride("separation", 10);
        parent.AddChild(page);
        _tabCameraPage = page;

        var cameraCard = new PanelContainer();
        cameraCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 12));
        page.AddChild(cameraCard);

        var camVBox = new VBoxContainer();
        camVBox.AddThemeConstantOverride("separation", 10);
        cameraCard.AddChild(camVBox);

        camVBox.AddChild(UiThemeHelper.CreateStyledLabel("Display Mode & Resolution", UiThemeHelper.PaleGoldText, 14));

        var displayModeRow = new HBoxContainer();
        displayModeRow.AddThemeConstantOverride("separation", 8);
        camVBox.AddChild(displayModeRow);

        _displayWindowedButton = CreateDisplayModeButton("Windowed", "Windowed");
        _displayBorderlessButton = CreateDisplayModeButton("Borderless", "Borderless");
        _displayFullscreenButton = CreateDisplayModeButton("Fullscreen", "Fullscreen");
        displayModeRow.AddChild(_displayWindowedButton);
        displayModeRow.AddChild(_displayBorderlessButton);
        displayModeRow.AddChild(_displayFullscreenButton);

        var resRow = new HBoxContainer();
        resRow.AddThemeConstantOverride("separation", 10);
        camVBox.AddChild(resRow);

        Label resLabel = UiThemeHelper.CreateStyledLabel("Resolution", UiThemeHelper.ParchmentText, 13);
        resLabel.VerticalAlignment = VerticalAlignment.Center;
        resRow.AddChild(resLabel);

        _resolutionOption = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 34f)
        };
        foreach (DisplaySettingsService.ResolutionPreset preset in DisplaySettingsService.StandardResolutions)
        {
            _resolutionOption.AddItem(preset.Label);
        }
        UiThemeHelper.ApplyButtonTheme(_resolutionOption, fontSize: 12);
        _resolutionOption.ItemSelected += OnResolutionSelected;
        resRow.AddChild(_resolutionOption);

        camVBox.AddChild(UiThemeHelper.CreateDivider());
        camVBox.AddChild(UiThemeHelper.CreateStyledLabel("Camera Angle Presets", UiThemeHelper.PaleGoldText, 14));

        var presetsRow = new HBoxContainer();
        presetsRow.AddThemeConstantOverride("separation", 8);
        camVBox.AddChild(presetsRow);

        presetsRow.AddChild(CreatePresetButton("High Tactical View", -52f, 15.0f));
        presetsRow.AddChild(CreatePresetButton("Balanced Third-Person", -35f, 11.0f));
        presetsRow.AddChild(CreatePresetButton("Close Action View", -20f, 6.8f));

        var assistRow = new HBoxContainer();
        assistRow.AddThemeConstantOverride("separation", 10);
        camVBox.AddChild(assistRow);

        _combatCamAssistButton = new Button
        {
            CustomMinimumSize = new Vector2(215f, 34f)
        };
        _combatCamAssistButton.Pressed += () =>
        {
            if (ThirdPersonCameraRig.Instance is { } rig)
            {
                rig.CombatCameraAssistEnabled = !rig.CombatCameraAssistEnabled;
            }
            RefreshCombatAssistButton();
            PersistUserSettings();
        };
        assistRow.AddChild(_combatCamAssistButton);

        Label assistHint = UiThemeHelper.CreateStyledLabel(
            "Turns gently toward attackers • [Tab] / Middle-Click to Lock",
            UiThemeHelper.MutedText,
            12,
            wrap: true);
        assistHint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        assistHint.VerticalAlignment = VerticalAlignment.Center;
        assistRow.AddChild(assistHint);

        var sensHeaderRow = new HBoxContainer();
        sensHeaderRow.AddThemeConstantOverride("separation", 10);
        camVBox.AddChild(sensHeaderRow);

        Label sensLabel = UiThemeHelper.CreateStyledLabel("Camera Mouse Sensitivity", UiThemeHelper.ParchmentText, 13);
        sensLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        sensHeaderRow.AddChild(sensLabel);

        _sensitivityValueLabel = UiThemeHelper.CreateStyledLabel("0.70x", UiThemeHelper.GoldAccent, 13);
        sensHeaderRow.AddChild(_sensitivityValueLabel);

        _sensitivitySlider = new HSlider
        {
            MinValue = 0.4,
            MaxValue = 2.2,
            Step = 0.05,
            Value = 0.70,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 22f)
        };
        _sensitivitySlider.ValueChanged += OnSensitivityChanged;
        camVBox.AddChild(_sensitivitySlider);

        camVBox.AddChild(UiThemeHelper.CreateDivider());
        camVBox.AddChild(UiThemeHelper.CreateStyledLabel("Lapland Sky & Sun / Moon Lighting", UiThemeHelper.PaleGoldText, 14));

        var lightRow = new HBoxContainer();
        lightRow.AddThemeConstantOverride("separation", 8);
        camVBox.AddChild(lightRow);

        _lightAutoButton = CreateLightingButton("• Auto Cycle", LaplandLightingMode.AutoCycle);
        _lightDayButton = CreateLightingButton("☀ Nordic Sun", LaplandLightingMode.NordicDaySun);
        _lightDuskButton = CreateLightingButton("★ Ruska Dusk", LaplandLightingMode.RuskaGoldenDusk);
        _lightNightButton = CreateLightingButton("❖ Moonlit Night", LaplandLightingMode.MoonlitAuroraNight);
        lightRow.AddChild(_lightAutoButton);
        lightRow.AddChild(_lightDayButton);
        lightRow.AddChild(_lightDuskButton);
        lightRow.AddChild(_lightNightButton);

        camVBox.AddChild(UiThemeHelper.CreateStyledLabel("Distance Detail (LOD & Shadow Range)", UiThemeHelper.PaleGoldText, 14));

        var detailRow = new HBoxContainer();
        detailRow.AddThemeConstantOverride("separation", 8);
        camVBox.AddChild(detailRow);

        _detailPerfButton = CreateDetailButton("⚡ Performance", LaplandDetailPreset.Performance);
        _detailBalButton = CreateDetailButton("✦ Balanced", LaplandDetailPreset.Balanced);
        _detailHighButton = CreateDetailButton("★ High Detail", LaplandDetailPreset.High);
        detailRow.AddChild(_detailPerfButton);
        detailRow.AddChild(_detailBalButton);
        detailRow.AddChild(_detailHighButton);

        var mistHeaderRow = new HBoxContainer();
        mistHeaderRow.AddThemeConstantOverride("separation", 10);
        camVBox.AddChild(mistHeaderRow);

        Label mistLabel = UiThemeHelper.CreateStyledLabel("Lapland Usva (Low Ground Mist)", UiThemeHelper.ParchmentText, 13);
        mistLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        mistHeaderRow.AddChild(mistLabel);

        _usvaMistValueLabel = UiThemeHelper.CreateStyledLabel("125%", UiThemeHelper.GoldAccent, 13);
        mistHeaderRow.AddChild(_usvaMistValueLabel);

        _usvaMistSlider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 1.5,
            Step = 0.05,
            Value = 1.25,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 22f)
        };
        _usvaMistSlider.ValueChanged += val =>
        {
            float m = (float)val;
            LaplandWorldBuilder.Instance?.SetUsvaMistIntensity(m);
            _usvaMistValueLabel.Text = $"{Mathf.RoundToInt(m * 100f)}%";
            PersistUserSettings();
        };
        camVBox.AddChild(_usvaMistSlider);
    }

    private void BuildSoundTab(VBoxContainer parent)
    {
        var page = new VBoxContainer { Visible = false };
        page.AddThemeConstantOverride("separation", 10);
        parent.AddChild(page);
        _tabSoundPage = page;

        var soundCard = new PanelContainer();
        soundCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 16, 14));
        page.AddChild(soundCard);

        var soundVBox = new VBoxContainer();
        soundVBox.AddThemeConstantOverride("separation", 12);
        soundCard.AddChild(soundVBox);

        soundVBox.AddChild(UiThemeHelper.CreateStyledLabel("NORDIC AUDIO MIXER", UiThemeHelper.PaleGoldText, 15));

        (_masterVolumeSlider, _masterVolumeValueLabel) = CreateVolumeSliderRow(
            soundVBox,
            "Master Volume",
            0.76f,
            val =>
            {
                if (NordicAudioService.Instance is { } audio)
                {
                    audio.MasterVolume = val;
                }
                PersistUserSettings();
            });

        (_musicVolumeSlider, _musicVolumeValueLabel) = CreateVolumeSliderRow(
            soundVBox,
            "Nordic Score & Zone Music",
            1.0f,
            val =>
            {
                if (NordicAudioService.Instance is { } audio)
                {
                    audio.MusicVolume = val;
                }
                PersistUserSettings();
            });

        (_sfxVolumeSlider, _sfxVolumeValueLabel) = CreateVolumeSliderRow(
            soundVBox,
            "Combat SFX, Ambient Wind & Hearth",
            1.0f,
            val =>
            {
                if (NordicAudioService.Instance is { } audio)
                {
                    audio.SfxVolume = val;
                }
                PersistUserSettings();
            });

        soundVBox.AddChild(UiThemeHelper.CreateDivider());

        var testBtn = new Button
        {
            Text = "♪ Test Sound Effect",
            CustomMinimumSize = new Vector2(0f, 38f)
        };
        UiThemeHelper.ApplyButtonTheme(testBtn, fontSize: 13);
        testBtn.Pressed += () => NordicAudioService.Play(NordicSfxKind.LootDropPing, 0.9f, 0.02f);
        soundVBox.AddChild(testBtn);
    }

    private void BuildControlsTab(VBoxContainer parent)
    {
        var page = new VBoxContainer { Visible = false };
        page.AddThemeConstantOverride("separation", 8);
        parent.AddChild(page);
        _tabControlsPage = page;

        var statusPanel = new PanelContainer();
        statusPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.BronzeBorder, 1, 4, 10, 8));
        page.AddChild(statusPanel);

        _controlsStatusLabel = UiThemeHelper.CreateStyledLabel(
            "Click any binding to reassign. Duplicate keys are rejected.",
            UiThemeHelper.MutedText,
            13,
            wrap: true);
        _controlsStatusLabel.HorizontalAlignment = HorizontalAlignment.Center;
        statusPanel.AddChild(_controlsStatusLabel);

        var listCard = new PanelContainer();
        listCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 12, 10));
        page.AddChild(listCard);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0f, 300f),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        listCard.AddChild(scroll);

        var rowsVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        rowsVBox.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(rowsVBox);

        string currentCat = string.Empty;
        foreach (RebindableActionInfo info in InputDeviceManager.RebindableActions)
        {
            if (!string.Equals(currentCat, info.Category, StringComparison.Ordinal))
            {
                currentCat = info.Category;
                string catHeader = currentCat switch
                {
                    "Skills" => "ACTIVE SKILLS & ABILITIES",
                    "Combat" => "COMBAT & MOVEMENT",
                    "Panels" => "UI PANELS",
                    _ => currentCat.ToUpperInvariant()
                };
                if (_keybindRows.Count > 0)
                {
                    rowsVBox.AddChild(UiThemeHelper.CreateDivider());
                }
                rowsVBox.AddChild(UiThemeHelper.CreateStyledLabel(catHeader, UiThemeHelper.GoldAccent, 12));
            }

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            rowsVBox.AddChild(row);

            Label actionLabel = UiThemeHelper.CreateStyledLabel(info.DefaultDisplayName, UiThemeHelper.ParchmentText, 13);
            actionLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            actionLabel.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(actionLabel);

            string capturedAction = info.ActionName;
            var bindBtn = new Button
            {
                Text = "[?]",
                CustomMinimumSize = new Vector2(180f, 32f)
            };
            UiThemeHelper.ApplyButtonTheme(bindBtn, fontSize: 13);
            bindBtn.Pressed += () => BeginRebindCapture(capturedAction);
            row.AddChild(bindBtn);

            _keybindRows.Add(new KeybindRowWidgets(capturedAction, actionLabel, bindBtn));
        }

        Label fixedHint = UiThemeHelper.CreateStyledLabel(
            "Fixed Keys: [WASD] Move • [E] Interact • [Tab] Lock Target • [F] Forge • [B] Stash • [V] Portal • [J] Quests • [Esc] Menu",
            UiThemeHelper.MutedText,
            11,
            wrap: true);
        fixedHint.HorizontalAlignment = HorizontalAlignment.Center;
        page.AddChild(fixedHint);

        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 10);
        page.AddChild(footerRow);

        var resetBtn = new Button
        {
            Text = "Reset Controls to Defaults",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 36f)
        };
        UiThemeHelper.ApplyButtonTheme(resetBtn, fontSize: 13);
        resetBtn.Pressed += () =>
        {
            _capturingActionName = null;
            InputDeviceManager.Instance?.ResetAllBindingsToDefaults();
            SetControlsStatus("✓ Controls restored to defaults.", UiThemeHelper.SuccessGreen);
            RefreshControlsRows();
        };
        footerRow.AddChild(resetBtn);

        var backMenuBtn = new Button
        {
            Text = "← Back to Menu",
            CustomMinimumSize = new Vector2(160f, 36f)
        };
        UiThemeHelper.ApplyButtonTheme(backMenuBtn, fontSize: 13);
        backMenuBtn.Pressed += () => SelectTab(SettingsTab.Main);
        footerRow.AddChild(backMenuBtn);
    }

    private void BeginRebindCapture(string actionName)
    {
        _capturingActionName = actionName;
        _captureStartFrame = Engine.GetProcessFrames();
        string displayName = InputDeviceManager.Instance?.GetActionDisplayName(actionName) ?? actionName;
        SetControlsStatus($"Listening for {displayName}: press any key or mouse button... ([Esc] to cancel)", UiThemeHelper.GoldAccent);
        RefreshControlsRows();
    }

    private Button CreateTabButton(string label, SettingsTab targetTab)
    {
        var button = new Button
        {
            Text = label,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 36f)
        };
        UiThemeHelper.ApplyButtonTheme(button, isPrimary: _activeTab == targetTab, fontSize: 13);
        button.Pressed += () => SelectTab(targetTab);
        return button;
    }

    private static (HSlider Slider, Label ValueLabel) CreateVolumeSliderRow(
        VBoxContainer container,
        string labelText,
        float initialValue,
        Action<float> onChanged)
    {
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 10);
        container.AddChild(headerRow);

        Label title = UiThemeHelper.CreateStyledLabel(labelText, UiThemeHelper.ParchmentText, 13);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(title);

        Label valueLabel = UiThemeHelper.CreateStyledLabel($"{Mathf.RoundToInt(initialValue * 100f)}%", UiThemeHelper.GoldAccent, 13);
        headerRow.AddChild(valueLabel);

        var slider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 1.0,
            Step = 0.02,
            Value = initialValue,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 22f)
        };
        slider.ValueChanged += val =>
        {
            float f = (float)val;
            onChanged(f);
            valueLabel.Text = $"{Mathf.RoundToInt(f * 100f)}%";
        };
        container.AddChild(slider);

        return (slider, valueLabel);
    }

    private static Button CreateNavButton(string label, Action onClick)
    {
        var button = new Button
        {
            Text = label,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 38f)
        };
        UiThemeHelper.ApplyButtonTheme(button, fontSize: 14);
        button.Pressed += onClick;
        return button;
    }

    private Button CreateDisplayModeButton(string label, string mode)
    {
        var button = new Button
        {
            Text = label,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(button, fontSize: 12);
        button.Pressed += () =>
        {
            DisplaySettingsService.ApplyDisplaySettings(
                GetViewport(),
                mode,
                DisplaySettingsService.ActiveWidth,
                DisplaySettingsService.ActiveHeight);
            RefreshDisplayControls();
            PersistUserSettings();
        };
        return button;
    }

    private void OnResolutionSelected(long index)
    {
        int idx = (int)index;
        if (idx < 0 || idx >= DisplaySettingsService.StandardResolutions.Length)
        {
            return;
        }

        DisplaySettingsService.ResolutionPreset preset = DisplaySettingsService.StandardResolutions[idx];
        DisplaySettingsService.ApplyDisplaySettings(
            GetViewport(),
            DisplaySettingsService.ActiveDisplayMode,
            preset.Width,
            preset.Height);
        RefreshDisplayControls();
        PersistUserSettings();
    }

    private Button CreateLightingButton(string label, LaplandLightingMode mode)
    {
        var button = new Button
        {
            Text = label,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(button, fontSize: 12);
        button.Pressed += () =>
        {
            LaplandWorldBuilder.Instance?.SetLightingMode(mode);
            RefreshLightingButtons();
            PersistUserSettings();
        };
        return button;
    }

    private Button CreateDetailButton(string label, LaplandDetailPreset preset)
    {
        var button = new Button
        {
            Text = label,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(button, fontSize: 12);
        button.Pressed += () =>
        {
            LaplandWorldBuilder.Instance?.ApplyDistanceDetailPreset(preset);
            RefreshLightingButtons();
            PersistUserSettings();
        };
        return button;
    }

    private static Button CreatePresetButton(string label, float pitchDegrees, float distance)
    {
        var button = new Button
        {
            Text = label,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 36f)
        };
        UiThemeHelper.ApplyButtonTheme(button, fontSize: 12);
        button.Pressed += () => ThirdPersonCameraRig.Instance?.ApplyCameraPreset(pitchDegrees, distance);
        return button;
    }

    private void OnSensitivityChanged(double value)
    {
        float mult = (float)value;
        if (ThirdPersonCameraRig.Instance is { } rig)
        {
            rig.MouseSensitivityMultiplier = mult;
        }

        _sensitivityValueLabel.Text = $"{mult:0.00}x";
        PersistUserSettings();
    }

    private static void PersistUserSettings()
    {
        var cfg = new UserSettingsConfig
        {
            DisplayMode = DisplaySettingsService.ActiveDisplayMode,
            ResolutionWidth = DisplaySettingsService.ActiveWidth,
            ResolutionHeight = DisplaySettingsService.ActiveHeight,
            DetailPreset = (LaplandWorldBuilder.Instance?.ActiveDetailPreset ?? LaplandDetailPreset.Balanced).ToString(),
            LightingMode = (LaplandWorldBuilder.Instance?.LightingMode ?? LaplandLightingMode.AutoCycle).ToString(),
            UsvaMistIntensity = LaplandWorldBuilder.Instance?.UsvaMistIntensity ?? 1.25f,
            CombatCameraAssistEnabled = ThirdPersonCameraRig.Instance?.CombatCameraAssistEnabled ?? true,
            MouseSensitivityMultiplier = ThirdPersonCameraRig.Instance?.MouseSensitivityMultiplier ?? 1.0f,
            MasterVolume = NordicAudioService.Instance?.MasterVolume ?? 0.76f,
            MusicVolume = NordicAudioService.Instance?.MusicVolume ?? 1.0f,
            SfxVolume = NordicAudioService.Instance?.SfxVolume ?? 1.0f,
        };
        SaveManager.Instance?.SaveUserSettings(cfg);
    }

    private void OnAbandonRiftPressed()
    {
        ChallengeDungeonService.AbandonRiftAndReturnToTown(out _);
        ResumeRequested?.Invoke();
    }

    private void OnReturnToCharacterSelectPressed()
    {
        GameSession.Instance?.SaveActiveCharacter();
        ReturnToCharacterSelectRequested?.Invoke();
    }

    private void OnSaveAndExitPressed()
    {
        GD.Print("[SystemMenu] Saving character & exiting to desktop.");
        if (GetTree() is { } tree)
        {
            tree.Paused = false;
        }
        GameSession.Instance?.SaveActiveCharacter();
        GetTree().Quit(0);
    }
}

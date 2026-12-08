using System;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Escape-triggered Nordic system pause menu offering camera angle presets,
/// mouse sensitivity adjustment, Rovakylä Camp recall, character select return,
/// and save-and-exit to desktop.
/// </summary>
public partial class SystemPausePanel : Control
{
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

    private Button _skillsMenuButton = null!;
    private Button _forgeMenuButton = null!;
    private Button _lootFilterButton = null!;
    private Button? _abandonRiftButton;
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
    private HSlider _sfxVolumeSlider = null!;
    private Label _sfxVolumeValueLabel = null!;

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        BuildLayout();
        Refresh();
    }

    /// <summary>
    /// Synchronizes UI controls such as camera mouse sensitivity from the active camera rig.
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

        float sfxVol = Mathf.Clamp(NordicAudioService.Instance?.MasterVolume ?? 0.72f, 0f, 1f);
        _sfxVolumeSlider?.SetValueNoSignal(sfxVol);
        if (_sfxVolumeValueLabel is not null)
        {
            _sfxVolumeValueLabel.Text = $"{Mathf.RoundToInt(sfxVol * 100f)}%";
        }

        int unspent = GameSession.Instance?.ActiveCharacter?.UnspentSkillPoints ?? 0;
        if (_skillsMenuButton is not null)
        {
            _skillsMenuButton.Text = unspent > 0
                ? $"Skill Tree [K] (+{unspent} Pt!)"
                : "Skill Tree [K]";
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
            UiThemeHelper.ApplyButtonTheme(_lootFilterButton, isPrimary: filterCfg.Enabled, fontSize: 13);
        }

        RefreshLightingButtons();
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
            CustomMinimumSize = new Vector2(640f, 0f)
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.BronzeBorder, 2, 6, 26, 20));
        center.AddChild(panel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 12);
        panel.AddChild(rootVBox);

        Label titleLabel = UiThemeHelper.CreateSectionHeader("BEYOND THE WALL — SYSTEM & HERO MENU", 20);
        titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        rootVBox.AddChild(titleLabel);

        var pauseArtBanner = new FramedArtBannerControl
        {
            ArtResPath = UiThemeHelper.TitleKeyArtPath,
            FrameColor = UiThemeHelper.GoldAccent,
            BottomScrimFraction = 0.25f,
            CustomMinimumSize = new Vector2(0f, 86f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        rootVBox.AddChild(pauseArtBanner);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        // 1. Resume Adventure ([Esc])
        var resumeButton = new Button
        {
            Text = "Resume Adventure ([Esc])",
            CustomMinimumSize = new Vector2(0f, 42f)
        };
        UiThemeHelper.ApplyButtonTheme(resumeButton, isPrimary: true, fontSize: 16);
        resumeButton.Pressed += () => ResumeRequested?.Invoke();
        rootVBox.AddChild(resumeButton);

        // 2. Full Hero & Frontier Navigation Menu (replaces cluttered HUD top-right buttons)
        var navCard = new PanelContainer();
        navCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.BronzeBorder, 1, 4, 14, 12));
        rootVBox.AddChild(navCard);

        var navVBox = new VBoxContainer();
        navVBox.AddThemeConstantOverride("separation", 8);
        navCard.AddChild(navVBox);

        navVBox.AddChild(UiThemeHelper.CreateStyledLabel(
            "HERO & FRONTIER PANELS  (Also accessible anytime via Keyboard Hotkeys)",
            UiThemeHelper.GoldAccent,
            12));

        var navRow1 = new HBoxContainer();
        navRow1.AddThemeConstantOverride("separation", 8);
        navVBox.AddChild(navRow1);

        var charBtn = CreateNavButton("Character & Gear [C]", () => OpenCharacterRequested?.Invoke());
        navRow1.AddChild(charBtn);

        _skillsMenuButton = CreateNavButton("Skill Tree [K]", () => OpenSkillsRequested?.Invoke());
        navRow1.AddChild(_skillsMenuButton);

        var questsBtn = CreateNavButton("Quest Journal [J]", () => OpenQuestsRequested?.Invoke());
        navRow1.AddChild(questsBtn);

        var navRow2 = new HBoxContainer();
        navRow2.AddThemeConstantOverride("separation", 8);
        navVBox.AddChild(navRow2);

        var mapBtn = CreateNavButton("World Map [M]", () => OpenMapRequested?.Invoke());
        navRow2.AddChild(mapBtn);

        _forgeMenuButton = CreateNavButton("Blacksmith Forge [F]", () => OpenForgeRequested?.Invoke());
        navRow2.AddChild(_forgeMenuButton);

        // 2. Camera Angle Presets & Sensitivity
        var cameraCard = new PanelContainer();
        cameraCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 12));
        rootVBox.AddChild(cameraCard);

        var camVBox = new VBoxContainer();
        camVBox.AddThemeConstantOverride("separation", 10);
        cameraCard.AddChild(camVBox);

        camVBox.AddChild(UiThemeHelper.CreateStyledLabel("Camera Angle Presets", UiThemeHelper.PaleGoldText, 14));

        var presetsRow = new HBoxContainer();
        presetsRow.AddThemeConstantOverride("separation", 8);
        camVBox.AddChild(presetsRow);

        presetsRow.AddChild(CreatePresetButton("High Tactical View", -52f, 15.0f));
        presetsRow.AddChild(CreatePresetButton("Balanced Third-Person", -35f, 11.0f));
        presetsRow.AddChild(CreatePresetButton("Close Action View", -20f, 6.8f));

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
        };
        camVBox.AddChild(_usvaMistSlider);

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

        var volHeaderRow = new HBoxContainer();
        volHeaderRow.AddThemeConstantOverride("separation", 10);
        camVBox.AddChild(volHeaderRow);

        Label volLabel = UiThemeHelper.CreateStyledLabel("Sound Effects Volume (SFX)", UiThemeHelper.ParchmentText, 13);
        volLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        volHeaderRow.AddChild(volLabel);

        _sfxVolumeValueLabel = UiThemeHelper.CreateStyledLabel("72%", UiThemeHelper.GoldAccent, 13);
        volHeaderRow.AddChild(_sfxVolumeValueLabel);

        _sfxVolumeSlider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 1.0,
            Step = 0.05,
            Value = 0.72,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 22f)
        };
        _sfxVolumeSlider.ValueChanged += val =>
        {
            float v = (float)val;
            if (NordicAudioService.Instance is { } audio)
            {
                audio.MasterVolume = v;
            }
            _sfxVolumeValueLabel.Text = $"{Mathf.RoundToInt(v * 100f)}%";
        };
        camVBox.AddChild(_sfxVolumeSlider);

        _lootFilterButton = new Button
        {
            Text = "✦ Loot Filter Settings (OFF)",
            CustomMinimumSize = new Vector2(0f, 36f)
        };
        UiThemeHelper.ApplyButtonTheme(_lootFilterButton, fontSize: 13);
        _lootFilterButton.Pressed += () => OpenLootFilterRequested?.Invoke();
        camVBox.AddChild(_lootFilterButton);

        // 3. Controls & Frontier Travel Quick Reference
        var keysCard = new PanelContainer();
        keysCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 12, 9));
        rootVBox.AddChild(keysCard);

        Label keysLabel = UiThemeHelper.CreateStyledLabel(
            "CONTROLS:  [WASD] Move  •  [Shift] Dodge / Reindeer Gallop  •  [Space] Jump  •  [R] Potion  •  [Z] Reindeer Mount\n" +
            "[E] Talk / Open Cache / Signpost / Portal  •  [B] Town Strongbox  •  [V] Town Portal  •  [F] Town Forge  •  [G] FPS Graph",
            UiThemeHelper.MutedText,
            11,
            wrap: true);
        keysLabel.HorizontalAlignment = HorizontalAlignment.Center;
        keysCard.AddChild(keysLabel);

        // 4a. Emergency Rift Retreat when inside an active Challenge Rift
        _abandonRiftButton = new Button
        {
            Text = "⚑ Abandon Challenge Rift → Return to Rovakylä",
            CustomMinimumSize = new Vector2(0f, 40f),
            Visible = ChallengeDungeonService.IsPlayerInsideDungeon
        };
        UiThemeHelper.ApplyButtonTheme(_abandonRiftButton, isDanger: true, fontSize: 14);
        _abandonRiftButton.Pressed += OnAbandonRiftPressed;
        rootVBox.AddChild(_abandonRiftButton);

        // 4b. Save & Return to Character Select
        var charSelectButton = new Button
        {
            Text = "Save & Return to Character Select",
            CustomMinimumSize = new Vector2(0f, 40f)
        };
        UiThemeHelper.ApplyButtonTheme(charSelectButton, fontSize: 15);
        charSelectButton.Pressed += OnReturnToCharacterSelectPressed;
        rootVBox.AddChild(charSelectButton);

        rootVBox.AddChild(UiThemeHelper.CreateDivider());

        // 5. Save & Exit to Desktop (crimson/gold)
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
        rootVBox.AddChild(exitButton);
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

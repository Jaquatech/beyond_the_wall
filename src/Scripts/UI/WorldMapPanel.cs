using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Enemies;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Full-screen interactive Cartographer's World Map &amp; Waystone Portal selector (<c>[M]</c>, <c>[V]</c>, or <c>[E]</c>
/// at Rovakylä's Waystone Portal Arch and Frontier Roadside Signposts).
/// Lets the player click any Portal, Roadside Signpost, Area Landmark, Runic Cache, Seita Shrine, or Corrupted Tower
/// directly on the map to read its area details in the side box, place waypoint pins, and portal between discovered waystones.
/// </summary>
public partial class WorldMapPanel : Control
{
    public event Action? CloseRequested;

    private enum SelectionKind
    {
        TownPortalHub,
        RoadsideSignpost,
        AreaPoi,
        WorldLandmark
    }

    private sealed record MapSelectableTarget(
        SelectionKind Kind,
        string Id,
        string Title,
        string SubtitleBracket,
        string Description,
        string ArtResPath,
        Vector2 WorldXZ,
        Color AccentColor,
        LaplandWorldBuilder.RoadsideSignpostInfo? LinkedSignpost,
        MapPoiDefinition? LinkedPoi,
        bool IsTownDestination);

    private Label _headerTitleLabel = null!;
    private Label _headerHintLabel = null!;
    private PanelContainer _portalModeBanner = null!;
    private Label _portalModeBannerLabel = null!;
    private FullMapCanvas _mapCanvas = null!;

    private VBoxContainer _overworldDirectorySection = null!;
    private Button _tabWaystonesBtn = null!;
    private Button _tabAreasBtn = null!;
    private VBoxContainer _directoryList = null!;

    private FramedArtBannerControl _poiPreviewBanner = null!;
    private RichTextLabel _poiDetailText = null!;
    private Button _portalTravelButton = null!;
    private Label _waypointStatusLabel = null!;
    private Button _pinSelectedButton = null!;
    private Button _clearWaypointButton = null!;

    private bool _showEnemies = true;
    private bool _showPoiLabels = true;
    private bool _showWaystonesDirectory = true;
    private bool _openedViaPortalInteraction;
    private LaplandWorldBuilder.RoadsideSignpostInfo? _originSignpost;
    private MapSelectableTarget? _selectedTarget;
    private MapSelectableTarget? _hoveredTarget;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        BuildLayout();
        WorldMapService.WaypointChanged += RefreshDetails;
        SelectDefaultTarget(forPortal: false, originSignpost: null);
        Refresh();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        WorldMapService.WaypointChanged -= RefreshDetails;
    }

    /// <summary>
    /// Opens the World Map in standard exploration mode (<c>[M]</c>), automatically enabling portal travel
    /// if the hero happens to be standing in Rovakylä Town or beside a Roadside Signpost.
    /// </summary>
    public void OpenStandardMap()
    {
        _openedViaPortalInteraction = false;
        _originSignpost = FindNearbyPlayerSignpost();
        bool atWaystone = IsPlayerAbleToUsePortal(out bool inTown, out _);
        _showWaystonesDirectory = atWaystone;
        if (_selectedTarget is null)
        {
            SelectDefaultTarget(forPortal: atWaystone && inTown, originSignpost: _originSignpost);
        }
        Refresh();
    }

    /// <summary>
    /// Opens the World Map directly in Waystone Portal Travel Mode (triggered by <c>[E]</c> / <c>[V]</c> at Rovakylä's
    /// Town Portal Arch or <c>[E]</c> at any wilderness Roadside Signpost).
    /// </summary>
    public void OpenForWaystonePortal(LaplandWorldBuilder.RoadsideSignpostInfo? fromSignpost = null)
    {
        _openedViaPortalInteraction = true;
        _originSignpost = fromSignpost ?? FindNearbyPlayerSignpost();
        _showWaystonesDirectory = true;

        if (_originSignpost is not null &&
            !_originSignpost.IsTownCrossroad &&
            GameSession.Instance?.ActiveCharacter is { } hero)
        {
            hero.DiscoveredSignpostIds ??= new List<string>();
            if (!hero.DiscoveredSignpostIds.Contains(_originSignpost.SignpostId))
            {
                hero.DiscoveredSignpostIds.Add(_originSignpost.SignpostId);
                GameSession.Instance.SaveActiveCharacter();
            }
        }

        SelectDefaultTarget(forPortal: true, originSignpost: _originSignpost);
        Refresh();
    }

    public void Refresh()
    {
        if (_poiDetailText is null)
        {
            return;
        }

        if (GameSession.Instance?.ActiveCharacter is { } hero && LaplandWorldBuilder.Instance is { } world)
        {
            world.SyncDiscoveredSignpostsFromFog(hero);
        }

        if (_selectedTarget is null)
        {
            SelectDefaultTarget(forPortal: _openedViaPortalInteraction, originSignpost: _originSignpost);
        }

        RebuildDirectoryList();
        RefreshDetails();
        _mapCanvas?.QueueRedraw();
    }

    private void SelectDefaultTarget(bool forPortal, LaplandWorldBuilder.RoadsideSignpostInfo? originSignpost)
    {
        List<MapSelectableTarget> waystones = BuildWaystoneTargets();
        if (originSignpost is not null && !originSignpost.IsTownCrossroad)
        {
            // Standing at a wilderness signpost -> pre-select Rovakylä Town Portal for 1-click return home (or pick another signpost on map!)
            _selectedTarget = waystones.Count > 0 ? waystones[0] : BuildAreaPoiTargets()[0];
            return;
        }

        if (forPortal && LaplandWorldBuilder.Instance is { } world && GameSession.Instance?.ActiveCharacter is { } hero)
        {
            world.SyncDiscoveredSignpostsFromFog(hero);
            // Standing at Rovakylä Town Portal -> pre-select furthest attuned frontier signpost!
            for (int i = waystones.Count - 1; i >= 1; i--)
            {
                if (waystones[i].LinkedSignpost is { } sign && world.IsSignpostDiscovered(hero, sign))
                {
                    _selectedTarget = waystones[i];
                    return;
                }
            }
        }

        _selectedTarget = waystones.Count > 0 ? waystones[0] : BuildAreaPoiTargets()[0];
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
        outerMargin.AddThemeConstantOverride("margin_left", 68);
        outerMargin.AddThemeConstantOverride("margin_right", 68);
        outerMargin.AddThemeConstantOverride("margin_top", 34);
        outerMargin.AddThemeConstantOverride("margin_bottom", 34);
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

        // Header
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 14);
        rootVBox.AddChild(headerRow);

        _headerTitleLabel = UiThemeHelper.CreateSectionHeader("WORLD MAP & WAYSTONE PORTALS  —  ACT I: LAPLAND FRONTIER", 20);
        _headerTitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(_headerTitleLabel);

        _headerHintLabel = UiThemeHelper.CreateStyledLabel(
            "Left-Click Signpost / Landmark: Select & Pin  •  Right-Click: Clear Pin",
            UiThemeHelper.MutedText,
            12);
        headerRow.AddChild(_headerHintLabel);

        var closeBtn = new Button { Text = "Close [M / V / Esc]" };
        UiThemeHelper.ApplyButtonTheme(closeBtn, fontSize: 13);
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        headerRow.AddChild(closeBtn);

        _portalModeBanner = new PanelContainer { Visible = false };
        _portalModeBanner.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.05f, 0.14f, 0.19f, 0.95f), UiThemeHelper.CraftedCyan, 1, 4, 12, 6));
        rootVBox.AddChild(_portalModeBanner);

        _portalModeBannerLabel = UiThemeHelper.CreateStyledLabel(
            "❖ WAYSTONE PORTAL ACTIVE — Click any Discovered Roadside Signpost (◆) or Rovakylä Portal on the Map, then click Step Through Portal!",
            UiThemeHelper.CraftedCyan,
            13,
            wrap: true);
        _portalModeBanner.AddChild(_portalModeBannerLabel);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        // Split: Left Interactive Map Canvas | Right Waystone / Area Inspector
        var split = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        split.AddThemeConstantOverride("separation", 16);
        rootVBox.AddChild(split);

        var mapFrame = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.28f
        };
        mapFrame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 10, 10));
        split.AddChild(mapFrame);

        _mapCanvas = new FullMapCanvas(this)
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        mapFrame.AddChild(_mapCanvas);

        split.AddChild(BuildRightDirectoryColumn());
    }

    private Control BuildRightDirectoryColumn()
    {
        var rightPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.88f
        };
        rightPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 12));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 7);
        rightPanel.AddChild(vbox);

        // Top Directory Switcher: Waystone Signposts vs All Frontier Landmarks (hidden inside Challenge Rifts)
        _overworldDirectorySection = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.92f
        };
        _overworldDirectorySection.AddThemeConstantOverride("separation", 7);
        vbox.AddChild(_overworldDirectorySection);

        var tabRow = new HBoxContainer();
        tabRow.AddThemeConstantOverride("separation", 8);
        _overworldDirectorySection.AddChild(tabRow);

        _tabWaystonesBtn = new Button
        {
            Text = "❖ Portal & Road Signs (12)",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 34f)
        };
        _tabWaystonesBtn.Pressed += () =>
        {
            _showWaystonesDirectory = true;
            RebuildDirectoryList();
        };
        tabRow.AddChild(_tabWaystonesBtn);

        _tabAreasBtn = new Button
        {
            Text = "◆ Areas & Camps (12)",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 34f)
        };
        _tabAreasBtn.Pressed += () =>
        {
            _showWaystonesDirectory = false;
            RebuildDirectoryList();
        };
        tabRow.AddChild(_tabAreasBtn);

        var dirScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 150f),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _overworldDirectorySection.AddChild(dirScroll);

        _directoryList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _directoryList.AddThemeConstantOverride("separation", 5);
        dirScroll.AddChild(_directoryList);

        // Layer toggles
        var toggleRow = new HBoxContainer();
        toggleRow.AddThemeConstantOverride("separation", 12);
        vbox.AddChild(toggleRow);

        var enemiesToggle = new CheckBox { Text = "50m Enemy Radar", ButtonPressed = true };
        enemiesToggle.AddThemeColorOverride("font_color", UiThemeHelper.ParchmentText);
        enemiesToggle.Toggled += pressed => { _showEnemies = pressed; _mapCanvas.QueueRedraw(); };
        toggleRow.AddChild(enemiesToggle);

        var labelsToggle = new CheckBox { Text = "Show Place & Signpost Names", ButtonPressed = true };
        labelsToggle.AddThemeColorOverride("font_color", UiThemeHelper.ParchmentText);
        labelsToggle.Toggled += pressed => { _showPoiLabels = pressed; _mapCanvas.QueueRedraw(); };
        toggleRow.AddChild(labelsToggle);

        vbox.AddChild(UiThemeHelper.CreateDivider());
        vbox.AddChild(UiThemeHelper.CreateSectionHeader("SELECTED MAP LOCATION & PORTAL TRAVEL", 15));

        _poiPreviewBanner = new FramedArtBannerControl
        {
            ArtResPath = "res://Assets/Storyboards/story_rovakyla_village.jpg",
            FrameColor = UiThemeHelper.GoldAccent,
            BottomScrimFraction = 0.28f,
            CustomMinimumSize = new Vector2(0f, 96f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        vbox.AddChild(_poiPreviewBanner);

        var detailCard = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.72f,
            CustomMinimumSize = new Vector2(0f, 108f)
        };
        detailCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 1, 4, 12, 8));
        vbox.AddChild(detailCard);

        _poiDetailText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _poiDetailText.AddThemeFontSizeOverride("normal_font_size", 13);
        _poiDetailText.AddThemeFontSizeOverride("bold_font_size", 15);
        detailCard.AddChild(_poiDetailText);

        // Primary Portal Fast-Travel Action Button right inside the Selected Location area!
        _portalTravelButton = new Button
        {
            Text = "❖ Step Through Waystone Portal",
            CustomMinimumSize = new Vector2(0f, 44f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyButtonTheme(_portalTravelButton, isPrimary: true, fontSize: 15);
        _portalTravelButton.Pressed += OnPortalTravelPressed;
        vbox.AddChild(_portalTravelButton);

        Label legendLabel = UiThemeHelper.CreateStyledLabel(
            "Legend:  ❖ Town Portal  •  Road Sign  •  ⚔ Occupied Camp / ★ Freed Outpost  •  ◆ Cache  •  ⛩ Shrine  •  ☠ Tower",
            UiThemeHelper.PaleGoldText,
            11,
            wrap: true);
        vbox.AddChild(legendLabel);

        _waypointStatusLabel = UiThemeHelper.CreateStyledLabel("Click any icon on the map to inspect or place a Waypoint Pin.", UiThemeHelper.GoldAccent, 12);
        vbox.AddChild(_waypointStatusLabel);

        var actionRow = new HBoxContainer();
        actionRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(actionRow);

        _pinSelectedButton = new Button
        {
            Text = "◆ Set Waypoint Pin Here",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(_pinSelectedButton, fontSize: 12);
        _pinSelectedButton.Pressed += () =>
        {
            if (_selectedTarget is not null)
            {
                WorldMapService.SetCustomWaypoint(_selectedTarget.WorldXZ);
                RefreshDetails();
            }
        };
        actionRow.AddChild(_pinSelectedButton);

        _clearWaypointButton = new Button
        {
            Text = "Clear Pin",
            CustomMinimumSize = new Vector2(104f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(_clearWaypointButton, fontSize: 12);
        _clearWaypointButton.Pressed += () => WorldMapService.SetCustomWaypoint(null);
        actionRow.AddChild(_clearWaypointButton);

        return rightPanel;
    }

    private void RebuildDirectoryList()
    {
        if (_directoryList is null)
        {
            return;
        }

        UiThemeHelper.ApplyButtonTheme(_tabWaystonesBtn, isPrimary: _showWaystonesDirectory, fontSize: 12);
        UiThemeHelper.ApplyButtonTheme(_tabAreasBtn, isPrimary: !_showWaystonesDirectory, fontSize: 12);

        foreach (Node child in _directoryList.GetChildren())
        {
            child.QueueFree();
        }

        if (ChallengeDungeonService.IsPlayerInsideDungeon &&
            ChallengeDungeonService.ActivePlan is { } riftPlan &&
            ChallengeDungeonService.ActiveArena is { } riftArena)
        {
            _overworldDirectorySection.Visible = false;
            _headerTitleLabel.Text = $"❖ ELDER CHALLENGE RIFT MAP  —  {riftPlan.DungeonTitle.ToUpperInvariant()}";
            _portalModeBanner.Visible = true;
            _portalModeBannerLabel.Text = riftArena.IsBossAlive
                ? "☠ NO WAYSTONE PORTALS INSIDE CHALLENGE RIFT — Explore the canyons & defeat the Yellow Overlord!"
                : "★ OVERLORD SLAIN — Use your Personal Strongbox beside the Golden Return Portal [E], or press [B]!";

            _poiPreviewBanner.ArtResPath = ElderDungeonPanel.GetArtPathForBiome(riftPlan.Biome);
            _poiPreviewBanner.FrameColor = riftArena.IsBossAlive ? UiThemeHelper.GoldAccent : UiThemeHelper.SuccessGreen;
            _poiPreviewBanner.BottomScrimFraction = 0.30f;
            _poiPreviewBanner.QueueRedraw();

            var live = ChallengeDungeonService.GetLiveHudState();
            string bossLine;
            if (!riftArena.IsBossAlive)
            {
                bossLine = "[color=#5ee27a]✓ Boss Slain! Victory Strongbox [B] & Return Portal [E] await in the Sanctum.[/color]";
            }
            else if (riftArena.BossSanctumDiscovered)
            {
                bossLine = $"[color=#ffd257]★ Overlord Sanctum Located: {UiThemeHelper.EscapeBbcode(riftPlan.BossName)}[/color]";
            }
            else
            {
                bossLine = $"[color=#ffd257]★ Uncharted Overlord: {UiThemeHelper.EscapeBbcode(riftPlan.BossName)} — Explore the labyrinth canyons to find the Sanctum![/color]";
            }

            string affixLine = string.IsNullOrEmpty(riftPlan.BossAffixesSummary)
                ? string.Empty
                : $"\n[color=#e5a4ff]Traits: {UiThemeHelper.EscapeBbcode(riftPlan.BossAffixesSummary)}[/color]";

            _poiDetailText.Text =
                $"[b][color=#ffd257]{UiThemeHelper.EscapeBbcode(riftPlan.DungeonTitle)} [Lv {riftPlan.AreaLevel}][/color][/b]\n" +
                $"[color=#7ee2ff]Seed #{riftPlan.Seed}  •  Explored: {riftArena.GetExploredPercentage()}%  •  Foes Slain: {live.MobsSlain}/{live.TotalMobs}[/color]\n" +
                $"{bossLine}{affixLine}\n\n" +
                $"[color=#e6e1d6]{riftPlan.ElderStoryText}[/color]";

            _portalTravelButton.Disabled = false;
            if (!riftArena.IsBossAlive)
            {
                _portalTravelButton.Text = "❖ Return to Rovakylä Village (Victory!)";
                UiThemeHelper.ApplyButtonTheme(_portalTravelButton, isPrimary: true, fontSize: 15);
            }
            else
            {
                _portalTravelButton.Text = "⚑ Abandon Rift & Return to Rovakylä (Seals Rift)";
                UiThemeHelper.ApplyButtonTheme(_portalTravelButton, isPrimary: false, fontSize: 13);
            }

            bool hasPin = WorldMapService.CustomWaypointXZ is not null;
            _waypointStatusLabel.Text = hasPin
                ? "Waypoint Pinned inside Rift — Follow the golden beacon on your minimap (Right-Click map to clear)."
                : "Uncharted Labyrinth — Fog clears as you explore. Left-Click anywhere on the map to pin an exploration marker.";
            _pinSelectedButton.Disabled = true;
            _clearWaypointButton.Disabled = !hasPin;
            _mapCanvas?.QueueRedraw();
            return;
        }

        _overworldDirectorySection.Visible = true;
        _pinSelectedButton.Disabled = _selectedTarget is null;
        _headerTitleLabel.Text = "WORLD MAP & WAYSTONE PORTALS  —  ACT I: LAPLAND FRONTIER";

        CharacterSaveData? hero = GameSession.Instance?.ActiveCharacter;
        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;

        List<MapSelectableTarget> items = _showWaystonesDirectory
            ? BuildWaystoneTargets()
            : BuildAreaPoiTargets();

        foreach (MapSelectableTarget target in items)
        {
            bool isSelected = _selectedTarget?.Id == target.Id;
            bool unlocked = IsTargetWaystoneUnlocked(target, hero, world);

            string prefix = target.Kind switch
            {
                SelectionKind.TownPortalHub => "❖ ",
                SelectionKind.RoadsideSignpost => unlocked ? "" : "[Locked] ",
                _ => unlocked ? "◆ " : "? "
            };
            string statusSuffix = target.Kind is SelectionKind.TownPortalHub or SelectionKind.RoadsideSignpost
                ? (unlocked ? "  ✓ Portal Ready" : "  (Unexplored)")
                : $"  [{target.SubtitleBracket}]";

            var btn = new Button
            {
                Text = $"{prefix}{target.Title}{statusSuffix}",
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(0f, 34f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };

            Color borderCol = isSelected
                ? UiThemeHelper.CraftedCyan
                : (unlocked ? target.AccentColor : new Color(0.32f, 0.34f, 0.38f));
            UiThemeHelper.ApplyCardButtonTheme(btn, borderCol, isSelected: isSelected, paddingH: 10, paddingV: 5);
            btn.AddThemeColorOverride(
                "font_color",
                isSelected ? UiThemeHelper.CraftedCyan : (unlocked ? UiThemeHelper.PaleGoldText : UiThemeHelper.MutedText));
            btn.AddThemeFontSizeOverride("font_size", 12);

            MapSelectableTarget captured = target;
            btn.Pressed += () =>
            {
                _selectedTarget = captured;
                WorldMapService.SetCustomWaypoint(captured.WorldXZ);
                RebuildDirectoryList();
                RefreshDetails();
            };
            _directoryList.AddChild(btn);
        }
    }

    private void RefreshDetails()
    {
        if (_poiDetailText is null)
        {
            return;
        }

        if (ChallengeDungeonService.IsPlayerInsideDungeon &&
            ChallengeDungeonService.ActivePlan is { } riftPlan &&
            ChallengeDungeonService.ActiveArena is { } riftArena)
        {
            _overworldDirectorySection.Visible = false;
            _headerTitleLabel.Text = $"❖ ELDER CHALLENGE RIFT MAP  —  {riftPlan.DungeonTitle.ToUpperInvariant()}";
            _portalModeBanner.Visible = true;
            _portalModeBannerLabel.Text = riftArena.IsBossAlive
                ? "☠ NO WAYSTONE PORTALS INSIDE CHALLENGE RIFT — Explore the canyons & defeat the Yellow Overlord!"
                : "★ OVERLORD SLAIN — Use your Personal Strongbox beside the Golden Return Portal [E], or press [B]!";

            _poiPreviewBanner.ArtResPath = ElderDungeonPanel.GetArtPathForBiome(riftPlan.Biome);
            _poiPreviewBanner.FrameColor = riftArena.IsBossAlive ? UiThemeHelper.GoldAccent : UiThemeHelper.SuccessGreen;
            _poiPreviewBanner.BottomScrimFraction = 0.30f;
            _poiPreviewBanner.QueueRedraw();

            var live = ChallengeDungeonService.GetLiveHudState();
            string bossLine;
            if (!riftArena.IsBossAlive)
            {
                bossLine = "[color=#5ee27a]✓ Boss Slain! Victory Strongbox [B] & Return Portal [E] await in the Sanctum.[/color]";
            }
            else if (riftArena.BossSanctumDiscovered)
            {
                bossLine = $"[color=#ffd257]★ Overlord Sanctum Located: {UiThemeHelper.EscapeBbcode(riftPlan.BossName)}[/color]";
            }
            else
            {
                bossLine = $"[color=#ffd257]★ Uncharted Overlord: {UiThemeHelper.EscapeBbcode(riftPlan.BossName)} — Explore the labyrinth canyons to find the Sanctum![/color]";
            }

            string affixLine = string.IsNullOrEmpty(riftPlan.BossAffixesSummary)
                ? string.Empty
                : $"\n[color=#e5a4ff]Traits: {UiThemeHelper.EscapeBbcode(riftPlan.BossAffixesSummary)}[/color]";

            _poiDetailText.Text =
                $"[b][color=#ffd257]{UiThemeHelper.EscapeBbcode(riftPlan.DungeonTitle)} [Lv {riftPlan.AreaLevel}][/color][/b]\n" +
                $"[color=#7ee2ff]Seed #{riftPlan.Seed}  •  Explored: {riftArena.GetExploredPercentage()}%  •  Foes Slain: {live.MobsSlain}/{live.TotalMobs}[/color]\n" +
                $"{bossLine}{affixLine}\n\n" +
                $"[color=#e6e1d6]{riftPlan.ElderStoryText}[/color]";

            _portalTravelButton.Disabled = false;
            if (!riftArena.IsBossAlive)
            {
                _portalTravelButton.Text = "❖ Return to Rovakylä Village (Victory!)";
                UiThemeHelper.ApplyButtonTheme(_portalTravelButton, isPrimary: true, fontSize: 15);
            }
            else
            {
                _portalTravelButton.Text = "⚑ Abandon Rift & Return to Rovakylä (Seals Rift)";
                UiThemeHelper.ApplyButtonTheme(_portalTravelButton, isPrimary: false, fontSize: 13);
            }

            bool hasPin = WorldMapService.CustomWaypointXZ is not null;
            _waypointStatusLabel.Text = hasPin
                ? "Waypoint Pinned inside Rift — Follow the golden beacon on your minimap (Right-Click map to clear)."
                : "Uncharted Labyrinth — Fog clears as you explore. Left-Click anywhere on the map to pin an exploration marker.";
            _pinSelectedButton.Disabled = true;
            _clearWaypointButton.Disabled = !hasPin;
            _mapCanvas?.QueueRedraw();
            return;
        }

        _overworldDirectorySection.Visible = true;
        _pinSelectedButton.Disabled = _selectedTarget is null;
        _headerTitleLabel.Text = "WORLD MAP & WAYSTONE PORTALS  —  ACT I: LAPLAND FRONTIER";

        CharacterSaveData? hero = GameSession.Instance?.ActiveCharacter;
        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;
        bool canPortalNow = IsPlayerAbleToUsePortal(out bool playerInTown, out LaplandWorldBuilder.RoadsideSignpostInfo? playerNearSign);

        _portalModeBanner.Visible = canPortalNow;
        if (canPortalNow)
        {
            int attunedCount = CountDiscoveredWildernessSignposts(hero, world);
            int totalSigns = Math.Max(1, (world?.RoadsideSignposts.Count ?? 11) - 1);
            string originName = playerInTown
                ? "Safe Settlement Waystone"
                : (playerNearSign?.Title ?? "Roadside Signpost");
            _portalModeBannerLabel.Text =
                $"❖ STANDING AT {originName.ToUpperInvariant()}  •  {attunedCount}/{totalSigns} Frontier Waystones Attuned — Select any Portal, Road Sign, or Freed Camp to Travel!";
        }

        if (_selectedTarget is { } target)
        {
            bool explored = IsTargetExploredOrKnown(target, hero, world);
            bool waystoneUnlocked = IsTargetWaystoneUnlocked(target, hero, world);

            _poiPreviewBanner.ArtResPath = target.ArtResPath;
            _poiPreviewBanner.FrameColor = waystoneUnlocked ? UiThemeHelper.CraftedCyan : (explored ? target.AccentColor : UiThemeHelper.IronBorder);
            _poiPreviewBanner.BottomScrimFraction = explored ? 0.25f : 0.78f;
            _poiPreviewBanner.QueueRedraw();

            string hex = (waystoneUnlocked ? UiThemeHelper.CraftedCyan : target.AccentColor).ToHtml(false);
            Vector3 playerPos = PlayerController3D.Instance?.GlobalPosition ?? Vector3.Zero;
            float dist = new Vector2(playerPos.X - target.WorldXZ.X, playerPos.Z - target.WorldXZ.Y).Length();
            int pct = WorldMapService.GetExploredPercentage();

            string kindTag = target.Kind switch
            {
                SelectionKind.TownPortalHub => "[color=#5ce8ff]❖ TOWN WAYSTONE PORTAL & SAFE HUB[/color]",
                SelectionKind.RoadsideSignpost => waystoneUnlocked
                    ? "[color=#5ce8ff]ATTUNED ROADSIDE SIGNPOST (PORTAL DESTINATION)[/color]"
                    : "[color=#9a9890][Locked] UNATTUNED ROADSIDE SIGNPOST — Ride within 26m to unlock portal[/color]",
                SelectionKind.AreaPoi => target.LinkedSignpost is not null && waystoneUnlocked
                    ? "[color=#5ce8ff]◆ FRONTIER REGION  •  Linked Road Sign Attuned[/color]"
                    : "[color=#d8b455]◆ FRONTIER REGION LANDMARK[/color]",
                _ => "[color=#d8b455]✦ FRONTIER DISCOVERY[/color]"
            };

            string desc = explored || target.Kind is SelectionKind.RoadsideSignpost or SelectionKind.TownPortalHub
                ? UiThemeHelper.EscapeBbcode(target.Description)
                : "Uncharted Lapland territory shrouded in fog — ride there to reveal local landmarks and attune its Roadside Signpost.";

            _poiDetailText.Text =
                $"[b][color=#{hex}]{UiThemeHelper.EscapeBbcode(target.Title)}[/color][/b]   [color=#ffd257]({UiThemeHelper.EscapeBbcode(target.SubtitleBracket)})[/color]\n" +
                $"{kindTag}\n" +
                $"[color=#96948c]Distance: {Mathf.RoundToInt(dist)}m  •  Coords ({target.WorldXZ.X:0}, {target.WorldXZ.Y:0})  •  Frontier Explored: {pct}%[/color]\n\n" +
                $"[color=#e6e1d6]{desc}[/color]";

            UpdatePortalButtonState(target, canPortalNow, playerInTown, playerNearSign, waystoneUnlocked);
        }

        if (WorldMapService.CustomWaypointXZ is { } wp)
        {
            Vector3 playerPos = PlayerController3D.Instance?.GlobalPosition ?? Vector3.Zero;
            float dist = new Vector2(playerPos.X - wp.X, playerPos.Z - wp.Y).Length();
            _waypointStatusLabel.Text = $"◆ Active Waypoint Pin at ({wp.X:0}, {wp.Y:0}) — {Mathf.RoundToInt(dist)}m away";
            _clearWaypointButton.Disabled = false;
        }
        else
        {
            _waypointStatusLabel.Text = "Left-click anywhere on the map to place a custom Waypoint Pin.";
            _clearWaypointButton.Disabled = true;
        }

        _mapCanvas?.QueueRedraw();
    }

    private void UpdatePortalButtonState(
        MapSelectableTarget target,
        bool canPortalNow,
        bool playerInTown,
        LaplandWorldBuilder.RoadsideSignpostInfo? playerNearSign,
        bool targetWaystoneUnlocked)
    {
        if (!canPortalNow)
        {
            _portalTravelButton.Disabled = true;
            _portalTravelButton.Text = "Walk to any Road Sign [E] or Rovakylä Portal [V] to Fast-Travel";
            UiThemeHelper.ApplyButtonTheme(_portalTravelButton, isPrimary: false, fontSize: 13);
            return;
        }

        // Destination is Rovakylä Town Hub
        if (target.IsTownDestination)
        {
            if (playerInTown)
            {
                _portalTravelButton.Disabled = true;
                _portalTravelButton.Text = "✓ Already in Rovakylä — Click a Road Sign (◆) on the Map to Portal";
                UiThemeHelper.ApplyButtonTheme(_portalTravelButton, isPrimary: false, fontSize: 13);
            }
            else
            {
                _portalTravelButton.Disabled = false;
                _portalTravelButton.Text = "❖ Step Through Portal → Rovakylä Timber Village (Safe Hub)";
                UiThemeHelper.ApplyButtonTheme(_portalTravelButton, isPrimary: true, fontSize: 15);
            }
            return;
        }

        // Destination has a linked Frontier Roadside Signpost
        if (target.LinkedSignpost is { } destSign)
        {
            if (playerNearSign is not null && playerNearSign.SignpostId == destSign.SignpostId)
            {
                _portalTravelButton.Disabled = true;
                _portalTravelButton.Text = $"✓ Standing at {destSign.Title} — Select Town or Another Signpost";
                UiThemeHelper.ApplyButtonTheme(_portalTravelButton, isPrimary: false, fontSize: 13);
                return;
            }

            if (!targetWaystoneUnlocked)
            {
                _portalTravelButton.Disabled = true;
                _portalTravelButton.Text = $"[Locked] {destSign.Title} Not Yet Visited — Ride Within 26m Once to Unlock";
                UiThemeHelper.ApplyButtonTheme(_portalTravelButton, isPrimary: false, fontSize: 13);
                return;
            }

            _portalTravelButton.Disabled = false;
            _portalTravelButton.Text = $"❖ Step Through Portal → {destSign.Title}";
            UiThemeHelper.ApplyButtonTheme(_portalTravelButton, isPrimary: true, fontSize: 15);
            return;
        }

        _portalTravelButton.Disabled = true;
        _portalTravelButton.Text = "◆ Landmark Only — Select a Road Sign (◆) or Rovakylä Town to Portal";
        UiThemeHelper.ApplyButtonTheme(_portalTravelButton, isPrimary: false, fontSize: 13);
    }

    private void OnPortalTravelPressed()
    {
        if (ChallengeDungeonService.IsPlayerInsideDungeon)
        {
            bool leftRift = ChallengeDungeonService.IsVictoryReturnReady
                ? ChallengeDungeonService.ReturnPlayerToTownAfterVictory()
                : ChallengeDungeonService.AbandonRiftAndReturnToTown(out _);
            if (leftRift)
            {
                CloseRequested?.Invoke();
            }
            return;
        }

        if (_selectedTarget is not { } target ||
            PlayerController3D.Instance is not { } player ||
            LaplandWorldBuilder.Instance is not { } world ||
            GameSession.Instance?.ActiveCharacter is not { } hero)
        {
            return;
        }

        if (!IsPlayerAbleToUsePortal(out bool playerInTown, out LaplandWorldBuilder.RoadsideSignpostInfo? nearbySign))
        {
            return;
        }

        if (target.IsTownDestination)
        {
            if (!playerInTown)
            {
                world.TeleportPlayerToRovakylaTown(player, nearbySign);
                CloseRequested?.Invoke();
            }
            return;
        }

        if (target.LinkedSignpost is { } destSign && world.IsSignpostDiscovered(hero, destSign))
        {
            if (nearbySign is not null && nearbySign.SignpostId == destSign.SignpostId)
            {
                return;
            }

            world.TeleportPlayerFromTownToSignpost(player, destSign);
            CloseRequested?.Invoke();
        }
    }

    private static LaplandWorldBuilder.RoadsideSignpostInfo? FindNearbyPlayerSignpost()
    {
        if (PlayerController3D.Instance is not { } player || LaplandWorldBuilder.Instance is not { } world)
        {
            return null;
        }

        return world.FindNearestTeleportSignpost(player.GlobalPosition, 6.2f);
    }

    private bool IsPlayerAbleToUsePortal(out bool inTown, out LaplandWorldBuilder.RoadsideSignpostInfo? nearSignpost)
    {
        inTown = false;
        nearSignpost = null;

        if (ChallengeDungeonService.IsPlayerInsideDungeon)
        {
            return false;
        }

        if (PlayerController3D.Instance is not { } player || LaplandWorldBuilder.Instance is not { } world)
        {
            return false;
        }

        inTown = world.IsPlayerInSafeSettlement(player.GlobalPosition);
        nearSignpost = world.FindNearestTeleportSignpost(player.GlobalPosition, 6.2f) ?? _originSignpost;
        if (nearSignpost is not null &&
            player.GlobalPosition.DistanceTo(nearSignpost.WorldPosition) > 7.5f)
        {
            nearSignpost = null;
        }

        return inTown || nearSignpost is not null;
    }

    private static int CountDiscoveredWildernessSignposts(CharacterSaveData? hero, LaplandWorldBuilder? world)
    {
        if (hero is null || world is null)
        {
            return 0;
        }

        int count = 0;
        foreach (LaplandWorldBuilder.RoadsideSignpostInfo sign in world.RoadsideSignposts)
        {
            if (!sign.IsTownCrossroad && world.IsSignpostDiscovered(hero, sign))
            {
                count++;
            }
        }
        return count;
    }

    private static bool IsTargetExploredOrKnown(MapSelectableTarget target, CharacterSaveData? hero, LaplandWorldBuilder? world)
    {
        if (target.IsTownDestination || target.LinkedPoi?.Kind is MapPoiKind.TownHub or MapPoiKind.BossGate or MapPoiKind.OccupiedCamp)
        {
            return true;
        }
        if (target.LinkedSignpost is { } sign && hero is not null && world is not null && world.IsSignpostDiscovered(hero, sign))
        {
            return true;
        }
        return WorldMapService.IsWorldXZExplored(target.WorldXZ);
    }

    private static bool IsTargetWaystoneUnlocked(MapSelectableTarget target, CharacterSaveData? hero, LaplandWorldBuilder? world)
    {
        if (target.IsTownDestination)
        {
            return true;
        }
        if (target.LinkedSignpost is { } sign && hero is not null && world is not null)
        {
            return world.IsSignpostDiscovered(hero, sign);
        }
        return WorldMapService.IsWorldXZExplored(target.WorldXZ);
    }

    private static List<MapSelectableTarget> BuildWaystoneTargets()
    {
        var list = new List<MapSelectableTarget>();
        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;

        Vector2 portalXZ = world is not null
            ? new Vector2(world.PortalWorldPosition.X, world.PortalWorldPosition.Z)
            : new Vector2(0f, -10.8f);

        list.Add(new MapSelectableTarget(
            SelectionKind.TownPortalHub,
            "waystone_rovakyla",
            "Rovakylä Village & Waystone Portal",
            "Safe Hub • Forge [F] • Stash [B]",
            "Safe frontier timber homestead housing the central Waystone Portal Arch [V], Seppä Ilmari's Blacksmith Forge [F], and your 10-Tab Class Strongbox [B].",
            "res://Assets/Storyboards/story_rovakyla_village.jpg",
            portalXZ,
            UiThemeHelper.CraftedCyan,
            LinkedSignpost: null,
            LinkedPoi: WorldMapService.PointsOfInterest[0],
            IsTownDestination: true));

        if (world is null)
        {
            return list;
        }

        foreach (LaplandWorldBuilder.RoadsideSignpostInfo sign in world.RoadsideSignposts)
        {
            if (sign.IsTownCrossroad)
            {
                continue;
            }

            MapPoiDefinition? pairedPoi = FindPairedPoiForSignpost(sign.SignpostId);
            string richAreaDesc = GetSignpostAreaDescription(sign, pairedPoi);

            list.Add(new MapSelectableTarget(
                SelectionKind.RoadsideSignpost,
                sign.SignpostId,
                sign.Title,
                sign.ZoneSummary,
                richAreaDesc,
                sign.ArtResPath,
                new Vector2(sign.WorldPosition.X, sign.WorldPosition.Z),
                pairedPoi?.MarkerColor ?? UiThemeHelper.CraftedCyan,
                LinkedSignpost: sign,
                LinkedPoi: pairedPoi,
                IsTownDestination: false));
        }

        return list;
    }

    private static List<MapSelectableTarget> BuildAreaPoiTargets()
    {
        var list = new List<MapSelectableTarget>();
        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;

        CharacterSaveData? hero = GameSession.Instance?.ActiveCharacter;
        foreach (MapPoiDefinition poi in WorldMapService.PointsOfInterest)
        {
            bool isTown = poi.Kind == MapPoiKind.TownHub;
            LaplandWorldBuilder.RoadsideSignpostInfo? pairedSign = FindPairedSignpostForPoi(poi.Id, world);
            string art = poi.Id == "kultajoki_gold"
                ? "res://Assets/Storyboards/story_kultajoki_gold_camp.jpg"
                : GetArtPathForPoiKind(poi.Kind);

            string subtitle = poi.LevelLabel;
            Color accent = poi.MarkerColor;
            if (poi.Kind == MapPoiKind.OccupiedCamp)
            {
                bool liberated = hero?.LiberatedStrongholdIds?.Contains(poi.Id) == true;
                subtitle = liberated
                    ? "★ LIBERATED OUTPOST • Forge [F] • Shop [E] • Chest [B]"
                    : $"{poi.LevelLabel} • Occupied";
                accent = liberated ? UiThemeHelper.SuccessGreen : new Color(1.0f, 0.42f, 0.24f);
            }

            list.Add(new MapSelectableTarget(
                isTown ? SelectionKind.TownPortalHub : SelectionKind.AreaPoi,
                $"poi_{poi.Id}",
                poi.Name,
                subtitle,
                poi.Description,
                art,
                poi.WorldXZ,
                accent,
                LinkedSignpost: pairedSign,
                LinkedPoi: poi,
                IsTownDestination: isTown));
        }

        return list;
    }

    private static MapPoiDefinition? FindPairedPoiForSignpost(string signpostId)
    {
        string? poiId = signpostId switch
        {
            "sign_ruska_birch" => "ruska_grove",
            "sign_inarinlampi" => "inarinlampi",
            "sign_kainuu_tower" => "kainuu_tower",
            "sign_kultajoki_gold" => "kultajoki_gold",
            "sign_kontio_woods" => "bear_woods",
            "sign_mustaneva_mire" => "mustaneva_mire",
            "sign_ancient_seita" => "seita_circle",
            "sign_camp_kemijoki" => "stronghold_kemijoki_mill",
            "sign_camp_tornio" => "stronghold_tornio_wharf",
            "sign_camp_pohjanmaa" => "stronghold_pohjanmaa_mine",
            "sign_camp_kemitunturi" => "stronghold_kemitunturi_warfort",
            "sign_camp_lansikallio" => "stronghold_lansikallio_bandits",
            "sign_camp_itakorpi" => "stronghold_itakorpi_pillagers",
            "sign_gate_crucible" => "gate_crucible",
            _ => null
        };

        if (poiId is null)
        {
            return null;
        }

        foreach (MapPoiDefinition poi in WorldMapService.PointsOfInterest)
        {
            if (poi.Id == poiId)
            {
                return poi;
            }
        }
        return null;
    }

    private static LaplandWorldBuilder.RoadsideSignpostInfo? FindPairedSignpostForPoi(string poiId, LaplandWorldBuilder? world)
    {
        if (world is null)
        {
            return null;
        }

        string? signId = poiId switch
        {
            "ruska_grove" => "sign_ruska_birch",
            "inarinlampi" => "sign_inarinlampi",
            "kainuu_tower" => "sign_kainuu_tower",
            "kultajoki_gold" => "sign_kultajoki_gold",
            "bear_woods" => "sign_kontio_woods",
            "mustaneva_mire" => "sign_mustaneva_mire",
            "seita_circle" => "sign_ancient_seita",
            "stronghold_kemijoki_mill" => "sign_camp_kemijoki",
            "stronghold_tornio_wharf" => "sign_camp_tornio",
            "stronghold_pohjanmaa_mine" => "sign_camp_pohjanmaa",
            "stronghold_kemitunturi_warfort" => "sign_camp_kemitunturi",
            "stronghold_lansikallio_bandits" => "sign_camp_lansikallio",
            "stronghold_itakorpi_pillagers" => "sign_camp_itakorpi",
            "gate_crucible" => "sign_gate_crucible",
            _ => null
        };

        if (signId is null)
        {
            return null;
        }

        foreach (LaplandWorldBuilder.RoadsideSignpostInfo s in world.RoadsideSignposts)
        {
            if (s.SignpostId == signId)
            {
                return s;
            }
        }
        return null;
    }

    private static string GetSignpostAreaDescription(LaplandWorldBuilder.RoadsideSignpostInfo sign, MapPoiDefinition? poi)
    {
        return sign.SignpostId switch
        {
            "sign_ruska_birch" =>
                "Eastern Ruska Birch Grove & Wolf Den (Lv 1–4). Golden autumn birch woods east of Rovakylä, home to Metsästäjä Eero's hunting trail and Rabid Timber Wolves.",
            "sign_inarinlampi" =>
                "Inarinlampi Frozen Tarn (Lv 2–5). Ice-covered western lake with Kalastaja Aino's fishing pier, poacher campfires, and the wrecked Viking longship Drakkar.",
            "sign_kainuu_tower" =>
                "Kainuu Fell Watchtower Ruin (Lv 5–9). Crumbling stone fortress on the eastern fell ridge occupied by Outlaw Highwaymen and Kainuu Raiders.",
            "sign_kultajoki_gold" =>
                "Kultajoki Gold-Panning Dig (Lv 4–7). Snow-dusted riverbend sluice claim across the eastern bridge, seized by outlaw claim-jumpers. Clear the bandits for Kultakaivaja Heikki's mining material hoard.",
            "sign_kontio_woods" =>
                "Western Kontio Bear Woods (Lv 7–9). Deep mossy pine forest and boulder caves along the western trail prowled by massive Kontio Grizzly Bears.",
            "sign_mustaneva_mire" =>
                "Mustaneva Mire Boardwalks (Lv 10–15). Sunken northern peatland crossed by raised timber walkways, haunted by Ahma Wolverines and glowing Virvatuli wisps.",
            "sign_ancient_seita" =>
                "Ancient Seita Stone Circle (Lv 10–15). Sacred ring of seven glowing Sámi monoliths on the northeastern fell, guarded by Louhi Frost-Cultists and Rime-Sworn Generals.",
            "sign_gate_crucible" =>
                "Routamuuri Gate Crucible (Lv 16–20 • BOSS). Northern permafrost approach right outside the Great Iron Gates where Vorna, the Iron-Antlered Warden awaits.",
            _ => poi?.Description ?? sign.ZoneSummary
        };
    }

    private static string GetShortPoiMapLabel(MapPoiDefinition poi)
    {
        return poi.Id switch
        {
            "rovakyla" => "Rovakylä Village",
            "ruska_grove" => "Ruska Birch Grove",
            "inarinlampi" => "Inarinlampi Tarn",
            "kainuu_tower" => "Kainuu Watchtower",
            "kultajoki_gold" => "Kultajoki Gold Dig",
            "bear_woods" => "Kontio Bear Woods",
            "mustaneva_mire" => "Mustaneva Mire",
            "seita_circle" => "Ancient Seita Circle",
            "stronghold_kemijoki_mill" => "Kemijoki Camp",
            "stronghold_tornio_wharf" => "Tornio Wharf Camp",
            "stronghold_pohjanmaa_mine" => "Pohjanmaa Stronghold",
            "stronghold_kemitunturi_warfort" => "Kemi-Tunturi Warfort",
            "stronghold_lansikallio_bandits" => "Länsikallio Stockade",
            "stronghold_itakorpi_pillagers" => "Itäkorpi Camp",
            "gate_crucible" => "Routamuuri Gate",
            _ => poi.Name
        };
    }

    private static string GetShortSignpostMapLabel(string signpostId)
    {
        return signpostId switch
        {
            "sign_ruska_birch" => "Ruska Sign",
            "sign_inarinlampi" => "Inari Sign",
            "sign_kainuu_tower" => "Kainuu Sign",
            "sign_kultajoki_gold" => "Kultajoki Sign",
            "sign_kontio_woods" => "Kontio Sign",
            "sign_mustaneva_mire" => "Mire Sign",
            "sign_ancient_seita" => "Seita Sign",
            "sign_camp_kemijoki" => "Kemijoki Sign",
            "sign_camp_tornio" => "Tornio Sign",
            "sign_camp_pohjanmaa" => "Pohjanmaa Sign",
            "sign_camp_kemitunturi" => "Kemi-Tunturi Sign",
            "sign_camp_lansikallio" => "Länsikallio Sign",
            "sign_camp_itakorpi" => "Itäkorpi Sign",
            "sign_gate_crucible" => "Gate Sign",
            _ => "Road Sign"
        };
    }

    private static string GetArtPathForPoiKind(MapPoiKind kind)
    {
        return kind switch
        {
            MapPoiKind.TownHub => "res://Assets/Storyboards/story_rovakyla_village.jpg",
            MapPoiKind.ForestDen => "res://Assets/Storyboards/story_ruska_wolves.jpg",
            MapPoiKind.FrozenLake => "res://Assets/Storyboards/story_frozen_inarinlampi.jpg",
            MapPoiKind.Watchtower => "res://Assets/Storyboards/story_kainuu_watchtower.jpg",
            MapPoiKind.BearWoods => "res://Assets/Storyboards/story_kontio_bear_woods.jpg",
            MapPoiKind.Mire => "res://Assets/Storyboards/story_permafrost_excavation.jpg",
            MapPoiKind.SacredStones => "res://Assets/Storyboards/story_seven_seita.jpg",
            MapPoiKind.OccupiedCamp => "res://Assets/Storyboards/story_kainuu_watchtower.jpg",
            MapPoiKind.BossGate => "res://Assets/Storyboards/story_routamuuri_wall.jpg",
            _ => "res://Assets/Storyboards/story_rovakyla_village.jpg"
        };
    }

    private sealed partial class FullMapCanvas : Control
    {
        private readonly WorldMapPanel _owner;
        private Vector2 _mousePos = new(-9999f, -9999f);

        public FullMapCanvas(WorldMapPanel owner)
        {
            _owner = owner;
            MouseFilter = MouseFilterEnum.Stop;
        }

        public override void _Process(double delta)
        {
            if (_owner.Visible)
            {
                QueueRedraw();
            }
        }

        public override void _GuiInput(InputEvent @event)
        {
            if (ChallengeDungeonService.IsPlayerInsideDungeon)
            {
                const float pad = 16f;
                float side = MathF.Max(120f, MathF.Min(Size.X - pad * 2f, Size.Y - pad * 2f));
                Rect2 riftRect = new((Size - new Vector2(side, side)) * 0.5f, new Vector2(side, side));
                if (@event is InputEventMouseButton { Pressed: true } rmb && riftRect.HasPoint(rmb.Position))
                {
                    if (rmb.ButtonIndex == MouseButton.Right)
                    {
                        WorldMapService.SetCustomWaypoint(null);
                        _owner.RefreshDetails();
                        AcceptEvent();
                        return;
                    }
                    if (rmb.ButtonIndex == MouseButton.Left)
                    {
                        Vector2 uv = (rmb.Position - riftRect.Position) / riftRect.Size;
                        float wx = (ChallengeDungeonArena3D.ArenaCenterX - ChallengeDungeonArena3D.ArenaHalfExtent)
                            + uv.X * (ChallengeDungeonArena3D.ArenaHalfExtent * 2f);
                        float wz = (ChallengeDungeonArena3D.ArenaCenterZ - ChallengeDungeonArena3D.ArenaHalfExtent)
                            + uv.Y * (ChallengeDungeonArena3D.ArenaHalfExtent * 2f);
                        WorldMapService.SetCustomWaypoint(new Vector2(wx, wz));
                        _owner.RefreshDetails();
                        AcceptEvent();
                        return;
                    }
                }
                return;
            }

            Rect2 mapRect = ComputeAspectMapRect();

            if (@event is InputEventMouseMotion mm)
            {
                _mousePos = mm.Position;
                _owner._hoveredTarget = mapRect.HasPoint(mm.Position)
                    ? HitTestMapTarget(mapRect, mm.Position)
                    : null;
                QueueRedraw();
                return;
            }

            if (@event is not InputEventMouseButton { Pressed: true } mb || !mapRect.HasPoint(mb.Position))
            {
                return;
            }

            if (mb.ButtonIndex == MouseButton.Right)
            {
                WorldMapService.SetCustomWaypoint(null);
                AcceptEvent();
                return;
            }

            if (mb.ButtonIndex == MouseButton.Left)
            {
                MapSelectableTarget? hit = HitTestMapTarget(mapRect, mb.Position);
                if (hit is not null)
                {
                    _owner._selectedTarget = hit;
                    WorldMapService.SetCustomWaypoint(hit.WorldXZ);
                    _owner.RebuildDirectoryList();
                    _owner.RefreshDetails();

                    // Double-clicking an unlocked portal/signpost while standing at a portal/signpost travels immediately!
                    if (mb.DoubleClick && !_owner._portalTravelButton.Disabled)
                    {
                        _owner.OnPortalTravelPressed();
                    }
                    AcceptEvent();
                    return;
                }

                Vector2 uv = (mb.Position - mapRect.Position) / mapRect.Size;
                Vector2 worldXZ = WorldMapService.MapUvToWorldXZ(uv);
                WorldMapService.SetCustomWaypoint(worldXZ);
                _owner.RefreshDetails();
                AcceptEvent();
            }
        }

        private MapSelectableTarget? HitTestMapTarget(Rect2 mapRect, Vector2 clickPx)
        {
            MapSelectableTarget? best = null;
            float bestDist = 21.0f;

            // 1. Check Waystones (Rovakylä Town Portal + All 7 Roadside Signposts) first so Road Signs are effortless to click!
            foreach (MapSelectableTarget ws in BuildWaystoneTargets())
            {
                Vector2 p = WorldToScreen(mapRect, ws.WorldXZ);
                float d = p.DistanceTo(clickPx);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = ws;
                }
            }

            // 2. Check Named Area POIs
            foreach (MapSelectableTarget poiTarget in BuildAreaPoiTargets())
            {
                Vector2 p = WorldToScreen(mapRect, poiTarget.WorldXZ);
                float d = p.DistanceTo(clickPx);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = poiTarget;
                }
            }

            if (best is not null)
            {
                return best;
            }

            // 3. Check Explored World Landmarks (Runic Caches, Seita Shrines, Corrupted Blood-Towers)
            if (GetTree() is { } tree)
            {
                LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;

                foreach (Node n in tree.GetNodesInGroup("cursed_cairns"))
                {
                    if (n is CursedCairnEvent3D cairn && IsInstanceValid(cairn) && !cairn.IsPurifiedForActiveHero)
                    {
                        Vector2 xz = new(cairn.GlobalPosition.X, cairn.GlobalPosition.Z);
                        if (!WorldMapService.IsWorldXZExplored(xz)) continue;
                        if (WorldToScreen(mapRect, xz).DistanceTo(clickPx) <= 16f)
                        {
                            string zone = world?.GetSubZoneLabelAt(cairn.GlobalPosition) ?? "Lapland Frontier";
                            return new MapSelectableTarget(
                                SelectionKind.WorldLandmark,
                                $"cairn_{cairn.Name}",
                                cairn.DisplayTitle,
                                $"☠ Corrupted Blood-Tower • {zone}",
                                "Survive 1:00 of endless Kalma waves and clear at least 6 waves to unseal the Corrupted Mastery Chest!",
                                "res://Assets/Storyboards/story_routamuuri_wall.jpg",
                                xz,
                                new Color(1.0f, 0.28f, 0.32f),
                                LinkedSignpost: null,
                                LinkedPoi: null,
                                IsTownDestination: false);
                        }
                    }
                }

                foreach (Node n in tree.GetNodesInGroup("seita_shrines"))
                {
                    if (n is SeitaShrine3D shrine && IsInstanceValid(shrine) && shrine.IsReady)
                    {
                        Vector2 xz = new(shrine.GlobalPosition.X, shrine.GlobalPosition.Z);
                        if (!WorldMapService.IsWorldXZExplored(xz)) continue;
                        if (WorldToScreen(mapRect, xz).DistanceTo(clickPx) <= 16f)
                        {
                            string zone = world?.GetSubZoneLabelAt(shrine.GlobalPosition) ?? "Lapland Frontier";
                            return new MapSelectableTarget(
                                SelectionKind.WorldLandmark,
                                $"shrine_{shrine.Name}",
                                shrine.DisplayTitle,
                                $"⛩ Seita Blessing Shrine • {zone}",
                                $"Invoke this ancient Sámi standing stone ([E]) for a 90-second frontier blessing ({SeitaShrine3D.GetBlessingShortSummary(shrine.Kind)}).",
                                "res://Assets/Storyboards/story_seven_seita.jpg",
                                xz,
                                SeitaShrine3D.GetBlessingAccentColor(shrine.Kind),
                                LinkedSignpost: null,
                                LinkedPoi: null,
                                IsTownDestination: false);
                        }
                    }
                }

                foreach (Node n in tree.GetNodesInGroup("runic_caches"))
                {
                    if (n is RunicCache3D cache && IsInstanceValid(cache) && !cache.IsOpenedForActiveHero)
                    {
                        Vector2 xz = new(cache.GlobalPosition.X, cache.GlobalPosition.Z);
                        if (!WorldMapService.IsWorldXZExplored(xz)) continue;
                        if (WorldToScreen(mapRect, xz).DistanceTo(clickPx) <= 16f)
                        {
                            string zone = world?.GetSubZoneLabelAt(cache.GlobalPosition) ?? "Lapland Frontier";
                            return new MapSelectableTarget(
                                SelectionKind.WorldLandmark,
                                $"cache_{cache.Name}",
                                cache.DisplayTitle,
                                $"◆ Runic Treasure Cache • {zone}",
                                "Unopened iron-bound Lapland supply chest containing equipment, gold, and Finnish smithing materials.",
                                "res://Assets/Storyboards/story_kainuu_watchtower.jpg",
                                xz,
                                UiThemeHelper.CraftedCyan,
                                LinkedSignpost: null,
                                LinkedPoi: null,
                                IsTownDestination: false);
                        }
                    }
                }
            }

            return null;
        }

        public override void _Draw()
        {
            Rect2 fullRect = new(Vector2.Zero, Size);
            DrawRect(fullRect, new Color(0.045f, 0.05f, 0.065f, 1f), true);
            if (Size.X < 64f || Size.Y < 64f)
            {
                return;
            }

            if (ChallengeDungeonService.IsPlayerInsideDungeon &&
                ChallengeDungeonService.ActiveArena is { } activeArena &&
                IsInstanceValid(activeArena) &&
                ChallengeDungeonService.ActivePlan is { } activePlan)
            {
                DrawChallengeDungeonMap(fullRect, activeArena, activePlan);
                return;
            }

            Rect2 mapRect = ComputeAspectMapRect();

            // 1. Topographic Shaded Map Texture + Explorable Fog-of-War Overlay
            if (WorldMapService.GetOrCreateMapTexture() is { } mapTex)
            {
                DrawTextureRect(mapTex, mapRect, false);
            }
            else
            {
                DrawRect(mapRect, new Color(0.14f, 0.20f, 0.16f, 1f), true);
            }

            if (WorldMapService.GetOrCreateFogTexture() is { } fogTex)
            {
                DrawTextureRect(fogTex, mapRect, false);
            }

            DrawRect(mapRect, UiThemeHelper.GoldAccent, false, 2.0f);

            PlayerController3D? player = PlayerController3D.Instance;
            Vector2 playerXZ = player is not null
                ? new Vector2(player.GlobalPosition.X, player.GlobalPosition.Z)
                : Vector2.Zero;
            float radarSq = WorldMapService.EnemyRadarRadiusMeters * WorldMapService.EnemyRadarRadiusMeters;

            if (_owner._showEnemies)
            {
                float radarPx = (WorldMapService.EnemyRadarRadiusMeters / WorldMapService.WorldWidth) * mapRect.Size.X;
                DrawArc(WorldToScreen(mapRect, playerXZ), radarPx, 0f, Mathf.Tau, 32, new Color(0.95f, 0.78f, 0.34f, 0.25f), 1.0f);
            }

            // 2. Cleanly spaced sub-zone level band lines (positioned in empty corridors so ZERO place names collide!)
            DrawZoneDividerLine(mapRect, -205f, "Kainuu Rolling Fells (Lv 5–9)", alignRight: false);
            DrawZoneDividerLine(mapRect, -374f, "Mustaneva Frozen Fen (Lv 10–15)", alignRight: false);
            DrawZoneDividerLine(mapRect, -565f, "Routamuuri Approaches (Lv 16–20)", alignRight: false);
            DrawZoneDividerLine(mapRect, -725f, "THE ROUTAMUURI WALL", alignRight: true);

            // 3. Live Enemies (within 50m radar), Dropped Loot, Caches, Shrines & Corrupted Towers
            if (GetTree() is { } tree)
            {
                if (_owner._showEnemies)
                {
                    int playerLvl = GameSession.Instance?.ActiveCharacter?.Level ?? 1;
                    foreach (Node n in tree.GetNodesInGroup("damageable_enemies"))
                    {
                        if (n is EnemyAgent3D enemy && IsInstanceValid(enemy) && enemy.IsAlive && enemy.Archetype != EnemyArchetype.TrainingDummy)
                        {
                            Vector2 enemyXZ = new(enemy.GlobalPosition.X, enemy.GlobalPosition.Z);
                            if (enemyXZ.DistanceSquaredTo(playerXZ) > radarSq)
                            {
                                continue;
                            }

                            Vector2 p = WorldToScreen(mapRect, enemyXZ);
                            if (enemy.Archetype == EnemyArchetype.VornaGateWarden)
                            {
                                WorldMapService.DrawPoiGlyph(this, p, MapPoiKind.BossGate, new Color(1f, 0.25f, 0.28f), 7.5f);
                            }
                            else if (enemy.IsRareMonster)
                            {
                                WorldMapService.DrawPoiGlyph(this, p, MapPoiKind.SacredStones, new Color(1f, 0.84f, 0.28f), 5.6f);
                            }
                            else if (enemy.DropTier == EnemyDropTier.EliteGeneral)
                            {
                                WorldMapService.DrawPoiGlyph(this, p, MapPoiKind.SacredStones, new Color(0.45f, 0.92f, 1f), 5.0f);
                            }
                            else
                            {
                                int diff = enemy.EnemyLevel - playerLvl;
                                Color c = diff >= 4
                                    ? new Color(1f, 0.24f, 0.24f, 0.90f)
                                    : diff >= 2
                                        ? new Color(1f, 0.58f, 0.20f, 0.88f)
                                        : new Color(0.92f, 0.44f, 0.36f, 0.80f);
                                DrawCircle(p, 2.8f, c);
                            }
                        }
                    }
                }

                foreach (Node n in tree.GetNodesInGroup("world_loot_drops"))
                {
                    if (n is LootPickup3D { Kind: LootDropKind.Equipment, Item: { } item } drop && IsInstanceValid(drop))
                    {
                        Vector2 dropXZ = new(drop.GlobalPosition.X, drop.GlobalPosition.Z);
                        if (!WorldMapService.IsWorldXZExplored(dropXZ)) continue;
                        Vector2 p = WorldToScreen(mapRect, dropXZ);
                        DrawCircle(p, item.Rarity >= ItemRarity.Legendary ? 4.8f : 3.2f, UiThemeHelper.GetRarityColor(item.Rarity));
                    }
                }

                foreach (Node n in tree.GetNodesInGroup("runic_caches"))
                {
                    if (n is RunicCache3D cache && IsInstanceValid(cache) && !cache.IsOpenedForActiveHero)
                    {
                        Vector2 cacheXZ = new(cache.GlobalPosition.X, cache.GlobalPosition.Z);
                        if (!WorldMapService.IsWorldXZExplored(cacheXZ)) continue;
                        Vector2 cp = WorldToScreen(mapRect, cacheXZ);
                        DrawRect(new Rect2(cp - new Vector2(4.5f, 3.5f), new Vector2(9f, 7f)), new Color(0.05f, 0.08f, 0.12f, 0.95f), true);
                        DrawRect(new Rect2(cp - new Vector2(4.5f, 3.5f), new Vector2(9f, 7f)), UiThemeHelper.CraftedCyan, false, 1.5f);
                    }
                }

                foreach (Node n in tree.GetNodesInGroup("seita_shrines"))
                {
                    if (n is SeitaShrine3D shrine && IsInstanceValid(shrine) && shrine.IsReady)
                    {
                        Vector2 shrineXZ = new(shrine.GlobalPosition.X, shrine.GlobalPosition.Z);
                        if (!WorldMapService.IsWorldXZExplored(shrineXZ)) continue;
                        Vector2 sp = WorldToScreen(mapRect, shrineXZ);
                        WorldMapService.DrawPoiGlyph(this, sp, MapPoiKind.SacredStones, SeitaShrine3D.GetBlessingAccentColor(shrine.Kind), 5.2f);
                    }
                }

                foreach (Node n in tree.GetNodesInGroup("cursed_cairns"))
                {
                    if (n is CursedCairnEvent3D cairn && IsInstanceValid(cairn) && !cairn.IsPurifiedForActiveHero)
                    {
                        Vector2 cairnXZ = new(cairn.GlobalPosition.X, cairn.GlobalPosition.Z);
                        if (!WorldMapService.IsWorldXZExplored(cairnXZ)) continue;
                        Vector2 cp = WorldToScreen(mapRect, cairnXZ);
                        WorldMapService.DrawPoiGlyph(this, cp, MapPoiKind.BossGate, new Color(1.0f, 0.26f, 0.30f), 5.6f);
                    }
                }
            }

            Font font = ThemeDB.FallbackFont;
            CharacterSaveData? activeChar = GameSession.Instance?.ActiveCharacter;
            LaplandWorldBuilder? worldBuilder = LaplandWorldBuilder.Instance;

            // 4. Named Points of Interest & 3 Occupied/Liberated Outpost Camps with Non-Overlapping Centered Dark Pill Labels!
            foreach (MapPoiDefinition poi in WorldMapService.PointsOfInterest)
            {
                bool isCamp = poi.Kind == MapPoiKind.OccupiedCamp;
                bool campLiberated = isCamp && activeChar?.LiberatedStrongholdIds?.Contains(poi.Id) == true;
                bool poiExplored = WorldMapService.IsWorldXZExplored(poi.WorldXZ)
                    || poi.Kind is MapPoiKind.TownHub or MapPoiKind.BossGate or MapPoiKind.OccupiedCamp;
                Vector2 p = WorldToScreen(mapRect, poi.WorldXZ);
                bool selected = _owner._selectedTarget?.LinkedPoi?.Id == poi.Id && _owner._selectedTarget.Kind == SelectionKind.AreaPoi;
                bool hovered = _owner._hoveredTarget?.LinkedPoi?.Id == poi.Id && _owner._hoveredTarget.Kind == SelectionKind.AreaPoi;

                if (selected || hovered)
                {
                    DrawArc(p, 12.5f, 0f, Mathf.Tau, 24, selected ? UiThemeHelper.CraftedCyan : UiThemeHelper.GoldAccent, 2.2f);
                }

                if (!poiExplored)
                {
                    DrawCircle(p, 6.0f, new Color(0.08f, 0.09f, 0.12f, 0.90f));
                    DrawArc(p, 6.0f, 0f, Mathf.Tau, 14, new Color(0.55f, 0.54f, 0.50f, 0.76f), 1.4f);
                    DrawString(font, p + new Vector2(-3f, 4f), "?", HorizontalAlignment.Left, -1f, 11, new Color(0.72f, 0.70f, 0.64f));
                    continue;
                }

                Color glyphColor = isCamp
                    ? (campLiberated ? UiThemeHelper.SuccessGreen : new Color(1.0f, 0.36f, 0.22f))
                    : poi.MarkerColor;
                WorldMapService.DrawPoiGlyph(this, p, poi.Kind, glyphColor, isCamp ? 8.2f : 7.0f);

                if (_owner._showPoiLabels)
                {
                    bool placeBelow = poi.Id is "rovakyla" or "ruska_grove";
                    float yOff = placeBelow ? 17f : -17f;
                    string pillText = isCamp
                        ? (campLiberated ? $"★ {GetShortPoiMapLabel(poi)}" : $"⚔ {GetShortPoiMapLabel(poi)}")
                        : GetShortPoiMapLabel(poi);
                    Color lblCol = selected
                        ? UiThemeHelper.CraftedCyan
                        : (isCamp
                            ? (campLiberated ? UiThemeHelper.SuccessGreen : new Color(1.0f, 0.68f, 0.50f))
                            : UiThemeHelper.PaleGoldText);
                    DrawMapLabelPill(
                        font,
                        mapRect,
                        new Vector2(p.X, p.Y + yOff),
                        pillText,
                        lblCol,
                        selected ? UiThemeHelper.CraftedCyan : new Color(glyphColor.R, glyphColor.G, glyphColor.B, 0.65f),
                        fontSize: 11);
                }
            }

            // 5. High-Visibility Rovakylä Town Waystone Portal + All 7 Frontier Roadside Signposts (◆)
            if (worldBuilder is not null)
            {
                // Rovakylä Town Portal Arch at (0, -10.8)
                Vector2 portalXZ = new(worldBuilder.PortalWorldPosition.X, worldBuilder.PortalWorldPosition.Z);
                Vector2 pp = WorldToScreen(mapRect, portalXZ);
                bool portalSel = _owner._selectedTarget?.Kind == SelectionKind.TownPortalHub;
                bool portalHov = _owner._hoveredTarget?.Kind == SelectionKind.TownPortalHub;
                if (portalSel || portalHov)
                {
                    DrawArc(pp, 13.0f, 0f, Mathf.Tau, 24, UiThemeHelper.CraftedCyan, 2.4f);
                }
                DrawCircle(pp, 8.2f, new Color(0.03f, 0.10f, 0.16f, 0.96f));
                DrawArc(pp, 8.2f, 0f, Mathf.Tau, 20, UiThemeHelper.CraftedCyan, 2.2f);
                DrawArc(pp, 4.2f, 0f, Mathf.Tau, 14, new Color(0.72f, 0.98f, 1.0f), 1.5f);

                // All 7 Wilderness Roadside Signposts — drawn as crisp wooden-post & directional arrow-board beacons!
                foreach (LaplandWorldBuilder.RoadsideSignpostInfo sign in worldBuilder.RoadsideSignposts)
                {
                    if (sign.IsTownCrossroad)
                    {
                        continue;
                    }

                    Vector2 signXZ = new(sign.WorldPosition.X, sign.WorldPosition.Z);
                    bool unlocked = activeChar is not null && worldBuilder.IsSignpostDiscovered(activeChar, sign);
                    Vector2 sp = WorldToScreen(mapRect, signXZ);
                    bool isSel = _owner._selectedTarget?.Id == sign.SignpostId;
                    bool isHov = _owner._hoveredTarget?.Id == sign.SignpostId;

                    DrawRoadsideSignpostMarker(sp, unlocked, isSel, isHov, pointRight: signXZ.X >= 0f);

                    if (_owner._showPoiLabels || isSel || isHov)
                    {
                        // Offset signpost mini-pill BELOW the signpost so it never touches the Area POI pill above!
                        string signTag = GetShortSignpostMapLabel(sign.SignpostId);
                        Color textCol = isSel
                            ? UiThemeHelper.CraftedCyan
                            : (unlocked ? new Color(0.72f, 0.96f, 1.0f) : new Color(0.62f, 0.64f, 0.68f));
                        Color borderCol = unlocked
                            ? new Color(0.28f, 0.86f, 1.0f, isSel ? 0.95f : 0.60f)
                            : new Color(0.36f, 0.38f, 0.42f, 0.55f);

                        float signLabelY = sign.SignpostId == "sign_ruska_birch" ? sp.Y - 15f : sp.Y + 16f;
                        DrawMapLabelPill(font, mapRect, new Vector2(sp.X, signLabelY), signTag, textCol, borderCol, fontSize: 10);
                    }
                }
            }

            // 6. Quest Giver / Turn-In NPC (! / ?) Markers & Active Deathstone
            foreach (NpcDefinition npc in QuestCatalog.Npcs)
            {
                NpcQuestMarkerKind marker = QuestService.GetNpcMarkerState(activeChar, npc.NpcId);
                if (!WorldMapService.IsWorldXZExplored(npc.WorldXZ) && marker != NpcQuestMarkerKind.ReadyToTurnIn)
                {
                    continue;
                }

                Vector2 np = WorldToScreen(mapRect, npc.WorldXZ);
                string sym = marker == NpcQuestMarkerKind.ReadyToTurnIn ? "?" : marker == NpcQuestMarkerKind.AvailableQuest ? "!" : "•";
                Color mCol = marker == NpcQuestMarkerKind.ReadyToTurnIn
                    ? new Color(0.50f, 0.98f, 0.58f)
                    : marker == NpcQuestMarkerKind.AvailableQuest
                        ? new Color(1.0f, 0.86f, 0.24f)
                        : new Color(0.65f, 0.82f, 0.72f);

                DrawCircle(np, 6.8f, new Color(0.04f, 0.05f, 0.08f, 0.95f));
                DrawArc(np, 6.8f, 0f, Mathf.Tau, 18, mCol, 1.6f);
                DrawString(font, np + new Vector2(-3.0f, 4.2f), sym, HorizontalAlignment.Left, -1f, 12, mCol);
            }

            if (QuestService.GetTrackedQuestGuidanceXZ(activeChar) is { } questTargetXZ)
            {
                Vector2 qp = WorldToScreen(mapRect, questTargetXZ);
                DrawArc(qp, 15.0f, 0f, Mathf.Tau, 28, new Color(1.0f, 0.88f, 0.28f, 0.85f), 2.2f);
            }

            if (PlayerDeathstone3D.ActiveDeathstone is { } stone && IsInstanceValid(stone))
            {
                Vector2 p = WorldToScreen(mapRect, new Vector2(stone.GlobalPosition.X, stone.GlobalPosition.Z));
                DrawCircle(p, 7.2f, new Color(0.03f, 0.08f, 0.12f, 0.96f));
                DrawCircle(p, 5.2f, new Color(0.42f, 0.94f, 1.0f));
                DrawMapLabelPill(font, mapRect, p + new Vector2(0f, 16f), "Kalmakivi (Deathstone)", new Color(0.55f, 0.96f, 1.0f), UiThemeHelper.CraftedCyan, 10);
            }

            // 7. Selected Target Pulse Ring + Custom Golden Waypoint Pin & Dashed Guide Line
            if (_owner._selectedTarget is { } selTarget)
            {
                Vector2 selPx = WorldToScreen(mapRect, selTarget.WorldXZ);
                DrawArc(selPx, 14.5f, 0f, Mathf.Tau, 28, UiThemeHelper.CraftedCyan, 2.2f);
            }

            Vector2 playerScreen = WorldToScreen(mapRect, playerXZ);

            if (WorldMapService.CustomWaypointXZ is { } wp)
            {
                Vector2 wpScreen = WorldToScreen(mapRect, wp);
                DrawDashedLine(playerScreen, wpScreen, new Color(1.0f, 0.86f, 0.36f, 0.72f), 2.0f, 6.0f);

                Vector2[] pin =
                {
                    wpScreen + new Vector2(0f, -8f),
                    wpScreen + new Vector2(5.5f, -1.5f),
                    wpScreen + new Vector2(0f, 6f),
                    wpScreen + new Vector2(-5.5f, -1.5f)
                };
                DrawColoredPolygon(pin, UiThemeHelper.GoldAccent);
            }

            // 8. Player Hero Arrow
            Vector2 heroDir = Vector2.Up;
            if (player is not null)
            {
                Vector3 ff = player.FacingForwardFlat;
                if (new Vector2(ff.X, ff.Z).LengthSquared() > 0.001f)
                {
                    heroDir = new Vector2(ff.X, ff.Z).Normalized();
                }
            }

            Vector2 perp = new(-heroDir.Y, heroDir.X);
            Vector2[] heroArrow =
            {
                playerScreen + heroDir * 9.0f,
                playerScreen - heroDir * 5.8f + perp * 5.8f,
                playerScreen - heroDir * 2.8f,
                playerScreen - heroDir * 5.8f - perp * 5.8f
            };
            DrawCircle(playerScreen, 10.0f, new Color(0.05f, 0.05f, 0.08f, 0.92f));
            DrawColoredPolygon(heroArrow, new Color(1.0f, 0.95f, 0.45f));
            DrawStringOutline(font, playerScreen + new Vector2(11f, 4f), "YOU", HorizontalAlignment.Left, -1f, 11, 4, Colors.Black);
            DrawString(font, playerScreen + new Vector2(11f, 4f), "YOU", HorizontalAlignment.Left, -1f, 11, new Color(1.0f, 0.95f, 0.45f));

            // 9. Floating Hover Tooltip Card near Cursor when hovering any Signpost / Portal / Landmark
            if (_owner._hoveredTarget is { } hov && mapRect.HasPoint(_mousePos))
            {
                string tip = $"{hov.Title}  ({hov.SubtitleBracket})";
                Vector2 ts = font.GetStringSize(tip, HorizontalAlignment.Left, -1f, 12);
                Vector2 boxSize = new(ts.X + 16f, 24f);
                Vector2 boxPos = _mousePos + new Vector2(14f, -28f);
                float tipMinX = mapRect.Position.X + 4f;
                float tipMaxX = MathF.Max(tipMinX, mapRect.End.X - boxSize.X - 4f);
                float tipMinY = mapRect.Position.Y + 4f;
                float tipMaxY = MathF.Max(tipMinY, mapRect.End.Y - boxSize.Y - 4f);
                boxPos.X = Mathf.Clamp(boxPos.X, tipMinX, tipMaxX);
                boxPos.Y = Mathf.Clamp(boxPos.Y, tipMinY, tipMaxY);

                DrawRect(new Rect2(boxPos, boxSize), new Color(0.03f, 0.04f, 0.07f, 0.96f), true);
                DrawRect(new Rect2(boxPos, boxSize), UiThemeHelper.CraftedCyan, false, 1.4f);
                DrawString(font, boxPos + new Vector2(8f, 16f), tip, HorizontalAlignment.Left, -1f, 12, Colors.White);
            }

            // Ornate Cartographer's Bronze Frame, Corner Rivets & Compass Rose Emblem
            DrawRect(mapRect, UiThemeHelper.BronzeBorder, false, 2.2f);
            DrawRect(mapRect.Grow(-4f), new Color(0.95f, 0.82f, 0.45f, 0.34f), false, 1.0f);
            DrawCircle(mapRect.Position + new Vector2(6f, 6f), 2.4f, UiThemeHelper.PaleGoldText);
            DrawCircle(new Vector2(mapRect.End.X - 6f, mapRect.Position.Y + 6f), 2.4f, UiThemeHelper.PaleGoldText);
            DrawCircle(new Vector2(mapRect.Position.X + 6f, mapRect.End.Y - 6f), 2.4f, UiThemeHelper.PaleGoldText);
            DrawCircle(mapRect.End - new Vector2(6f, 6f), 2.4f, UiThemeHelper.PaleGoldText);

            Vector2 roseCenter = mapRect.Position + new Vector2(28f, 30f);
            DrawCircle(roseCenter, 16f, new Color(0.04f, 0.045f, 0.065f, 0.90f));
            DrawArc(roseCenter, 16f, 0f, Mathf.Tau, 24, UiThemeHelper.BronzeBorder, 1.5f, true);
            Vector2[] northSpike = { roseCenter + new Vector2(0f, -13f), roseCenter + new Vector2(3.5f, 0f), roseCenter + new Vector2(-3.5f, 0f) };
            Vector2[] southSpike = { roseCenter + new Vector2(0f, 13f), roseCenter + new Vector2(3.0f, 0f), roseCenter + new Vector2(-3.0f, 0f) };
            DrawColoredPolygon(northSpike, UiThemeHelper.GoldAccent);
            DrawColoredPolygon(southSpike, UiThemeHelper.IronBorder);
            DrawLine(roseCenter + new Vector2(-11f, 0f), roseCenter + new Vector2(11f, 0f), UiThemeHelper.BronzeBorder, 1.6f);

            DrawStringOutline(font, new Vector2(mapRect.Position.X + mapRect.Size.X * 0.5f - 26f, mapRect.Position.Y + 18f), "▲ NORTH", HorizontalAlignment.Left, -1f, 12, 4, Colors.Black);
            DrawString(font, new Vector2(mapRect.Position.X + mapRect.Size.X * 0.5f - 26f, mapRect.Position.Y + 18f), "▲ NORTH", HorizontalAlignment.Left, -1f, 12, UiThemeHelper.GoldAccent);
        }

        private void DrawChallengeDungeonMap(Rect2 fullRect, ChallengeDungeonArena3D arena, ChallengeDungeonPlan plan)
        {
            float pad = 16f;
            float side = MathF.Max(120f, MathF.Min(fullRect.Size.X - pad * 2f, fullRect.Size.Y - pad * 2f));
            Rect2 mapRect = new(
                (fullRect.Size - new Vector2(side, side)) * 0.5f,
                new Vector2(side, side));

            if (arena.GetOrBuildMinimapTexture() is { } tex)
            {
                DrawTextureRect(tex, mapRect, false);
            }
            else
            {
                DrawRect(mapRect, new Color(0.12f, 0.14f, 0.18f, 1f), true);
            }

            if (arena.GetOrUpdateFogTexture() is { } fog)
            {
                DrawTextureRect(fog, mapRect, false);
            }

            DrawRect(mapRect, UiThemeHelper.GoldAccent, false, 2.2f);
            DrawRect(mapRect.Grow(-4f), new Color(0.95f, 0.82f, 0.45f, 0.34f), false, 1.0f);

            static Vector2 ToDungeonPx(Rect2 rect, ChallengeDungeonArena3D a, Vector3 worldPos)
            {
                Vector2 uv = a.WorldToNormalized(worldPos);
                return rect.Position + new Vector2(uv.X * rect.Size.X, uv.Y * rect.Size.Y);
            }

            Font font = ThemeDB.FallbackFont;
            Vector2 entryPx = ToDungeonPx(mapRect, arena, arena.EntranceSpawnWorldPosition);
            DrawCircle(entryPx, 6.0f, new Color(0.06f, 0.08f, 0.12f, 0.95f));
            DrawArc(entryPx, 6.0f, 0f, Mathf.Tau, 16, UiThemeHelper.CraftedCyan, 1.8f);
            DrawMapLabelPill(font, mapRect, entryPx + new Vector2(0f, 16f), "Entry Clearing", UiThemeHelper.CraftedCyan, UiThemeHelper.CraftedCyan, 11);

            if (arena.BossSanctumDiscovered || !arena.IsBossAlive)
            {
                Vector2 bossPx = ToDungeonPx(mapRect, arena, arena.BossSanctumWorldPosition);
                Color bossCol = arena.IsBossAlive ? UiThemeHelper.GoldAccent : UiThemeHelper.SuccessGreen;
                WorldMapService.DrawPoiGlyph(this, bossPx, MapPoiKind.SacredStones, bossCol, 8.0f);
                string bossTag = arena.IsBossAlive ? $"★ {plan.BossName}" : $"✓ {plan.BossName} [SLAIN]";
                DrawMapLabelPill(font, mapRect, bossPx + new Vector2(0f, -18f), bossTag, bossCol, bossCol, 11);
            }

            if (ChallengeDungeonService.IsVictoryReturnReady)
            {
                Vector2 exitPx = ToDungeonPx(mapRect, arena, arena.ExitPortalWorldPosition);
                DrawCircle(exitPx, 7.5f, new Color(0.04f, 0.10f, 0.08f, 0.96f));
                DrawArc(exitPx, 7.5f, 0f, Mathf.Tau, 18, UiThemeHelper.GoldAccent, 2.2f);
                DrawCircle(exitPx, 3.0f, UiThemeHelper.CraftedCyan);
                DrawMapLabelPill(font, mapRect, exitPx + new Vector2(0f, 17f), "★ Golden Return Portal [E]", UiThemeHelper.GoldAccent, UiThemeHelper.GoldAccent, 11);

                Vector2 stashPx = ToDungeonPx(mapRect, arena, arena.VictoryStashWorldPosition);
                DrawRect(new Rect2(stashPx - new Vector2(5.5f, 4.2f), new Vector2(11f, 8.4f)), new Color(0.06f, 0.05f, 0.03f, 0.96f), true);
                DrawRect(new Rect2(stashPx - new Vector2(5.5f, 4.2f), new Vector2(11f, 8.4f)), UiThemeHelper.GoldAccent, false, 1.8f);
                DrawMapLabelPill(font, mapRect, stashPx + new Vector2(0f, -17f), "❖ Victory Strongbox [B]", UiThemeHelper.GoldAccent, UiThemeHelper.GoldAccent, 10);
            }

            PlayerController3D? player = PlayerController3D.Instance;
            Vector2 playerXZ = player is not null ? new Vector2(player.GlobalPosition.X, player.GlobalPosition.Z) : Vector2.Zero;
            const float dungeonRadarSq = 65f * 65f;

            if (GetTree() is { } tree)
            {
                if (_owner._showEnemies)
                {
                    foreach (Node n in tree.GetNodesInGroup("damageable_enemies"))
                    {
                        if (n is EnemyAgent3D enemy && IsInstanceValid(enemy) && enemy.IsAlive && arena.IsInsideBounds(enemy.GlobalPosition))
                        {
                            bool isBoss = enemy.HasMeta("challenge_dungeon_boss");
                            if (isBoss && !arena.BossSanctumDiscovered)
                            {
                                continue;
                            }
                            if (!isBoss && !arena.IsWorldPosExplored(enemy.GlobalPosition))
                            {
                                continue;
                            }

                            Vector2 eXZ = new(enemy.GlobalPosition.X, enemy.GlobalPosition.Z);
                            if (!isBoss && eXZ.DistanceSquaredTo(playerXZ) > dungeonRadarSq)
                            {
                                continue;
                            }

                            Vector2 ep = ToDungeonPx(mapRect, arena, enemy.GlobalPosition);
                            if (isBoss)
                            {
                                WorldMapService.DrawPoiGlyph(this, ep, MapPoiKind.SacredStones, UiThemeHelper.GoldAccent, 6.5f);
                            }
                            else
                            {
                                DrawCircle(ep, 3.2f, new Color(1.0f, 0.36f, 0.28f, 0.90f));
                            }
                        }
                    }
                }

                foreach (Node n in tree.GetNodesInGroup("runic_caches"))
                {
                    if (n is RunicCache3D cache && IsInstanceValid(cache) && !cache.IsOpenedForActiveHero &&
                        arena.IsInsideBounds(cache.GlobalPosition) && arena.IsWorldPosExplored(cache.GlobalPosition))
                    {
                        Vector2 cp = ToDungeonPx(mapRect, arena, cache.GlobalPosition);
                        DrawRect(new Rect2(cp - new Vector2(4.5f, 3.5f), new Vector2(9f, 7f)), new Color(0.05f, 0.08f, 0.12f, 0.95f), true);
                        DrawRect(new Rect2(cp - new Vector2(4.5f, 3.5f), new Vector2(9f, 7f)), UiThemeHelper.CraftedCyan, false, 1.5f);
                    }
                }

                foreach (Node n in tree.GetNodesInGroup("seita_shrines"))
                {
                    if (n is SeitaShrine3D shrine && IsInstanceValid(shrine) && shrine.IsReady &&
                        arena.IsInsideBounds(shrine.GlobalPosition) && arena.IsWorldPosExplored(shrine.GlobalPosition))
                    {
                        Vector2 sp = ToDungeonPx(mapRect, arena, shrine.GlobalPosition);
                        WorldMapService.DrawPoiGlyph(this, sp, MapPoiKind.SacredStones, SeitaShrine3D.GetBlessingAccentColor(shrine.Kind), 5.2f);
                    }
                }

                foreach (Node n in tree.GetNodesInGroup("world_loot_drops"))
                {
                    if (n is LootPickup3D { Kind: LootDropKind.Equipment, Item: { } item } drop && IsInstanceValid(drop) &&
                        arena.IsInsideBounds(drop.GlobalPosition) && arena.IsWorldPosExplored(drop.GlobalPosition))
                    {
                        Vector2 dp = ToDungeonPx(mapRect, arena, drop.GlobalPosition);
                        DrawCircle(dp, 3.8f, UiThemeHelper.GetRarityColor(item.Rarity));
                    }
                }
            }

            if (WorldMapService.CustomWaypointXZ is { } dWp)
            {
                Vector3 dWpPos = new(dWp.X, 0f, dWp.Y);
                if (arena.IsInsideBounds(dWpPos))
                {
                    Vector2 wpScreen = ToDungeonPx(mapRect, arena, dWpPos);
                    if (player is not null)
                    {
                        Vector2 pStart = ToDungeonPx(mapRect, arena, player.GlobalPosition);
                        DrawDashedLine(pStart, wpScreen, new Color(1.0f, 0.86f, 0.36f, 0.72f), 2.0f, 6.0f);
                    }
                    Vector2[] pin =
                    {
                        wpScreen + new Vector2(0f, -8f),
                        wpScreen + new Vector2(5.5f, -1.5f),
                        wpScreen + new Vector2(0f, 6f),
                        wpScreen + new Vector2(-5.5f, -1.5f)
                    };
                    DrawColoredPolygon(pin, UiThemeHelper.GoldAccent);
                }
            }

            if (player is not null)
            {
                Vector2 pScreen = ToDungeonPx(mapRect, arena, player.GlobalPosition);
                Vector2 heroDir = Vector2.Up;
                Vector3 ff = player.FacingForwardFlat;
                if (new Vector2(ff.X, ff.Z).LengthSquared() > 0.001f)
                {
                    heroDir = new Vector2(ff.X, ff.Z).Normalized();
                }

                Vector2 perp = new(-heroDir.Y, heroDir.X);
                Vector2[] arrow =
                {
                    pScreen + heroDir * 9.0f,
                    pScreen - heroDir * 5.8f + perp * 5.8f,
                    pScreen - heroDir * 2.8f,
                    pScreen - heroDir * 5.8f - perp * 5.8f
                };
                DrawCircle(pScreen, 10.0f, new Color(0.05f, 0.05f, 0.08f, 0.92f));
                DrawColoredPolygon(arrow, new Color(1.0f, 0.95f, 0.45f));
                DrawStringOutline(font, pScreen + new Vector2(11f, 4f), "YOU", HorizontalAlignment.Left, -1f, 11, 4, Colors.Black);
                DrawString(font, pScreen + new Vector2(11f, 4f), "YOU", HorizontalAlignment.Left, -1f, 11, new Color(1.0f, 0.95f, 0.45f));
            }

            DrawStringOutline(font, new Vector2(mapRect.Position.X + mapRect.Size.X * 0.5f - 26f, mapRect.Position.Y + 18f), "▲ NORTH", HorizontalAlignment.Left, -1f, 12, 4, Colors.Black);
            DrawString(font, new Vector2(mapRect.Position.X + mapRect.Size.X * 0.5f - 26f, mapRect.Position.Y + 18f), "▲ NORTH", HorizontalAlignment.Left, -1f, 12, UiThemeHelper.GoldAccent);
        }

        private void DrawRoadsideSignpostMarker(Vector2 sp, bool unlocked, bool isSelected, bool isHovered, bool pointRight)
        {
            float r = isSelected || isHovered ? 9.6f : 8.2f;
            Color bg = unlocked
                ? new Color(0.04f, 0.11f, 0.16f, 0.96f)
                : new Color(0.07f, 0.08f, 0.10f, 0.92f);
            Color ringCol = isSelected
                ? Colors.White
                : unlocked
                    ? UiThemeHelper.CraftedCyan
                    : new Color(0.48f, 0.50f, 0.54f, 0.85f);

            DrawCircle(sp, r, bg);
            DrawArc(sp, r, 0f, Mathf.Tau, 18, ringCol, isSelected || isHovered ? 2.2f : 1.8f);

            // Vertical signpost mast + directional wooden arrow board
            Color postCol = unlocked ? UiThemeHelper.PaleGoldText : new Color(0.58f, 0.58f, 0.60f);
            Color boardCol = unlocked ? UiThemeHelper.GoldAccent : new Color(0.48f, 0.48f, 0.52f);
            DrawLine(sp + new Vector2(0f, -4.8f), sp + new Vector2(0f, 5.2f), postCol, 1.8f);

            float dir = pointRight ? 1f : -1f;
            Vector2[] arrowBoard =
            {
                sp + new Vector2(-4.2f * dir, -4.0f),
                sp + new Vector2(2.6f * dir, -4.0f),
                sp + new Vector2(5.2f * dir, -1.6f),
                sp + new Vector2(2.6f * dir, 0.8f),
                sp + new Vector2(-4.2f * dir, 0.8f)
            };
            DrawColoredPolygon(arrowBoard, boardCol);
        }

        private void DrawMapLabelPill(
            Font font,
            Rect2 mapRect,
            Vector2 centerPos,
            string text,
            Color textColor,
            Color borderColor,
            int fontSize)
        {
            Vector2 ts = font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize);
            Vector2 pillSize = new(ts.X + 10f, fontSize + 6f);
            float minX = mapRect.Position.X + 5f;
            float maxX = MathF.Max(minX, mapRect.End.X - pillSize.X - 5f);
            float minY = mapRect.Position.Y + 5f;
            float maxY = MathF.Max(minY, mapRect.End.Y - pillSize.Y - 5f);
            Vector2 topLeft = new(
                Mathf.Clamp(centerPos.X - (pillSize.X * 0.5f), minX, maxX),
                Mathf.Clamp(centerPos.Y - (pillSize.Y * 0.5f), minY, maxY));

            Rect2 pillRect = new(topLeft, pillSize);
            DrawRect(pillRect, new Color(0.025f, 0.032f, 0.048f, 0.88f), true);
            DrawRect(pillRect, borderColor, false, 1.0f);
            DrawString(font, new Vector2(topLeft.X + 5f, topLeft.Y + fontSize + 1f), text, HorizontalAlignment.Left, -1f, fontSize, textColor);
        }

        private void DrawZoneDividerLine(Rect2 mapRect, float worldZ, string label, bool alignRight)
        {
            Vector2 left = WorldToScreen(mapRect, new Vector2(WorldMapService.WorldMinX, worldZ));
            Vector2 right = WorldToScreen(mapRect, new Vector2(WorldMapService.WorldMaxX, worldZ));
            DrawDashedLine(left, right, new Color(0.88f, 0.80f, 0.58f, 0.25f), 1.0f, 5.0f);

            Font font = ThemeDB.FallbackFont;
            Vector2 ts = font.GetStringSize(label, HorizontalAlignment.Left, -1f, 10);
            Vector2 pos = alignRight
                ? new Vector2(right.X - ts.X - 8f, right.Y - 4f)
                : left + new Vector2(6f, -4f);
            DrawStringOutline(font, pos, label, HorizontalAlignment.Left, -1f, 10, 3, new Color(0f, 0f, 0f, 0.88f));
            DrawString(font, pos, label, HorizontalAlignment.Left, -1f, 10, new Color(0.88f, 0.82f, 0.66f, 0.82f));
        }

        private Rect2 ComputeAspectMapRect()
        {
            float pad = 10f;
            Vector2 avail = new(MathF.Max(64f, Size.X - pad * 2f), MathF.Max(64f, Size.Y - pad * 2f));
            float targetAspect = WorldMapService.WorldWidth / WorldMapService.WorldDepth;

            float drawW = avail.Y * targetAspect;
            float drawH = avail.Y;
            if (drawW > avail.X)
            {
                drawW = avail.X;
                drawH = avail.X / targetAspect;
            }

            Vector2 origin = (Size - new Vector2(drawW, drawH)) * 0.5f;
            return new Rect2(origin, new Vector2(drawW, drawH));
        }

        private static Vector2 WorldToScreen(Rect2 mapRect, Vector2 worldXZ)
        {
            Vector2 uv = WorldMapService.WorldXZToMapUv(worldXZ);
            return mapRect.Position + new Vector2(uv.X * mapRect.Size.X, uv.Y * mapRect.Size.Y);
        }
    }
}

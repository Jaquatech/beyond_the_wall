using System;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Enemies;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Full-screen interactive Cartographer's World Map toggled via <c>toggle_map</c> (<c>[M]</c>),
/// displaying the entire 500m × 840m Lapland Frontier, all 8 Points of Interest with level ranges,
/// live enemy/elite/boss positions, Deathstone location, and click-to-place custom Waypoint pins.
/// </summary>
public partial class WorldMapPanel : Control
{
    public event Action? CloseRequested;

    private FullMapCanvas _mapCanvas = null!;
    private FramedArtBannerControl _poiPreviewBanner = null!;
    private RichTextLabel _poiDetailText = null!;
    private Label _waypointStatusLabel = null!;
    private Button _clearWaypointButton = null!;

    private bool _showEnemies = true;
    private bool _showPoiLabels = true;
    private MapPoiDefinition? _selectedPoi;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        _selectedPoi = WorldMapService.PointsOfInterest[0];
        BuildLayout();
        WorldMapService.WaypointChanged += RefreshDetails;
        Refresh();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        WorldMapService.WaypointChanged -= RefreshDetails;
    }

    public void Refresh()
    {
        RefreshDetails();
        _mapCanvas?.QueueRedraw();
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
        outerMargin.AddThemeConstantOverride("margin_left", 80);
        outerMargin.AddThemeConstantOverride("margin_right", 80);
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

        // Header
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 14);
        rootVBox.AddChild(headerRow);

        Label title = UiThemeHelper.CreateSectionHeader("WORLD MAP  —  ACT I: THE LAPLAND FRONTIER (SOUTH OF ROUTAMUURI)", 21);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(title);

        Label hint = UiThemeHelper.CreateStyledLabel("Left-Click Map: Set Waypoint Pin  •  Right-Click: Clear Pin", UiThemeHelper.MutedText, 13);
        headerRow.AddChild(hint);

        var closeBtn = new Button { Text = "Close [M / Esc]" };
        UiThemeHelper.ApplyButtonTheme(closeBtn, fontSize: 14);
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        headerRow.AddChild(closeBtn);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        // Split: Left Interactive Map Canvas | Right Region Directory & Legend
        var split = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        split.AddThemeConstantOverride("separation", 18);
        rootVBox.AddChild(split);

        var mapFrame = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.25f
        };
        mapFrame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 12, 12));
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
            SizeFlagsStretchRatio = 0.85f
        };
        rightPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 12));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        rightPanel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("POINTS OF INTEREST (CLICK TO PIN)", 15));

        var poiScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.15f,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        vbox.AddChild(poiScroll);

        var poiList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        poiList.AddThemeConstantOverride("separation", 6);
        poiScroll.AddChild(poiList);

        foreach (MapPoiDefinition poi in WorldMapService.PointsOfInterest)
        {
            var btn = new Button
            {
                Text = $"{poi.Name}   [{poi.LevelLabel}]",
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(0f, 36f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            UiThemeHelper.ApplyCardButtonTheme(btn, poi.MarkerColor, isSelected: false, paddingH: 10, paddingV: 6);
            btn.AddThemeColorOverride("font_color", UiThemeHelper.PaleGoldText);
            btn.AddThemeFontSizeOverride("font_size", 13);
            MapPoiDefinition captured = poi;
            btn.Pressed += () =>
            {
                _selectedPoi = captured;
                WorldMapService.SetCustomWaypoint(captured.WorldXZ);
                Refresh();
            };
            poiList.AddChild(btn);
        }

        // Layer toggles
        var toggleRow = new HBoxContainer();
        toggleRow.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(toggleRow);

        var enemiesToggle = new CheckBox { Text = "50m Enemy Radar", ButtonPressed = true };
        enemiesToggle.AddThemeColorOverride("font_color", UiThemeHelper.ParchmentText);
        enemiesToggle.Toggled += pressed => { _showEnemies = pressed; _mapCanvas.QueueRedraw(); };
        toggleRow.AddChild(enemiesToggle);

        var labelsToggle = new CheckBox { Text = "Show POI Names", ButtonPressed = true };
        labelsToggle.AddThemeColorOverride("font_color", UiThemeHelper.ParchmentText);
        labelsToggle.Toggled += pressed => { _showPoiLabels = pressed; _mapCanvas.QueueRedraw(); };
        toggleRow.AddChild(labelsToggle);

        vbox.AddChild(UiThemeHelper.CreateDivider());
        vbox.AddChild(UiThemeHelper.CreateSectionHeader("SELECTED LOCATION & WAYPOINT", 15));

        _poiPreviewBanner = new FramedArtBannerControl
        {
            ArtResPath = "res://Assets/Storyboards/story_rovakyla_village.jpg",
            FrameColor = UiThemeHelper.GoldAccent,
            BottomScrimFraction = 0.28f,
            CustomMinimumSize = new Vector2(0f, 102f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        vbox.AddChild(_poiPreviewBanner);

        var detailCard = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.65f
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

        Label legendLabel = UiThemeHelper.CreateStyledLabel(
            "Legend:  📦 Runic Cache   •   ⛩ Seita Blessing   •   ☠ Cursed Cairn   •   🪧 Town Signpost",
            UiThemeHelper.PaleGoldText,
            11,
            wrap: true);
        vbox.AddChild(legendLabel);

        _waypointStatusLabel = UiThemeHelper.CreateStyledLabel("No custom waypoint active.", UiThemeHelper.GoldAccent, 13);
        vbox.AddChild(_waypointStatusLabel);

        var actionRow = new HBoxContainer();
        actionRow.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(actionRow);

        Label travelHint = UiThemeHelper.CreateStyledLabel(
            "🪧 Town Travel: Walk to any Roadside Signpost [E] or ride Valkko [Z]",
            UiThemeHelper.MutedText,
            12,
            wrap: true);
        travelHint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        actionRow.AddChild(travelHint);

        _clearWaypointButton = new Button
        {
            Text = "Clear Pin",
            CustomMinimumSize = new Vector2(110f, 38f)
        };
        UiThemeHelper.ApplyButtonTheme(_clearWaypointButton, fontSize: 13);
        _clearWaypointButton.Pressed += () => WorldMapService.SetCustomWaypoint(null);
        actionRow.AddChild(_clearWaypointButton);

        return rightPanel;
    }

    private void RefreshDetails()
    {
        if (_poiDetailText is null)
        {
            return;
        }

        if (_selectedPoi is { } poi)
        {
            bool explored = WorldMapService.IsWorldXZExplored(poi.WorldXZ)
                || poi.Kind is MapPoiKind.TownHub or MapPoiKind.BossGate;
            if (_poiPreviewBanner is not null)
            {
                _poiPreviewBanner.ArtResPath = poi.Kind switch
                {
                    MapPoiKind.TownHub => "res://Assets/Storyboards/story_rovakyla_village.jpg",
                    MapPoiKind.ForestDen => "res://Assets/Storyboards/story_ruska_wolves.jpg",
                    MapPoiKind.FrozenLake => "res://Assets/Storyboards/story_viking_drakkar.jpg",
                    MapPoiKind.Watchtower => "res://Assets/Storyboards/story_kainuu_watchtower.jpg",
                    MapPoiKind.BearWoods => "res://Assets/Storyboards/story_kontio_bear_woods.jpg",
                    MapPoiKind.Mire => "res://Assets/Storyboards/story_permafrost_excavation.jpg",
                    MapPoiKind.SacredStones => "res://Assets/Storyboards/story_seven_seita.jpg",
                    MapPoiKind.BossGate => "res://Assets/Storyboards/story_routamuuri_wall.jpg",
                    _ => "res://Assets/Storyboards/story_rovakyla_village.jpg"
                };
                _poiPreviewBanner.FrameColor = explored ? poi.MarkerColor : UiThemeHelper.IronBorder;
                _poiPreviewBanner.BottomScrimFraction = explored ? 0.25f : 0.82f;
                _poiPreviewBanner.QueueRedraw();
            }
            string hex = poi.MarkerColor.ToHtml(false);
            Vector3 playerPos = PlayerController3D.Instance?.GlobalPosition ?? Vector3.Zero;
            float dist = new Vector2(playerPos.X - poi.WorldXZ.X, playerPos.Z - poi.WorldXZ.Y).Length();
            int pct = WorldMapService.GetExploredPercentage();

            string desc = explored
                ? UiThemeHelper.EscapeBbcode(poi.Description)
                : "Uncharted territory shrouded in fog — travel there to reveal terrain and local details.";

            _poiDetailText.Text =
                $"[b][color=#{hex}]{UiThemeHelper.EscapeBbcode(poi.Name)}[/color][/b]   [color=#d8b455]({UiThemeHelper.EscapeBbcode(poi.LevelLabel)})[/color]\n" +
                $"[color=#96948c]Distance: {Mathf.RoundToInt(dist)}m  •  Coords ({poi.WorldXZ.X:0}, {poi.WorldXZ.Y:0})  •  Frontier Explored: {pct}%[/color]\n\n" +
                $"[color=#e2ddd2]{desc}[/color]";
        }

        if (WorldMapService.CustomWaypointXZ is { } wp)
        {
            Vector3 playerPos = PlayerController3D.Instance?.GlobalPosition ?? Vector3.Zero;
            float dist = new Vector2(playerPos.X - wp.X, playerPos.Z - wp.Y).Length();
            _waypointStatusLabel.Text = $"📍 Active Waypoint Pin at ({wp.X:0}, {wp.Y:0}) — {Mathf.RoundToInt(dist)}m away";
            _clearWaypointButton.Disabled = false;
        }
        else
        {
            _waypointStatusLabel.Text = "Click anywhere on the map or a POI above to place a Waypoint Pin.";
            _clearWaypointButton.Disabled = true;
        }

        _mapCanvas?.QueueRedraw();
    }

    private sealed partial class FullMapCanvas : Control
    {
        private readonly WorldMapPanel _owner;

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
            if (@event is not InputEventMouseButton { Pressed: true } mb)
            {
                return;
            }

            Rect2 mapRect = ComputeAspectMapRect();
            if (!mapRect.HasPoint(mb.Position))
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
                Vector2 uv = (mb.Position - mapRect.Position) / mapRect.Size;
                Vector2 worldXZ = WorldMapService.MapUvToWorldXZ(uv);

                // Snap to nearby POI if clicked within 18px
                foreach (MapPoiDefinition poi in WorldMapService.PointsOfInterest)
                {
                    Vector2 poiPx = WorldToScreen(mapRect, poi.WorldXZ);
                    if (poiPx.DistanceTo(mb.Position) <= 18f)
                    {
                        _owner._selectedPoi = poi;
                        worldXZ = poi.WorldXZ;
                        break;
                    }
                }

                WorldMapService.SetCustomWaypoint(worldXZ);
                _owner.RefreshDetails();
                AcceptEvent();
            }
        }

        public override void _Draw()
        {
            Rect2 fullRect = new(Vector2.Zero, Size);
            DrawRect(fullRect, new Color(0.045f, 0.05f, 0.065f, 1f), true);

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

            // Subtle 50m Enemy Detection Radar circle around the player
            if (_owner._showEnemies)
            {
                float radarPx = (WorldMapService.EnemyRadarRadiusMeters / WorldMapService.WorldWidth) * mapRect.Size.X;
                DrawArc(WorldToScreen(mapRect, playerXZ), radarPx, 0f, Mathf.Tau, 32, new Color(0.95f, 0.78f, 0.34f, 0.25f), 1.0f);
            }

            // 2. Sub-zone horizontal level band guide lines
            DrawZoneDividerLine(mapRect, -140f, "Kainuu Bandit Pass (Lv 5–9)");
            DrawZoneDividerLine(mapRect, -340f, "Mustaneva Frozen Fen (Lv 10–15)");
            DrawZoneDividerLine(mapRect, -540f, "Routamuuri Approaches (Lv 16–20)");
            DrawZoneDividerLine(mapRect, -725f, "THE ROUTAMUURI WALL");

            // 3. Live Enemies (ONLY within 50m radar radius!) & Dropped Loot (in explored / nearby area)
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
                        if (!WorldMapService.IsWorldXZExplored(dropXZ))
                        {
                            continue;
                        }
                        Vector2 p = WorldToScreen(mapRect, dropXZ);
                        DrawCircle(p, item.Rarity >= ItemRarity.Legendary ? 4.8f : 3.2f, UiThemeHelper.GetRarityColor(item.Rarity));
                    }
                }

                // Unopened Runic Treasure Caches in explored areas
                foreach (Node n in tree.GetNodesInGroup("runic_caches"))
                {
                    if (n is RunicCache3D cache && IsInstanceValid(cache) && !cache.IsOpenedForActiveHero)
                    {
                        Vector2 cacheXZ = new(cache.GlobalPosition.X, cache.GlobalPosition.Z);
                        if (!WorldMapService.IsWorldXZExplored(cacheXZ))
                        {
                            continue;
                        }
                        Vector2 cp = WorldToScreen(mapRect, cacheXZ);
                        DrawRect(new Rect2(cp - new Vector2(4.5f, 3.5f), new Vector2(9f, 7f)), new Color(0.05f, 0.08f, 0.12f, 0.95f), true);
                        DrawRect(new Rect2(cp - new Vector2(4.5f, 3.5f), new Vector2(9f, 7f)), UiThemeHelper.CraftedCyan, false, 1.5f);
                    }
                }

                // Ready Ancient Sámi Seita Blessing Shrines in explored areas
                foreach (Node n in tree.GetNodesInGroup("seita_shrines"))
                {
                    if (n is SeitaShrine3D shrine && IsInstanceValid(shrine) && shrine.IsReady)
                    {
                        Vector2 shrineXZ = new(shrine.GlobalPosition.X, shrine.GlobalPosition.Z);
                        if (!WorldMapService.IsWorldXZExplored(shrineXZ))
                        {
                            continue;
                        }
                        Vector2 sp = WorldToScreen(mapRect, shrineXZ);
                        Color scol = SeitaShrine3D.GetBlessingAccentColor(shrine.Kind);
                        WorldMapService.DrawPoiGlyph(this, sp, MapPoiKind.SacredStones, scol, 5.2f);
                    }
                }

                // Unpurified Cursed Kalma Cairns in explored areas
                foreach (Node n in tree.GetNodesInGroup("cursed_cairns"))
                {
                    if (n is CursedCairnEvent3D cairn && IsInstanceValid(cairn) && !cairn.IsPurifiedForActiveHero)
                    {
                        Vector2 cairnXZ = new(cairn.GlobalPosition.X, cairn.GlobalPosition.Z);
                        if (!WorldMapService.IsWorldXZExplored(cairnXZ))
                        {
                            continue;
                        }
                        Vector2 cp = WorldToScreen(mapRect, cairnXZ);
                        WorldMapService.DrawPoiGlyph(this, cp, MapPoiKind.BossGate, new Color(1.0f, 0.26f, 0.30f), 5.6f);
                    }
                }
            }

            // Discovered Wilderness Roadside Signpost Waystones ([E] Town Travel)
            if (LaplandWorldBuilder.Instance is { } worldBuilder)
            {
                foreach (LaplandWorldBuilder.RoadsideSignpostInfo sign in worldBuilder.RoadsideSignposts)
                {
                    if (sign.IsTownCrossroad)
                    {
                        continue;
                    }
                    Vector2 signXZ = new(sign.WorldPosition.X, sign.WorldPosition.Z);
                    if (!WorldMapService.IsWorldXZExplored(signXZ))
                    {
                        continue;
                    }
                    Vector2 sp = WorldToScreen(mapRect, signXZ);
                    DrawCircle(sp, 5.2f, new Color(0.08f, 0.06f, 0.02f, 0.92f));
                    DrawArc(sp, 5.2f, 0f, Mathf.Tau, 14, new Color(1.0f, 0.84f, 0.36f), 1.5f);
                }
            }

            // 4. Named Points of Interest (revealed when explored, plus Town Hub & North Gate landmarks)
            Font font = ThemeDB.FallbackFont;
            foreach (MapPoiDefinition poi in WorldMapService.PointsOfInterest)
            {
                bool poiExplored = WorldMapService.IsWorldXZExplored(poi.WorldXZ)
                    || poi.Kind is MapPoiKind.TownHub or MapPoiKind.BossGate;
                Vector2 p = WorldToScreen(mapRect, poi.WorldXZ);
                bool selected = _owner._selectedPoi?.Id == poi.Id;
                if (selected)
                {
                    DrawArc(p, 11.5f, 0f, Mathf.Tau, 24, UiThemeHelper.GoldAccent, 2.0f);
                }

                if (!poiExplored)
                {
                    DrawCircle(p, 5.5f, new Color(0.08f, 0.09f, 0.12f, 0.88f));
                    DrawArc(p, 5.5f, 0f, Mathf.Tau, 14, new Color(0.55f, 0.54f, 0.50f, 0.72f), 1.4f);
                    DrawString(font, p + new Vector2(-3f, 4f), "?", HorizontalAlignment.Left, -1f, 11, new Color(0.68f, 0.66f, 0.60f));
                    continue;
                }

                WorldMapService.DrawPoiGlyph(this, p, poi.Kind, poi.MarkerColor, 6.8f);

                if (_owner._showPoiLabels)
                {
                    string label = $"{poi.Name} ({poi.LevelLabel})";
                    Vector2 textPos = p + new Vector2(10f, 4f);
                    if (poi.WorldXZ.X > 60f)
                    {
                        textPos = p + new Vector2(-152f, -10f);
                    }
                    else if (MathF.Abs(poi.WorldXZ.X) < 30f && poi.WorldXZ.Y < -600f)
                    {
                        textPos = p + new Vector2(-95f, 18f);
                    }
                    DrawStringOutline(font, textPos, label, HorizontalAlignment.Left, -1f, 11, 4, new Color(0.03f, 0.04f, 0.06f, 0.95f));
                    DrawString(font, textPos, label, HorizontalAlignment.Left, -1f, 11, UiThemeHelper.PaleGoldText);
                }
            }

            // 5. Quest Giver / Turn-In NPC (! / ?) Markers (shown when explored or actively ready to turn in) & Active Deathstone
            CharacterSaveData? activeChar = GameSession.Instance?.ActiveCharacter;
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

                DrawCircle(np, 7.5f, new Color(0.04f, 0.05f, 0.08f, 0.95f));
                DrawArc(np, 7.5f, 0f, Mathf.Tau, 18, mCol, 1.8f);
                DrawString(font, np + new Vector2(-3.2f, 4.5f), sym, HorizontalAlignment.Left, -1f, 13, mCol);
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
                DrawStringOutline(font, p + new Vector2(9f, 4f), "Kalmakivi (Deathstone)", HorizontalAlignment.Left, -1f, 12, 4, Colors.Black);
                DrawString(font, p + new Vector2(9f, 4f), "Kalmakivi (Deathstone)", HorizontalAlignment.Left, -1f, 12, new Color(0.55f, 0.96f, 1.0f));
            }

            // 6. Custom Golden Waypoint Pin & Dashed Guide Line from Player
            Vector2 playerScreen = WorldToScreen(mapRect, playerXZ);

            if (WorldMapService.CustomWaypointXZ is { } wp)
            {
                Vector2 wpScreen = WorldToScreen(mapRect, wp);
                DrawDashedLine(playerScreen, wpScreen, new Color(1.0f, 0.86f, 0.36f, 0.72f), 2.0f, 6.0f);

                Vector2[] pin =
                {
                    wpScreen + new Vector2(0f, -9f),
                    wpScreen + new Vector2(6.5f, -2f),
                    wpScreen + new Vector2(0f, 7f),
                    wpScreen + new Vector2(-6.5f, -2f)
                };
                DrawCircle(wpScreen, 8.5f, new Color(0.08f, 0.06f, 0.02f, 0.92f));
                DrawColoredPolygon(pin, UiThemeHelper.GoldAccent);
            }

            // 7. Player Hero Arrow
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
                playerScreen + heroDir * 9.5f,
                playerScreen - heroDir * 6.0f + perp * 6.0f,
                playerScreen - heroDir * 3.0f,
                playerScreen - heroDir * 6.0f - perp * 6.0f
            };
            DrawCircle(playerScreen, 10.5f, new Color(0.05f, 0.05f, 0.08f, 0.90f));
            DrawColoredPolygon(heroArrow, new Color(1.0f, 0.95f, 0.45f));
            DrawStringOutline(font, playerScreen + new Vector2(11f, 4f), "YOU", HorizontalAlignment.Left, -1f, 12, 4, Colors.Black);
            DrawString(font, playerScreen + new Vector2(11f, 4f), "YOU", HorizontalAlignment.Left, -1f, 12, new Color(1.0f, 0.95f, 0.45f));

            // Ornate Cartographer's Bronze Frame, Corner Rivets & Compass Rose Emblem
            DrawRect(mapRect, UiThemeHelper.BronzeBorder, false, 2.2f);
            DrawRect(mapRect.Grow(-4f), new Color(0.95f, 0.82f, 0.45f, 0.34f), false, 1.0f);
            DrawCircle(mapRect.Position + new Vector2(6f, 6f), 2.4f, UiThemeHelper.PaleGoldText);
            DrawCircle(new Vector2(mapRect.End.X - 6f, mapRect.Position.Y + 6f), 2.4f, UiThemeHelper.PaleGoldText);
            DrawCircle(new Vector2(mapRect.Position.X + 6f, mapRect.End.Y - 6f), 2.4f, UiThemeHelper.PaleGoldText);
            DrawCircle(mapRect.End - new Vector2(6f, 6f), 2.4f, UiThemeHelper.PaleGoldText);

            Vector2 roseCenter = mapRect.Position + new Vector2(28f, 30f);
            DrawCircle(roseCenter, 16f, new Color(0.04f, 0.045f, 0.065f, 0.88f));
            DrawArc(roseCenter, 16f, 0f, Mathf.Tau, 24, UiThemeHelper.BronzeBorder, 1.5f, true);
            Vector2[] northSpike = { roseCenter + new Vector2(0f, -13f), roseCenter + new Vector2(3.5f, 0f), roseCenter + new Vector2(-3.5f, 0f) };
            Vector2[] southSpike = { roseCenter + new Vector2(0f, 13f), roseCenter + new Vector2(3.0f, 0f), roseCenter + new Vector2(-3.0f, 0f) };
            DrawColoredPolygon(northSpike, UiThemeHelper.GoldAccent);
            DrawColoredPolygon(southSpike, UiThemeHelper.IronBorder);
            DrawLine(roseCenter + new Vector2(-11f, 0f), roseCenter + new Vector2(11f, 0f), UiThemeHelper.BronzeBorder, 1.6f);

            // Cardinal N / S headers
            DrawStringOutline(font, new Vector2(mapRect.Position.X + mapRect.Size.X * 0.5f - 26f, mapRect.Position.Y + 18f), "▲ NORTH", HorizontalAlignment.Left, -1f, 12, 4, Colors.Black);
            DrawString(font, new Vector2(mapRect.Position.X + mapRect.Size.X * 0.5f - 26f, mapRect.Position.Y + 18f), "▲ NORTH", HorizontalAlignment.Left, -1f, 12, UiThemeHelper.GoldAccent);
        }

        private void DrawZoneDividerLine(Rect2 mapRect, float worldZ, string label)
        {
            Vector2 left = WorldToScreen(mapRect, new Vector2(WorldMapService.WorldMinX, worldZ));
            Vector2 right = WorldToScreen(mapRect, new Vector2(WorldMapService.WorldMaxX, worldZ));
            DrawDashedLine(left, right, new Color(0.88f, 0.80f, 0.58f, 0.28f), 1.0f, 5.0f);

            Font font = ThemeDB.FallbackFont;
            DrawStringOutline(font, left + new Vector2(6f, -4f), label, HorizontalAlignment.Left, -1f, 10, 3, new Color(0f, 0f, 0f, 0.85f));
            DrawString(font, left + new Vector2(6f, -4f), label, HorizontalAlignment.Left, -1f, 10, new Color(0.88f, 0.82f, 0.66f, 0.82f));
        }

        private Rect2 ComputeAspectMapRect()
        {
            float pad = 12f;
            Vector2 avail = new(MathF.Max(64f, Size.X - pad * 2f), MathF.Max(64f, Size.Y - pad * 2f));
            float targetAspect = WorldMapService.WorldWidth / WorldMapService.WorldDepth; // ~0.59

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

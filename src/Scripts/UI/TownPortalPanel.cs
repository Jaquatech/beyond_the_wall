using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Rovakylä Town Waystone Portal destination modal (<c>[E]</c> at the Town Portal arch or <c>[V]</c> in town),
/// allowing instant travel from Rovakylä Village out to any Frontier Roadside Signpost the hero has already discovered.
/// </summary>
public partial class TownPortalPanel : Control
{
    public event Action? CloseRequested;

    private Label _subtitleCountLabel = null!;
    private FramedArtBannerControl _previewBanner = null!;
    private Label _previewTitleLabel = null!;
    private Label _previewMetaLabel = null!;
    private Button _travelSelectedButton = null!;
    private VBoxContainer _destinationsList = null!;

    private int _selectedIndex;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        BuildLayout();
        Refresh();
    }

    public void Refresh()
    {
        if (_destinationsList is null || !Visible)
        {
            return;
        }

        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;
        if (character is null || world is null)
        {
            return;
        }

        world.SyncDiscoveredSignpostsFromFog(character);

        var wildernessSigns = new List<LaplandWorldBuilder.RoadsideSignpostInfo>();
        foreach (LaplandWorldBuilder.RoadsideSignpostInfo s in world.RoadsideSignposts)
        {
            if (!s.IsTownCrossroad)
            {
                wildernessSigns.Add(s);
            }
        }

        if (wildernessSigns.Count == 0)
        {
            return;
        }

        if (_selectedIndex < 0 || _selectedIndex >= wildernessSigns.Count)
        {
            _selectedIndex = 0;
            for (int i = 0; i < wildernessSigns.Count; i++)
            {
                if (world.IsSignpostDiscovered(character, wildernessSigns[i]))
                {
                    _selectedIndex = i;
                    break;
                }
            }
        }

        int discoveredCount = 0;
        foreach (var s in wildernessSigns)
        {
            if (world.IsSignpostDiscovered(character, s))
            {
                discoveredCount++;
            }
        }

        _subtitleCountLabel.Text =
            $"{discoveredCount} / {wildernessSigns.Count} Frontier Roadside Signposts Attuned   •   Explore a signpost once on foot or Valkko [Z] to unlock portal travel!";

        foreach (Node child in _destinationsList.GetChildren())
        {
            child.QueueFree();
        }

        for (int i = 0; i < wildernessSigns.Count; i++)
        {
            int captured = i;
            LaplandWorldBuilder.RoadsideSignpostInfo sign = wildernessSigns[i];
            bool discovered = world.IsSignpostDiscovered(character, sign);
            bool isSelected = i == _selectedIndex;

            var rowBtn = new Button
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 56f)
            };
            Color border = !discovered
                ? new Color(0.26f, 0.28f, 0.32f)
                : isSelected
                    ? UiThemeHelper.CraftedCyan
                    : UiThemeHelper.BronzeBorder;
            UiThemeHelper.ApplyCardButtonTheme(rowBtn, border, isSelected: isSelected, paddingH: 10, paddingV: 6);
            rowBtn.Pressed += () =>
            {
                _selectedIndex = captured;
                Refresh();
            };

            var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 10);
            margin.AddThemeConstantOverride("margin_right", 10);
            margin.AddThemeConstantOverride("margin_top", 5);
            margin.AddThemeConstantOverride("margin_bottom", 5);
            rowBtn.AddChild(margin);

            var hbox = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            hbox.AddThemeConstantOverride("separation", 10);
            margin.AddChild(hbox);

            var textCol = new VBoxContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            textCol.AddThemeConstantOverride("separation", 2);
            hbox.AddChild(textCol);

            string icon = discovered ? "🌀" : "🔒";
            Label titleLbl = UiThemeHelper.CreateStyledLabel(
                $"{icon}  {sign.Title}",
                discovered ? (isSelected ? UiThemeHelper.CraftedCyan : UiThemeHelper.PaleGoldText) : UiThemeHelper.MutedText,
                14);
            titleLbl.MouseFilter = MouseFilterEnum.Ignore;
            textCol.AddChild(titleLbl);

            int distM = Mathf.RoundToInt(new Vector2(sign.WorldPosition.X, sign.WorldPosition.Z).Length());
            string sub = discovered
                ? $"{sign.ZoneSummary}   •   {distM}m from Rovakylä"
                : $"Undiscovered ({sign.ZoneSummary}) — Reach this signpost once to attune it.";
            Label subLbl = UiThemeHelper.CreateStyledLabel(sub, discovered ? UiThemeHelper.ParchmentText : UiThemeHelper.MutedText, 11, wrap: true);
            subLbl.MouseFilter = MouseFilterEnum.Ignore;
            textCol.AddChild(subLbl);

            if (discovered)
            {
                var quickBtn = new Button
                {
                    Text = "Portal →",
                    CustomMinimumSize = new Vector2(96f, 40f),
                    SizeFlagsVertical = SizeFlags.ShrinkCenter
                };
                UiThemeHelper.ApplyButtonTheme(quickBtn, isPrimary: isSelected, fontSize: 13);
                LaplandWorldBuilder.RoadsideSignpostInfo targetSign = sign;
                quickBtn.Pressed += () => TravelToSignpost(targetSign);
                var rowWrapper = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                rowWrapper.AddThemeConstantOverride("separation", 8);
                rowWrapper.AddChild(rowBtn);
                rowWrapper.AddChild(quickBtn);
                _destinationsList.AddChild(rowWrapper);
            }
            else
            {
                _destinationsList.AddChild(rowBtn);
            }
        }

        // Selected Destination Preview Card
        LaplandWorldBuilder.RoadsideSignpostInfo active = wildernessSigns[_selectedIndex];
        bool activeUnlocked = world.IsSignpostDiscovered(character, active);
        _previewBanner.ArtResPath = active.ArtResPath;
        _previewBanner.FrameColor = activeUnlocked ? UiThemeHelper.CraftedCyan : UiThemeHelper.IronBorder;
        _previewBanner.QueueRedraw();

        _previewTitleLabel.Text = activeUnlocked ? $"🌀 {active.Title}" : $"🔒 {active.Title} (Unattuned)";
        _previewTitleLabel.AddThemeColorOverride("font_color", activeUnlocked ? UiThemeHelper.CraftedCyan : UiThemeHelper.MutedText);
        _previewMetaLabel.Text = activeUnlocked
            ? $"{active.ZoneSummary}  •  Step through Rovakylä's Waystone Arch to arrive directly at this frontier signpost."
            : "This frontier signpost has not been visited yet. Ride north on foot or Valkko [Z] once to attune its rune-lantern!";

        _travelSelectedButton.Disabled = !activeUnlocked;
        _travelSelectedButton.Text = activeUnlocked
            ? $"🌀 Step Through Portal to {active.Title}"
            : "🔒 Reach Signpost Once to Unlock";
        UiThemeHelper.ApplyButtonTheme(_travelSelectedButton, isPrimary: activeUnlocked, fontSize: 15);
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

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(880f, 650f)
        };
        card.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.CraftedCyan, 2, 6, 22, 18));
        center.AddChild(card);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 10);
        card.AddChild(rootVBox);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 12);
        rootVBox.AddChild(headerRow);

        Label hdr = UiThemeHelper.CreateSectionHeader("🌀 ROVAKYLÄ FRONTIER WAYSTONE PORTAL", 21);
        hdr.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(hdr);

        var closeBtn = new Button { Text = "Close [V / Esc]" };
        UiThemeHelper.ApplyButtonTheme(closeBtn, fontSize: 13);
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        headerRow.AddChild(closeBtn);

        _subtitleCountLabel = UiThemeHelper.CreateStyledLabel("", UiThemeHelper.PaleGoldText, 12, wrap: true);
        rootVBox.AddChild(_subtitleCountLabel);

        // Painted Destination Scene Banner
        var bannerCard = new PanelContainer { CustomMinimumSize = new Vector2(0f, 132f) };
        bannerCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.BronzeBorder, 1, 4, 3, 3));
        rootVBox.AddChild(bannerCard);

        _previewBanner = new FramedArtBannerControl
        {
            ArtResPath = "res://Assets/Storyboards/story_ruska_wolves.jpg",
            FrameColor = UiThemeHelper.CraftedCyan,
            BottomScrimFraction = 0.72f,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        bannerCard.AddChild(_previewBanner);

        var bannerTextMargin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        bannerTextMargin.AddThemeConstantOverride("margin_left", 14);
        bannerTextMargin.AddThemeConstantOverride("margin_right", 14);
        bannerTextMargin.AddThemeConstantOverride("margin_bottom", 8);
        bannerCard.AddChild(bannerTextMargin);

        var bannerTextCol = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.End,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        bannerTextCol.AddThemeConstantOverride("separation", 2);
        bannerTextMargin.AddChild(bannerTextCol);

        _previewTitleLabel = UiThemeHelper.CreateStyledLabel("Ruska Birch Signpost", UiThemeHelper.CraftedCyan, 16);
        bannerTextCol.AddChild(_previewTitleLabel);

        _previewMetaLabel = UiThemeHelper.CreateStyledLabel("", UiThemeHelper.ParchmentText, 12, wrap: true);
        bannerTextCol.AddChild(_previewMetaLabel);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.BronzeBorder, 1.5f));

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        rootVBox.AddChild(scroll);

        _destinationsList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _destinationsList.AddThemeConstantOverride("separation", 7);
        scroll.AddChild(_destinationsList);

        _travelSelectedButton = new Button
        {
            Text = "🌀 Step Through Portal",
            CustomMinimumSize = new Vector2(0f, 44f)
        };
        UiThemeHelper.ApplyButtonTheme(_travelSelectedButton, isPrimary: true, fontSize: 15);
        _travelSelectedButton.Pressed += OnTravelSelectedPressed;
        rootVBox.AddChild(_travelSelectedButton);
    }

    private void OnTravelSelectedPressed()
    {
        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;
        if (character is null || world is null)
        {
            return;
        }

        var wilderness = new List<LaplandWorldBuilder.RoadsideSignpostInfo>();
        foreach (var s in world.RoadsideSignposts)
        {
            if (!s.IsTownCrossroad)
            {
                wilderness.Add(s);
            }
        }

        if (_selectedIndex >= 0 && _selectedIndex < wilderness.Count)
        {
            TravelToSignpost(wilderness[_selectedIndex]);
        }
    }

    private void TravelToSignpost(LaplandWorldBuilder.RoadsideSignpostInfo sign)
    {
        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;
        PlayerController3D? player = PlayerController3D.Instance;
        if (character is null || world is null || player is null)
        {
            return;
        }

        if (!world.IsSignpostDiscovered(character, sign))
        {
            return;
        }

        CloseRequested?.Invoke();
        world.TeleportPlayerFromTownToSignpost(player, sign);
    }
}

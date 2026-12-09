using System;
using System.Linq;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Celebratory Act I Completion Herald displayed when the champion defeats Vorna, unseals the Routamuuri Gate,
/// and steps across the northern threshold Beyond the Wall.
/// </summary>
public partial class ActOneVictoryOverlay : Control
{
    public event Action? ContinueAdventureRequested;

    private RichTextLabel _summaryText = null!;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        BuildLayout();
    }

    public void RefreshForHero(CharacterSaveData character)
    {
        if (_summaryText is null)
        {
            return;
        }

        int exploredPct = WorldMapService.GetExploredPercentage();
        int questsDone = character.CompletedQuestIds?.Count ?? 0;
        int cachesOpened = LaplandWorldBuilder.CountOpenedFrontierCaches(character);
        int cairnsPurified = character.CompletedCairnIds?.Count ?? 0;
        int avgItemPwr = character.EquippedItems is { Count: > 0 }
            ? (int)MathF.Round((float)character.EquippedItems.Values.Average(i => i.EffectiveItemPower))
            : 0;

        string classTitle = UiThemeHelper.FormatClassName(character.ClassType);
        _summaryText.Text =
            $"[center][font_size=17][b][color=#f0dcad]{UiThemeHelper.EscapeBbcode(character.CharacterName)}  —  Level {character.Level} {UiThemeHelper.EscapeBbcode(classTitle)}[/color][/b][/font_size]\n" +
            "[color=#96948c]Proven Champion of Rovakylä & Breaker of the Iron-Antlered Warden[/color][/center]\n\n" +
            $"[color=#d8b455]• Quests Completed:[/color] [color=#e2ddd2]{questsDone} / {QuestCatalog.Quests.Count}[/color]    " +
            $"[color=#d8b455]• Runic Caches Looted:[/color] [color=#e2ddd2]{cachesOpened} / {LaplandWorldBuilder.FrontierRunicCacheIds.Length}[/color]    " +
            $"[color=#d8b455]• Cursed Cairns:[/color] [color=#e2ddd2]{cairnsPurified} / 4[/color]\n" +
            $"[color=#d8b455]• Frontier Explored:[/color] [color=#e2ddd2]{exploredPct}%[/color]    " +
            $"[color=#d8b455]• Equipped Avg Item Power:[/color] [color=#5ee27a]{avgItemPwr}[/color]\n\n" +
            "[i][color=#c5d4ec]\"With a thunderous groan of ancient meteor-iron, the Great Doors of the Routamuuri part before you. " +
            "Ahead stretches cursed Pohjola—where sunless blizzards howl over Louhi's citadels and Kalma's legions march.\"[/color][/i]\n\n" +
            "[color=#96948c]Act I: The Lapland Frontier is complete! You may freely explore the frontier, finish any remaining quests or Runic Caches, and hone your gear up to +20% at Seppä Ilmari's Forge in preparation for Act II: Beyond the Wall.[/color]";
    }

    private void BuildLayout()
    {
        var scrim = new ColorRect
        {
            Color = new Color(0.02f, 0.03f, 0.05f, 0.88f),
            MouseFilter = MouseFilterEnum.Stop
        };
        scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(scrim);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(720f, 0f)
        };
        card.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 2, 8, 28, 24));
        center.AddChild(card);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 14);
        card.AddChild(vbox);

        Label title = UiThemeHelper.CreateSectionHeader("★  ACT I COMPLETE  —  BEYOND THE ROUTAMUURI  ★", 22);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(title);

        var gateArtBanner = new FramedArtBannerControl
        {
            ArtResPath = "res://Assets/Storyboards/story_routamuuri_wall.jpg",
            FrameColor = UiThemeHelper.GoldAccent,
            BottomScrimFraction = 0.25f,
            CustomMinimumSize = new Vector2(0f, 136f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        vbox.AddChild(gateArtBanner);

        vbox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        _summaryText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _summaryText.AddThemeFontSizeOverride("normal_font_size", 14);
        _summaryText.AddThemeFontSizeOverride("bold_font_size", 15);
        _summaryText.AddThemeFontSizeOverride("italics_font_size", 14);
        vbox.AddChild(_summaryText);

        vbox.AddChild(UiThemeHelper.CreateDivider());

        var continueBtn = new Button
        {
            Text = "Continue Exploring Act I & Mastering Gear (+20)",
            CustomMinimumSize = new Vector2(0f, 44f)
        };
        UiThemeHelper.ApplyButtonTheme(continueBtn, isPrimary: true, fontSize: 16);
        continueBtn.Pressed += () => ContinueAdventureRequested?.Invoke();
        vbox.AddChild(continueBtn);
    }
}

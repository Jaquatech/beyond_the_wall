using System;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Full Quest Journal panel toggled via <c>[J]</c>, listing Active Quests, Available Frontier Quests
/// (with NPC locations &amp; 1-click Map Pin), and Completed Quests.
/// </summary>
public partial class QuestJournalPanel : Control
{
    public event Action? CloseRequested;

    private VBoxContainer _questListContainer = null!;
    private RichTextLabel _chronicleBannerText = null!;
    private FramedArtBannerControl _questSceneBanner = null!;
    private RichTextLabel _detailText = null!;
    private Button _trackAndPinButton = null!;
    private string? _selectedQuestId = "q_trial_of_routamuuri";

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        BuildLayout();
        QuestService.QuestsUpdated += Refresh;
        Refresh();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        QuestService.QuestsUpdated -= Refresh;
    }

    public void Refresh()
    {
        if (_questListContainer is null)
        {
            return;
        }

        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        foreach (Node child in _questListContainer.GetChildren())
        {
            child.QueueFree();
        }

        if (character is null)
        {
            if (_chronicleBannerText is not null)
            {
                _chronicleBannerText.Text = "";
            }
            _detailText.Text = "[color=#96948c]No active character loaded.[/color]";
            _trackAndPinButton.Disabled = true;
            return;
        }

        QuestService.EnsureInitialized(character);
        RefreshChronicleBanner(character);

        AddSectionLabel("ACTIVE QUESTS");
        foreach (QuestDefinition q in QuestCatalog.Quests)
        {
            if (QuestService.IsQuestActive(character, q.QuestId))
            {
                bool ready = QuestService.AreAllObjectivesComplete(character, q);
                bool tracked = character.TrackedQuestId == q.QuestId;
                string badge = ready ? "★ Turn In" : tracked ? "◆ Tracked" : $"Lv {q.RecommendedLevel}";
                AddQuestRowButton(q, badge, ready ? new Color(0.50f, 0.96f, 0.58f) : UiThemeHelper.GoldAccent);
            }
        }

        AddSectionLabel("AVAILABLE IN FRONTIER");
        foreach (QuestDefinition q in QuestCatalog.Quests)
        {
            if (QuestService.IsQuestAvailableToAccept(character, q))
            {
                NpcDefinition? giver = QuestCatalog.GetNpc(q.GiverNpcId);
                AddQuestRowButton(q, $"! {giver?.DisplayName ?? "Villager"}", new Color(1.0f, 0.84f, 0.28f));
            }
        }

        AddSectionLabel("COMPLETED");
        foreach (QuestDefinition q in QuestCatalog.Quests)
        {
            if (QuestService.IsQuestCompleted(character, q.QuestId))
            {
                AddQuestRowButton(q, "✓ Done", UiThemeHelper.MutedText);
            }
        }

        AddSectionLabel("❖ ILLUSTRATED FRONTIER TALES");
        foreach (NordicStoryDefinition story in NordicStoryCatalog.Stories)
        {
            var storyBtn = new Button
            {
                Text = $"❖ {story.Title}",
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(0f, 36f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            UiThemeHelper.ApplyCardButtonTheme(storyBtn, UiThemeHelper.CraftedCyan, isSelected: false, paddingH: 10, paddingV: 5);
            storyBtn.AddThemeColorOverride("font_color", UiThemeHelper.PaleGoldText);
            storyBtn.AddThemeFontSizeOverride("font_size", 12);
            string sid = story.StoryId;
            storyBtn.Pressed += () => GameUiRoot.Instance?.OpenStoryScreen(sid);
            _questListContainer.AddChild(storyBtn);
        }

        RefreshDetailView(character);
    }

    private void BuildLayout()
    {
        var scrim = new ColorRect { Color = UiThemeHelper.DimScrim, MouseFilter = MouseFilterEnum.Stop };
        scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(scrim);

        var outerMargin = new MarginContainer();
        outerMargin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        outerMargin.AddThemeConstantOverride("margin_left", 96);
        outerMargin.AddThemeConstantOverride("margin_right", 96);
        outerMargin.AddThemeConstantOverride("margin_top", 54);
        outerMargin.AddThemeConstantOverride("margin_bottom", 54);
        AddChild(outerMargin);

        var masterPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        masterPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.BronzeBorder, 2, 6, 22, 18));
        outerMargin.AddChild(masterPanel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 12);
        masterPanel.AddChild(rootVBox);

        var headerRow = new HBoxContainer();
        rootVBox.AddChild(headerRow);

        Label header = UiThemeHelper.CreateSectionHeader("QUEST JOURNAL  —  TALES OF THE LAPLAND FRONTIER", 22);
        header.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(header);

        var closeBtn = new Button { Text = "Close [J / Esc]" };
        UiThemeHelper.ApplyButtonTheme(closeBtn, fontSize: 14);
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        headerRow.AddChild(closeBtn);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        var chroniclePanel = new PanelContainer();
        chroniclePanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 8));
        rootVBox.AddChild(chroniclePanel);

        _chronicleBannerText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _chronicleBannerText.AddThemeFontSizeOverride("normal_font_size", 13);
        _chronicleBannerText.AddThemeFontSizeOverride("bold_font_size", 13);
        chroniclePanel.AddChild(_chronicleBannerText);

        var split = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        split.AddThemeConstantOverride("separation", 18);
        rootVBox.AddChild(split);

        var leftPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.85f
        };
        leftPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 12, 12));
        split.AddChild(leftPanel);

        var listScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        leftPanel.AddChild(listScroll);

        _questListContainer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _questListContainer.AddThemeConstantOverride("separation", 6);
        listScroll.AddChild(_questListContainer);

        var rightPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.15f
        };
        rightPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 1, 4, 18, 16));
        split.AddChild(rightPanel);

        var rightVBox = new VBoxContainer();
        rightVBox.AddThemeConstantOverride("separation", 10);
        rightPanel.AddChild(rightVBox);

        _questSceneBanner = new FramedArtBannerControl
        {
            ArtResPath = "res://Assets/Storyboards/story_routamuuri_wall.jpg",
            FrameColor = UiThemeHelper.GoldAccent,
            BottomScrimFraction = 0.28f,
            CustomMinimumSize = new Vector2(0f, 134f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        rightVBox.AddChild(_questSceneBanner);

        var detailScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        rightVBox.AddChild(detailScroll);

        _detailText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false
        };
        _detailText.AddThemeFontSizeOverride("normal_font_size", 14);
        _detailText.AddThemeFontSizeOverride("bold_font_size", 16);
        detailScroll.AddChild(_detailText);

        _trackAndPinButton = new Button
        {
            Text = "◆ Track Quest & Pin Target on Map",
            CustomMinimumSize = new Vector2(0f, 42f)
        };
        UiThemeHelper.ApplyButtonTheme(_trackAndPinButton, isPrimary: true, fontSize: 15);
        _trackAndPinButton.Pressed += OnTrackOrLocatePressed;
        rightVBox.AddChild(_trackAndPinButton);
    }

    private void RefreshChronicleBanner(CharacterSaveData character)
    {
        if (_chronicleBannerText is null)
        {
            return;
        }

        int mapPct = WorldMapService.GetExploredPercentage();
        int doneQuests = character.CompletedQuestIds?.Count ?? 0;
        int totalQuests = QuestCatalog.Quests.Count;
        int openedCaches = LaplandWorldBuilder.CountOpenedFrontierCaches(character);
        int purifiedCairns = character.CompletedCairnIds?.Count ?? 0;
        string mountTag = character.ReindeerUnlocked ? "[color=#5ee27a]✓ Valkko Unlocked[/color]" : "[color=#96948c][Locked] Valkko Mount[/color]";
        string gateTag = character.GateTrialCompleted ? "[color=#5ee27a]✓ Gate Unsealed[/color]" : "[color=#ffd65c]⚔ Vorna Undefeated[/color]";

        _chronicleBannerText.Text =
            $"[b][color=#d8b455]ACT I FRONTIER CHRONICLE:[/color][/b]   " +
            $"[color=#e2ddd2]◆ Explored:[/color] [b][color=#7de8ff]{mapPct}%[/color][/b]   •   " +
            $"[color=#e2ddd2]❖ Quests:[/color] [b]{doneQuests}/{totalQuests}[/b]   •   " +
            $"[color=#e2ddd2]◆ Runic Caches:[/color] [b]{openedCaches}/{LaplandWorldBuilder.FrontierRunicCacheIds.Length}[/b]   •   " +
            $"[color=#e2ddd2]☠ Cursed Cairns:[/color] [b]{purifiedCairns}/4[/b]   •   " +
            $"{mountTag}   •   {gateTag}";
    }

    private void AddSectionLabel(string text)
    {
        _questListContainer.AddChild(UiThemeHelper.CreateStyledLabel(text, UiThemeHelper.GoldAccent, 12));
    }

    private void AddQuestRowButton(QuestDefinition q, string badge, Color borderCol)
    {
        bool selected = _selectedQuestId == q.QuestId;
        var btn = new Button
        {
            Text = $"{q.Title}   [{badge}]",
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(0f, 38f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyCardButtonTheme(btn, borderCol, isSelected: selected, paddingH: 10, paddingV: 6);
        btn.AddThemeColorOverride("font_color", UiThemeHelper.PaleGoldText);
        btn.AddThemeFontSizeOverride("font_size", 13);
        string qid = q.QuestId;
        btn.Pressed += () =>
        {
            _selectedQuestId = qid;
            Refresh();
        };
        _questListContainer.AddChild(btn);
    }

    private void RefreshDetailView(CharacterSaveData character)
    {
        QuestDefinition? quest = !string.IsNullOrWhiteSpace(_selectedQuestId)
            ? QuestCatalog.GetQuest(_selectedQuestId)
            : QuestCatalog.Quests[0];

        if (quest is null)
        {
            return;
        }

        if (_questSceneBanner is not null)
        {
            NordicStoryDefinition? story = NordicStoryCatalog.GetStoryForQuest(quest.QuestId);
            StoryIllustrationKind artKind = story is { Slides.Count: > 0 } ? story.Slides[0].Illustration : StoryIllustrationKind.RoutamuuriWall;
            _questSceneBanner.ArtResPath = UiThemeHelper.GetStoryPaintingPath(artKind);
            _questSceneBanner.FrameColor = quest.IsMainSaga ? UiThemeHelper.GoldAccent : UiThemeHelper.BronzeBorder;
            _questSceneBanner.QueueRedraw();
        }

        bool active = QuestService.IsQuestActive(character, quest.QuestId);
        bool completed = QuestService.IsQuestCompleted(character, quest.QuestId);
        bool ready = active && QuestService.AreAllObjectivesComplete(character, quest);
        NpcDefinition? giver = QuestCatalog.GetNpc(quest.GiverNpcId);
        NpcDefinition? turnIn = QuestCatalog.GetNpc(quest.TurnInNpcId);

        string statusLine = completed
            ? "[color=#5ee27a][b]✓ COMPLETED[/b][/color]"
            : ready
                ? $"[color=#5ee27a][b]★ READY TO TURN IN — Speak to {UiThemeHelper.EscapeBbcode(turnIn?.DisplayName ?? "Villager")}[/b][/color]"
                : active
                    ? "[color=#ffd65c][b]IN PROGRESS[/b][/color]"
                    : $"[color=#ffca45][b]! AVAILABLE — Speak to {UiThemeHelper.EscapeBbcode(giver?.DisplayName ?? "Villager")} ({giver?.WorldXZ.X:0}, {giver?.WorldXZ.Y:0})[/b][/color]";

        _detailText.Text =
            $"[font_size=20][b][color=#f0dcad]{UiThemeHelper.EscapeBbcode(quest.Title)}[/color][/b][/font_size]\n" +
            $"{statusLine}   •   [color=#96948c]Recommended Level {quest.RecommendedLevel}[/color]\n\n" +
            $"[color=#e2ddd2]{UiThemeHelper.EscapeBbcode(active ? quest.InProgressReminderText : quest.OfferStoryText)}[/color]\n\n" +
            NpcDialoguePanel.BuildObjectivesAndRewardsBbcode(character, quest, showProgress: active || completed);

        if (completed)
        {
            _trackAndPinButton.Text = "Quest Already Completed";
            _trackAndPinButton.Disabled = true;
        }
        else if (active)
        {
            _trackAndPinButton.Text = ready
                ? $"◆ Pin {turnIn?.DisplayName ?? "Turn-In NPC"} on Map"
                : "◆ Track on HUD & Pin Objective on Map";
            _trackAndPinButton.Disabled = false;
        }
        else
        {
            _trackAndPinButton.Text = $"◆ Pin Quest Giver ({giver?.DisplayName ?? "NPC"}) on Map";
            _trackAndPinButton.Disabled = false;
        }
    }

    private void OnTrackOrLocatePressed()
    {
        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        QuestDefinition? quest = !string.IsNullOrWhiteSpace(_selectedQuestId) ? QuestCatalog.GetQuest(_selectedQuestId) : null;
        if (character is null || quest is null)
        {
            return;
        }

        if (QuestService.IsQuestActive(character, quest.QuestId))
        {
            QuestService.SetTrackedQuest(quest.QuestId);
            if (QuestService.GetTrackedQuestGuidanceXZ(character) is { } targetXZ)
            {
                WorldMapService.SetCustomWaypoint(targetXZ);
            }
        }
        else if (QuestCatalog.GetNpc(quest.GiverNpcId) is { } giver)
        {
            WorldMapService.SetCustomWaypoint(giver.WorldXZ);
            GameSession.Instance?.PostNotification($"◆ Pinned {giver.DisplayName} on your Map!");
        }

        CloseRequested?.Invoke();
    }
}

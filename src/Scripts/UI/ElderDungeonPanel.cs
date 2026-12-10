using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Town Elder Otso's D&amp;D Challenge Rift Console &amp; Portal Archive (<c>[E]</c> at Kylänvanhin Otso or
/// Rovakylä's Elder Portal Arch). Allows choosing a Dungeon Level (1–25), rerolling biome/story/boss previews
/// for free, materializing uncharted <c>440m × 440m</c> canyon labyrinths for 1,000 Gold, entering active
/// single-life rifts, and inspecting detailed run stats and coaching tips from past expeditions.
/// </summary>
public partial class ElderDungeonPanel : Control
{
    public event Action? CloseRequested;

    private int _selectedLevel = 5;
    private ChallengeDungeonPlan? _previewPlan;
    private string _statusMessage = string.Empty;
    private Color _statusColor = UiThemeHelper.PaleGoldText;

    private Label _goldLabel = null!;
    private Label _selectedLevelBadge = null!;
    private FramedArtBannerControl _biomeArtBanner = null!;
    private RichTextLabel _storyDetailText = null!;
    private PanelContainer _activePortalBanner = null!;
    private Label _activePortalBannerLabel = null!;
    private Label _statusFeedbackLabel = null!;
    private Button _rerollButton = null!;
    private Button _openPortalButton = null!;
    private Button _enterPortalButton = null!;

    private Label _summaryStatsLabel = null!;
    private VBoxContainer _historyListContainer = null!;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        BuildLayout();
        ChallengeDungeonService.StateChanged += Refresh;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        ChallengeDungeonService.StateChanged -= Refresh;
    }

    /// <summary>
    /// Opens the panel, initializes a level-matched story preview if needed, and refreshes stats.
    /// </summary>
    public void OpenAndRefresh()
    {
        if (_previewPlan is null)
        {
            int heroLv = GameSession.Instance?.ActiveCharacter?.Level ?? 5;
            _selectedLevel = Math.Clamp(heroLv, ChallengeDungeonService.MinDungeonLevel, ChallengeDungeonService.MaxDungeonLevel);
            _previewPlan = ChallengeDungeonService.GeneratePreviewPlan(_selectedLevel);
        }
        else if (ChallengeDungeonService.LastCompletedRecord is { } lastRec && _previewPlan.Seed == lastRec.Seed)
        {
            _previewPlan = ChallengeDungeonService.GeneratePreviewPlan(_selectedLevel, avoidBiome: _previewPlan.Biome);
        }

        _statusMessage = string.Empty;
        Refresh();
    }

    /// <summary>
    /// Refreshes gold balance, biome illustration, previewed story card, portal controls, and Run History cards.
    /// </summary>
    public void Refresh()
    {
        if (_goldLabel is null || (!Visible && _previewPlan is null))
        {
            return;
        }

        CharacterSaveData? hero = GameSession.Instance?.ActiveCharacter;
        long gold = hero?.Gold ?? 0L;
        _goldLabel.Text = $"Gold: {gold:N0}g";

        _selectedLevelBadge.Text = $"Lv {_selectedLevel}";
        _previewPlan ??= ChallengeDungeonService.GeneratePreviewPlan(_selectedLevel);

        if (_biomeArtBanner is not null)
        {
            _biomeArtBanner.ArtResPath = GetArtPathForBiome(_previewPlan.Biome);
            _biomeArtBanner.QueueRedraw();
        }

        string biomeName = FormatBiomeName(_previewPlan.Biome);
        string affixes = !string.IsNullOrWhiteSpace(_previewPlan.BossAffixesSummary)
            ? $"  [lb]★ {UiThemeHelper.EscapeBbcode(_previewPlan.BossAffixesSummary)}[rb]"
            : string.Empty;

        _storyDetailText.Text =
            $"[b][font_size=19][color=#ffd257]{UiThemeHelper.EscapeBbcode(_previewPlan.DungeonTitle)}[/color][/font_size][/b]\n" +
            $"[color=#7ee2ff]Biome: {UiThemeHelper.EscapeBbcode(biomeName)}  •  440m × 440m Uncharted Labyrinth  •  Seed #{_previewPlan.Seed}[/color]\n\n" +
            $"[color=#ece5d4]{_previewPlan.ElderStoryText}[/color]\n\n" +
            $"[color=#e5c46b][b]Encounter Roster:[/b][/color] [color=#d8d4ca]{_previewPlan.MobCount} Foes ({UiThemeHelper.EscapeBbcode(_previewPlan.MobRosterSummary)})[/color]\n" +
            $"[color=#ffd257][b]Yellow Overlord:[/b] {UiThemeHelper.EscapeBbcode(_previewPlan.BossName)}  [lb]★ RARE BOSS[rb]{affixes}[/color]\n" +
            "[color=#6ee892][b]Exploration & Victory Spoils:[/b] Winding canyons hide Side-Vault Chests & a Seita Shrine inside Fog-of-War. Slaying the Boss summons your Personal Class Strongbox [lb]B[rb] & Golden Return Portal [lb]E[rb]![/color]\n" +
            "[color=#ff7a70][b]☠ Hardcore Rift Rules:[/b] No Waystone Portals [lb]V[rb] or Forge [lb]F[rb] inside. 1 Life Only — dying returns you to Rovakylä & seals this rift forever![/color]";

        bool portalOpen = ChallengeDungeonService.IsPortalOpen && ChallengeDungeonService.ActivePlan is not null;
        bool insideDungeon = ChallengeDungeonService.IsPlayerInsideDungeon;

        _activePortalBanner.Visible = portalOpen;
        if (portalOpen && ChallengeDungeonService.ActivePlan is { } activePlan)
        {
            _activePortalBannerLabel.Text = insideDungeon
                ? $"❖ CURRENTLY INSIDE RIFT: {activePlan.DungeonTitle}"
                : $"❖ OPEN PORTAL READY: {activePlan.DungeonTitle} — Step through or generate a new rift!";
        }

        bool canAfford = gold >= ChallengeDungeonService.PortalGenerationGoldCost;
        _openPortalButton.Disabled = insideDungeon || !canAfford;
        _openPortalButton.Text = portalOpen
            ? $"❖ Replace Open Rift ({ChallengeDungeonService.PortalGenerationGoldCost:N0} Gold)"
            : $"❖ Open Challenge Portal ({ChallengeDungeonService.PortalGenerationGoldCost:N0} Gold)";
        _openPortalButton.TooltipText = canAfford
            ? $"Spend {ChallengeDungeonService.PortalGenerationGoldCost:N0} Gold to materialize {_previewPlan.DungeonTitle}."
            : $"Requires {ChallengeDungeonService.PortalGenerationGoldCost:N0} Gold (you have {gold:N0}g).";
        UiThemeHelper.ApplyButtonTheme(_openPortalButton, isPrimary: !portalOpen && canAfford, fontSize: 14);

        _enterPortalButton.Disabled = !portalOpen || insideDungeon;
        _enterPortalButton.Text = portalOpen && ChallengeDungeonService.ActivePlan is { } openPlan
            ? $"▶ Enter Active Challenge Portal ({openPlan.DungeonTitle})"
            : "▶ Enter Active Challenge Portal (Generate Portal First)";
        UiThemeHelper.ApplyButtonTheme(_enterPortalButton, isPrimary: portalOpen && !insideDungeon, fontSize: 15);

        _statusFeedbackLabel.Visible = !string.IsNullOrWhiteSpace(_statusMessage);
        _statusFeedbackLabel.Text = _statusMessage;
        _statusFeedbackLabel.AddThemeColorOverride("font_color", _statusColor);

        RebuildRunHistory(hero);
    }

    private void BuildLayout()
    {
        var backdrop = new ColorRect { Color = new Color(0.02f, 0.025f, 0.035f, 0.80f) };
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 56);
        margin.AddThemeConstantOverride("margin_right", 56);
        margin.AddThemeConstantOverride("margin_top", 32);
        margin.AddThemeConstantOverride("margin_bottom", 32);
        AddChild(margin);

        var frame = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        frame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 2, 6, 18, 16));
        margin.AddChild(frame);

        var rootVBox = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        rootVBox.AddThemeConstantOverride("separation", 10);
        frame.AddChild(rootVBox);

        // Header Row
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 12);
        rootVBox.AddChild(headerRow);

        Label headerTitle = UiThemeHelper.CreateSectionHeader(
            "❖ TOWN ELDER OTSO — D&D CHALLENGE RIFT PORTAL & RUN CHRONICLE",
            20);
        headerTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(headerTitle);

        _goldLabel = UiThemeHelper.CreateStyledLabel("Gold: 0g", UiThemeHelper.GoldAccent, 16);
        headerRow.AddChild(_goldLabel);

        var closeBtn = new Button
        {
            Text = "Close [Esc]",
            CustomMinimumSize = new Vector2(118f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(closeBtn, isPrimary: false, fontSize: 13);
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        headerRow.AddChild(closeBtn);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.BronzeBorder, 1.5f));

        // Main Split: Left Story & Portal Generator | Right Run Stats & Coaching Log
        var splitRow = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        splitRow.AddThemeConstantOverride("separation", 14);
        rootVBox.AddChild(splitRow);

        BuildLeftColumn(splitRow);
        BuildRightColumn(splitRow);
    }

    private void BuildLeftColumn(HBoxContainer parent)
    {
        var leftPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.06f
        };
        leftPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.BronzeBorder, 1, 5, 14, 14));
        parent.AddChild(leftPanel);

        var col = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 10);
        leftPanel.AddChild(col);

        col.AddChild(UiThemeHelper.CreateSectionHeader("ELDER TALE & PORTAL GENERATOR", 16));

        // Dungeon Level Selector Row
        var lvlRow = new HBoxContainer();
        lvlRow.AddThemeConstantOverride("separation", 6);
        col.AddChild(lvlRow);

        lvlRow.AddChild(UiThemeHelper.CreateStyledLabel("Dungeon Level:", UiThemeHelper.PaleGoldText, 14));
        lvlRow.AddChild(CreateStepButton("-5", -5));
        lvlRow.AddChild(CreateStepButton("-1", -1));

        var lvFrame = new PanelContainer { CustomMinimumSize = new Vector2(76f, 34f) };
        lvFrame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.GoldAccent, 1, 4, 8, 4));
        _selectedLevelBadge = UiThemeHelper.CreateStyledLabel("Lv 5", UiThemeHelper.GoldAccent, 15);
        _selectedLevelBadge.HorizontalAlignment = HorizontalAlignment.Center;
        lvFrame.AddChild(_selectedLevelBadge);
        lvlRow.AddChild(lvFrame);

        lvlRow.AddChild(CreateStepButton("+1", +1));
        lvlRow.AddChild(CreateStepButton("+5", +5));

        var matchHeroBtn = new Button
        {
            Text = "Match Hero",
            CustomMinimumSize = new Vector2(102f, 34f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyButtonTheme(matchHeroBtn, isPrimary: false, fontSize: 13);
        matchHeroBtn.Pressed += () =>
        {
            int heroLv = GameSession.Instance?.ActiveCharacter?.Level ?? 5;
            SetSelectedLevel(heroLv);
        };
        lvlRow.AddChild(matchHeroBtn);

        // Biome Painted Storyboard Illustration Banner
        var artCard = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0f, 118f)
        };
        artCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.BronzeBorder, 1, 4, 3, 3));
        col.AddChild(artCard);

        _biomeArtBanner = new FramedArtBannerControl
        {
            ArtResPath = "res://Assets/Storyboards/story_kontio_bear_woods.jpg",
            FrameColor = UiThemeHelper.BronzeBorder,
            BottomScrimFraction = 0.28f,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        artCard.AddChild(_biomeArtBanner);

        // Story Card (tall expanded lore + encounter roster)
        var storyFrame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0f, 240f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        storyFrame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.IronBorder, 1, 4, 14, 12));
        col.AddChild(storyFrame);

        _storyDetailText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = false,
            ScrollActive = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _storyDetailText.AddThemeFontSizeOverride("normal_font_size", 15);
        _storyDetailText.AddThemeFontSizeOverride("bold_font_size", 15);
        _storyDetailText.AddThemeFontSizeOverride("italics_font_size", 15);
        _storyDetailText.AddThemeColorOverride("default_color", UiThemeHelper.ParchmentText);
        storyFrame.AddChild(_storyDetailText);

        // Active Portal Highlight Banner
        _activePortalBanner = new PanelContainer { Visible = false };
        _activePortalBanner.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.08f, 0.14f, 0.12f, 0.96f), UiThemeHelper.SuccessGreen, 1, 4, 10, 7));
        col.AddChild(_activePortalBanner);

        _activePortalBannerLabel = UiThemeHelper.CreateStyledLabel("", UiThemeHelper.SuccessGreen, 13, wrap: true);
        _activePortalBannerLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _activePortalBanner.AddChild(_activePortalBannerLabel);

        _statusFeedbackLabel = UiThemeHelper.CreateStyledLabel("", UiThemeHelper.PaleGoldText, 13, wrap: true);
        _statusFeedbackLabel.Visible = false;
        _statusFeedbackLabel.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(_statusFeedbackLabel);

        // Action Buttons Row (Reroll + Open Portal)
        var genRow = new HBoxContainer();
        genRow.AddThemeConstantOverride("separation", 8);
        col.AddChild(genRow);

        _rerollButton = new Button
        {
            Text = "↻ Reroll Tale, Biome & Boss (Free)",
            TooltipText = "Free Preview Reroll: Conjures a different Biome, 440m Labyrinth Seed, Monster Pack Mix, and Yellow Overlord before spending 1,000 Gold.",
            CustomMinimumSize = new Vector2(236f, 40f)
        };
        UiThemeHelper.ApplyButtonTheme(_rerollButton, isPrimary: false, fontSize: 13);
        _rerollButton.Pressed += () =>
        {
            _previewPlan = ChallengeDungeonService.GeneratePreviewPlan(_selectedLevel, avoidBiome: _previewPlan?.Biome);
            _statusMessage = $"↻ Rerolled preview: {_previewPlan.DungeonTitle} — Boss {_previewPlan.BossName} ({_previewPlan.BossAffixesSummary})!";
            _statusColor = UiThemeHelper.CraftedCyan;
            Refresh();
        };
        genRow.AddChild(_rerollButton);

        _openPortalButton = new Button
        {
            Text = "❖ Open Challenge Portal (1,000 Gold)",
            CustomMinimumSize = new Vector2(0f, 40f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _openPortalButton.Pressed += OnOpenPortalPressed;
        genRow.AddChild(_openPortalButton);

        // Primary Enter Active Rift CTA
        _enterPortalButton = new Button
        {
            Text = "▶ Enter Active Challenge Portal",
            CustomMinimumSize = new Vector2(0f, 44f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _enterPortalButton.Pressed += OnEnterPortalPressed;
        col.AddChild(_enterPortalButton);
    }

    private void BuildRightColumn(HBoxContainer parent)
    {
        var rightPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.94f
        };
        rightPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.BronzeBorder, 1, 5, 14, 14));
        parent.AddChild(rightPanel);

        var col = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 8);
        rightPanel.AddChild(col);

        col.AddChild(UiThemeHelper.CreateSectionHeader("PORTAL RUN STATS & IMPROVEMENT LOG", 16));

        var summaryPanel = new PanelContainer();
        summaryPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.GoldAccent, 1, 4, 10, 8));
        col.AddChild(summaryPanel);

        _summaryStatsLabel = UiThemeHelper.CreateStyledLabel("No expeditions recorded yet.", UiThemeHelper.PaleGoldText, 13, wrap: true);
        summaryPanel.AddChild(_summaryStatsLabel);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 380f),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        col.AddChild(scroll);

        _historyListContainer = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _historyListContainer.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_historyListContainer);
    }

    private Button CreateStepButton(string label, int delta)
    {
        var btn = new Button
        {
            Text = label,
            CustomMinimumSize = new Vector2(44f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(btn, isPrimary: false, fontSize: 13);
        btn.Pressed += () => SetSelectedLevel(_selectedLevel + delta);
        return btn;
    }

    private void SetSelectedLevel(int newLevel)
    {
        _selectedLevel = Math.Clamp(newLevel, ChallengeDungeonService.MinDungeonLevel, ChallengeDungeonService.MaxDungeonLevel);
        _previewPlan = ChallengeDungeonService.GeneratePreviewPlan(_selectedLevel);
        _statusMessage = string.Empty;
        Refresh();
    }

    private void OnOpenPortalPressed()
    {
        _previewPlan ??= ChallengeDungeonService.GeneratePreviewPlan(_selectedLevel);
        ChallengeBiomeKind prevBiome = _previewPlan.Biome;
        bool ok = ChallengeDungeonService.TryOpenChallengePortal(_previewPlan, out string msg);
        if (ok)
        {
            _previewPlan = ChallengeDungeonService.GeneratePreviewPlan(_selectedLevel, avoidBiome: prevBiome);
        }
        _statusMessage = msg;
        _statusColor = ok ? UiThemeHelper.SuccessGreen : UiThemeHelper.DangerRed;
        Refresh();
    }

    private void OnEnterPortalPressed()
    {
        bool ok = ChallengeDungeonService.TryEnterActivePortal(out string msg);
        _statusMessage = msg;
        _statusColor = ok ? UiThemeHelper.SuccessGreen : UiThemeHelper.DangerRed;
        if (ok)
        {
            CloseRequested?.Invoke();
            return;
        }
        Refresh();
    }

    private void RebuildRunHistory(CharacterSaveData? hero)
    {
        foreach (Node child in _historyListContainer.GetChildren())
        {
            child.QueueFree();
        }

        List<ChallengeRunRecord>? history = hero?.ChallengeRunHistory;
        if (history is null || history.Count == 0)
        {
            _summaryStatsLabel.Text = "Runs: 0  •  Victories: 0 (0%)  •  Highest Lv Cleared: —  •  Best Avg DPS: —";
            Label emptyLbl = UiThemeHelper.CreateStyledLabel(
                "No Challenge Rift runs logged yet.\nUse '↻ Reroll Tale, Biome & Boss' for free until you like the encounter, click '❖ Open Challenge Portal (1,000 Gold)', and step inside!",
                UiThemeHelper.MutedText,
                14,
                wrap: true);
            _historyListContainer.AddChild(emptyLbl);
            return;
        }

        int total = history.Count;
        int wins = 0;
        int bestLv = 0;
        float bestDps = 0f;
        foreach (ChallengeRunRecord r in history)
        {
            if (r.Outcome == ChallengeRunOutcome.Victory)
            {
                wins++;
                if (r.AreaLevel > bestLv) bestLv = r.AreaLevel;
            }
            if (r.AverageDps > bestDps) bestDps = r.AverageDps;
        }

        int winPct = (int)MathF.Round((wins * 100f) / total);
        string lvBadge = bestLv > 0 ? $"Lv {bestLv}" : "—";
        _summaryStatsLabel.Text = $"Runs: {total}  •  Victories: {wins} ({winPct}%)  •  Highest Lv Cleared: {lvBadge}  •  Best Avg DPS: {bestDps:0.0}";

        for (int i = history.Count - 1; i >= 0; i--)
        {
            ChallengeRunRecord rec = history[i];
            bool victory = rec.Outcome == ChallengeRunOutcome.Victory;
            Color accent = victory ? UiThemeHelper.SuccessGreen : UiThemeHelper.CrimsonHealthBright;

            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride(
                "panel",
                UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, accent, 1, 4, 10, 8));
            _historyListContainer.AddChild(card);

            var cardVBox = new VBoxContainer();
            cardVBox.AddThemeConstantOverride("separation", 3);
            card.AddChild(cardVBox);

            int totalSecs = Math.Max(0, Mathf.RoundToInt(rec.DurationSeconds));
            string dur = $"{totalSecs / 60}:{totalSecs % 60:00}";
            string badge = victory ? "★ VICTORY" : "☠ DEFEATED";
            Label row1 = UiThemeHelper.CreateStyledLabel(
                $"Run #{rec.RunNumber}  •  {badge}  •  {rec.DungeonTitle}  •  {dur}",
                accent,
                14,
                wrap: true);
            cardVBox.AddChild(row1);

            string bossTxt = rec.BossSlain ? "✓ Slain" : "Alive";
            Label row2 = UiThemeHelper.CreateStyledLabel(
                $"Mobs: {rec.MobsSlain}/{rec.TotalMobs}  •  Boss ({rec.BossName}): {bossTxt}  •  Avg DPS: {rec.AverageDps:0.0}",
                UiThemeHelper.ParchmentText,
                13,
                wrap: true);
            cardVBox.AddChild(row2);

            Label row3 = UiThemeHelper.CreateStyledLabel(
                $"Dmg Dealt: {rec.DamageDealt:N0}  •  Dmg Taken: {rec.DamageTaken:N0}  •  Potions: {rec.PotionsUsed}  •  Dodges: {rec.DodgesLanded}  •  Gold: +{rec.GoldEarned:N0}g",
                UiThemeHelper.MutedText,
                12,
                wrap: true);
            cardVBox.AddChild(row3);

            if (!victory && !string.IsNullOrWhiteSpace(rec.FatalBlowSummary))
            {
                Label fatalLbl = UiThemeHelper.CreateStyledLabel(
                    $"☠ Fatal Blow: {rec.FatalBlowSummary}",
                    new Color(1.0f, 0.56f, 0.48f),
                    12,
                    wrap: true);
                cardVBox.AddChild(fatalLbl);
            }

            if (!string.IsNullOrWhiteSpace(rec.ImprovementTip))
            {
                Label tipLbl = UiThemeHelper.CreateStyledLabel(
                    $"★ How to Improve: {rec.ImprovementTip}",
                    UiThemeHelper.GoldAccent,
                    13,
                    wrap: true);
                cardVBox.AddChild(tipLbl);
            }
        }
    }

    internal static string GetArtPathForBiome(ChallengeBiomeKind biome) => biome switch
    {
        ChallengeBiomeKind.RuskaBloodWoods => "res://Assets/Storyboards/story_ruska_wolves.jpg",
        ChallengeBiomeKind.FrozenTarnBasin => "res://Assets/Storyboards/story_frozen_inarinlampi.jpg",
        ChallengeBiomeKind.KontioGraniteRavine => "res://Assets/Storyboards/story_kontio_bear_woods.jpg",
        ChallengeBiomeKind.MustanevaBlightFen => "res://Assets/Storyboards/story_seven_seita.jpg",
        _ => "res://Assets/Storyboards/story_routamuuri_wall.jpg"
    };

    private static string FormatBiomeName(ChallengeBiomeKind biome) => biome switch
    {
        ChallengeBiomeKind.RuskaBloodWoods => "Ruska Blood-Birch Labyrinth",
        ChallengeBiomeKind.FrozenTarnBasin => "Shattered Tarn Ice Basin",
        ChallengeBiomeKind.KontioGraniteRavine => "Kontio Granite Gorge",
        ChallengeBiomeKind.MustanevaBlightFen => "Kalma's Blight-Fen",
        _ => "Routamuuri Permafrost Chasm"
    };
}

using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Town Elder Otso's D&amp;D Challenge Rift Console &amp; Portal Archive (<c>[E]</c> at Kylänvanhin Otso or
/// Rovakylä's Elder Portal Arch). Allows choosing a Dungeon Level (1–25), generating randomized frontier
/// tales and biomes for 1,000 Gold, entering active single-life rifts, and inspecting detailed run stats
/// and coaching tips from past expeditions.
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
        SetAnchorsPreset(LayoutPreset.FullRect);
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

        _statusMessage = string.Empty;
        Refresh();
    }

    /// <summary>
    /// Refreshes gold balance, previewed story card, portal controls, and Challenge Run History cards.
    /// </summary>
    public void Refresh()
    {
        if (_goldLabel is null || !Visible && _previewPlan is null)
        {
            return;
        }

        CharacterSaveData? hero = GameSession.Instance?.ActiveCharacter;
        long gold = hero?.Gold ?? 0L;
        _goldLabel.Text = $"Gold: {gold:N0}g";

        _selectedLevelBadge.Text = $"Lv {_selectedLevel}";
        _previewPlan ??= ChallengeDungeonService.GeneratePreviewPlan(_selectedLevel);

        string biomeName = FormatBiomeName(_previewPlan.Biome);
        _storyDetailText.Text =
            $"[b][font_size=18][color=#ffd257]{UiThemeHelper.EscapeBbcode(_previewPlan.DungeonTitle)}[/color][/font_size][/b]\n" +
            $"[color=#7ee2ff]Biome: {UiThemeHelper.EscapeBbcode(biomeName)}  •  Target Level {_previewPlan.AreaLevel}[/color]\n\n" +
            $"[color=#ece5d4]{_previewPlan.ElderStoryText}[/color]\n\n" +
            $"[color=#e5c46b][b]Encounter Roster:[/b][/color] [color=#d8d4ca]{_previewPlan.MobCount} Foes ({UiThemeHelper.EscapeBbcode(_previewPlan.MobRosterSummary)})[/color]\n" +
            $"[color=#ffd257][b]Yellow Overlord:[/b] {UiThemeHelper.EscapeBbcode(_previewPlan.BossName)}  [lb]★ RARE YELLOW BOSS[rb][/color]\n\n" +
            "[color=#ff7a70][b]☠ Hardcore Rift Rules:[/b] No Waystone Portals [lb]V[rb], Forge [lb]F[rb], or Stash [lb]B[rb] inside. " +
            "You have 1 Life — dying returns you to Rovakylä and permanently seals this rift![/color]";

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
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 44);
        margin.AddThemeConstantOverride("margin_right", 44);
        margin.AddThemeConstantOverride("margin_top", 28);
        margin.AddThemeConstantOverride("margin_bottom", 28);
        AddChild(margin);

        var frame = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        frame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 2, 6, 18, 16));
        margin.AddChild(frame);

        var rootVBox = new VBoxContainer();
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

        // Story Card
        var storyFrame = new PanelContainer
        {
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
        _storyDetailText.AddThemeFontSizeOverride("normal_font_size", 14);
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
            Text = "↻ Reroll Elder Tale (Free)",
            CustomMinimumSize = new Vector2(180f, 38f)
        };
        UiThemeHelper.ApplyButtonTheme(_rerollButton, isPrimary: false, fontSize: 13);
        _rerollButton.Pressed += () =>
        {
            _previewPlan = ChallengeDungeonService.GeneratePreviewPlan(_selectedLevel);
            _statusMessage = $"Elder Otso conjured a fresh tale: {_previewPlan.DungeonTitle}.";
            _statusColor = UiThemeHelper.PaleGoldText;
            Refresh();
        };
        genRow.AddChild(_rerollButton);

        _openPortalButton = new Button
        {
            Text = "❖ Open Challenge Portal (1,000 Gold)",
            CustomMinimumSize = new Vector2(0f, 38f),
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
            SizeFlagsVertical = SizeFlags.ExpandFill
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
        bool ok = ChallengeDungeonService.TryOpenChallengePortal(_previewPlan, out string msg);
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
                "No Challenge Rift runs logged yet.\nGenerate a portal (1,000 Gold) on the left and step inside! Every Victory or Defeat records DPS, damage taken, potions used, dodges landed, fatal blow, and tactical tips here.",
                UiThemeHelper.MutedText,
                13,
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
                13,
                wrap: true);
            cardVBox.AddChild(row1);

            string bossTxt = rec.BossSlain ? "✓ Slain" : "Alive";
            Label row2 = UiThemeHelper.CreateStyledLabel(
                $"Mobs: {rec.MobsSlain}/{rec.TotalMobs}  •  Boss ({rec.BossName}): {bossTxt}  •  Avg DPS: {rec.AverageDps:0.0}",
                UiThemeHelper.ParchmentText,
                12,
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
                    12,
                    wrap: true);
                cardVBox.AddChild(tipLbl);
            }
        }
    }

    private static string FormatBiomeName(ChallengeBiomeKind biome) => biome switch
    {
        ChallengeBiomeKind.RuskaBloodWoods => "Ruska Blood-Birch Hollow",
        ChallengeBiomeKind.FrozenTarnBasin => "Shattered Tarn Ice Basin",
        ChallengeBiomeKind.KontioGraniteRavine => "Kontio Granite Ravine",
        ChallengeBiomeKind.MustanevaBlightFen => "Kalma's Blight-Fen",
        _ => "Routamuuri Frost Sanctum"
    };
}

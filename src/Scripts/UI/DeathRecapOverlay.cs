using System;
using BeyondTheWall.Core.Models;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Dramatic Death Recap modal explaining who slew the hero, the fatal blow &amp; mitigation math,
/// recent hits taken, tactical survival advice, and offering a Respawn in Rovakylä Town button.
/// </summary>
public partial class DeathRecapOverlay : Control
{
    public event Action? RespawnInTownRequested;
    public event Action? ReturnToTitleRequested;

    private Label _subZoneLabel = null!;
    private RichTextLabel _recapRichText = null!;
    private Button _respawnButton = null!;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        BuildLayout();
    }

    /// <summary>
    /// Populates the Death Recap UI from <paramref name="report"/>.
    /// </summary>
    public void ShowReport(PlayerDeathReport report)
    {
        if (_recapRichText is null)
        {
            return;
        }

        _subZoneLabel.Text = $"Fell at {report.DeathSubZoneName}";

        int levelDiff = report.KillerLevel - report.PlayerLevelAtDeath;
        string killerColor = levelDiff >= 4 ? "ff4242" : levelDiff >= 2 ? "ff9436" : "f0dcad";
        string diffTag = levelDiff > 0
            ? $"  [color=#ff5e5e](+{levelDiff} Levels Above Your Lv {report.PlayerLevelAtDeath} Hero)[/color]"
            : "";

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"[font_size=18][b]Slain By:[/b]  [color=#{killerColor}]{UiThemeHelper.EscapeBbcode(report.KillerName)} [lb]Lv {report.KillerLevel}[rb][/color]{diffTag}[/font_size]");
        sb.AppendLine($"[b]Fatal Attack:[/b]  [color=#f0dcad]{UiThemeHelper.EscapeBbcode(report.KillingAttackName)}[/color] ({report.KillingElement})  —  [color=#ff5252][b]-{report.KillingFinalDamage:0} HP[/b][/color]  [color=#96948c](Raw {report.KillingRawDamage:0}, {report.MitigationPercent:0}% mitigated • Max Life {report.PlayerMaxHealth:0})[/color]");
        sb.AppendLine();
        sb.AppendLine($"[b][color=#e8b64c]Why You Fell:[/color][/b]  [color=#f2e6cf]{UiThemeHelper.EscapeBbcode(report.PrimaryCauseSummary)}[/color]");
        sb.AppendLine($"[b][color=#61dbf5]Survival Tip:[/color][/b]  [color=#c5d4ec]{UiThemeHelper.EscapeBbcode(report.SurvivalAdvice)}[/color]");

        if (report.RecentHits is { Count: > 0 })
        {
            sb.AppendLine();
            sb.AppendLine("[b][color=#d8b455]Recent Incoming Hits Before Death:[/color][/b]");
            foreach (DamageLogEntry hit in report.RecentHits)
            {
                sb.AppendLine(
                    $"[color=#b9b4a8]• {UiThemeHelper.EscapeBbcode(hit.AttackerName)} [lb]Lv {hit.AttackerLevel}[rb] — {UiThemeHelper.EscapeBbcode(hit.AttackName)} ({hit.Element}): [/color]" +
                    $"[color=#ff6b6b]-{hit.FinalDamage:0} HP[/color] [color=#848a94]({hit.MitigationPercent:0}% mitigated)[/color]");
            }
        }

        sb.AppendLine();
        sb.AppendLine("[color=#6ee2ff]✦ A glowing Kalmakivi (Deathstone) marks where you fell. Respawn in Rovakylä and hike back to reclaim your fallen spirit![/color]");

        _recapRichText.Text = sb.ToString();
    }

    private void BuildLayout()
    {
        var scrim = new ColorRect
        {
            Color = new Color(0.07f, 0.015f, 0.02f, 0.84f),
            MouseFilter = MouseFilterEnum.Stop
        };
        scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(scrim);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(780f, 520f)
        };
        card.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.CrimsonHealthBright, 2, 6, 26, 22));
        center.AddChild(card);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 12);
        card.AddChild(vbox);

        Label title = UiThemeHelper.CreateStyledLabel("☠  YOU HAVE FALLEN IN THE FRONTIER", UiThemeHelper.CrimsonHealthBright, 24);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(title);

        _subZoneLabel = UiThemeHelper.CreateStyledLabel("Lapland Frontier", UiThemeHelper.GoldAccent, 14);
        _subZoneLabel.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(_subZoneLabel);

        var fallenArtBanner = new FramedArtBannerControl
        {
            ArtResPath = "res://Assets/Storyboards/story_seven_seita.jpg",
            FrameColor = UiThemeHelper.CrimsonHealthBright,
            BottomScrimFraction = 0.35f,
            CustomMinimumSize = new Vector2(0f, 108f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        vbox.AddChild(fallenArtBanner);

        vbox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.CrimsonHealthBright, 2f));

        var infoFrame = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        infoFrame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.BronzeBorder, 1, 4, 16, 14));
        vbox.AddChild(infoFrame);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        infoFrame.AddChild(scroll);

        _recapRichText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false
        };
        _recapRichText.AddThemeFontSizeOverride("normal_font_size", 14);
        _recapRichText.AddThemeFontSizeOverride("bold_font_size", 15);
        scroll.AddChild(_recapRichText);

        var buttonRow = new HBoxContainer();
        buttonRow.AddThemeConstantOverride("separation", 14);
        vbox.AddChild(buttonRow);

        _respawnButton = new Button
        {
            Text = "Respawn in Rovakylä Town",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 46f)
        };
        UiThemeHelper.ApplyButtonTheme(_respawnButton, isPrimary: true, fontSize: 17);
        _respawnButton.Pressed += () => RespawnInTownRequested?.Invoke();
        buttonRow.AddChild(_respawnButton);

        var returnBtn = new Button
        {
            Text = "Save & Character Select",
            CustomMinimumSize = new Vector2(230f, 46f)
        };
        UiThemeHelper.ApplyButtonTheme(returnBtn, fontSize: 14);
        returnBtn.Pressed += () => ReturnToTitleRequested?.Invoke();
        buttonRow.AddChild(returnBtn);
    }
}

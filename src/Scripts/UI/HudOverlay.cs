using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Input;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Zero-allocation custom sparkline control drawing a rolling 120-sample FPS &amp; frame-time graph
/// with 60 FPS and 120 FPS reference lines.
/// </summary>
internal sealed partial class FpsSparklineControl : Control
{
    public const int Capacity = 120;

    private readonly float[] _samples = new float[Capacity];
    private int _writeIndex;
    private int _count;

    public float AverageFps { get; private set; }
    public float MinFps { get; private set; }

    public void PushSample(float fps)
    {
        float clamped = Mathf.Clamp(fps, 1f, 500f);
        _samples[_writeIndex] = clamped;
        _writeIndex = (_writeIndex + 1) % Capacity;
        if (_count < Capacity)
        {
            _count++;
        }

        float sum = 0f;
        float min = float.MaxValue;
        for (int i = 0; i < _count; i++)
        {
            float v = _samples[i];
            sum += v;
            if (v < min) min = v;
        }

        AverageFps = _count > 0 ? sum / _count : 0f;
        MinFps = _count > 0 ? min : 0f;
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 size = Size;
        if (size.X <= 4f || size.Y <= 4f)
        {
            return;
        }

        // Background & border
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0.02f, 0.025f, 0.035f, 0.90f), filled: true);
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0.26f, 0.27f, 0.30f, 0.65f), filled: false, width: 1.0f);

        float maxScale = 240f;
        for (int i = 0; i < _count; i++)
        {
            if (_samples[i] > maxScale)
            {
                maxScale = MathF.Min(400f, _samples[i] * 1.1f);
            }
        }

        // 60 FPS and 120 FPS horizontal reference lines
        float y60 = size.Y - Mathf.Clamp(60f / maxScale, 0f, 1f) * (size.Y - 6f) - 3f;
        float y120 = size.Y - Mathf.Clamp(120f / maxScale, 0f, 1f) * (size.Y - 6f) - 3f;

        DrawDashedLine(new Vector2(2f, y60), new Vector2(size.X - 2f, y60), new Color(0.35f, 0.85f, 0.45f, 0.32f), 1f, 4f);
        DrawDashedLine(new Vector2(2f, y120), new Vector2(size.X - 2f, y120), new Color(0.55f, 0.78f, 0.95f, 0.25f), 1f, 4f);

        Font? font = ThemeDB.FallbackFont;
        if (font is not null)
        {
            DrawString(font, new Vector2(4f, MathF.Max(10f, y120 - 2f)), "120", HorizontalAlignment.Left, -1f, 9, new Color(0.65f, 0.80f, 0.92f, 0.65f));
            DrawString(font, new Vector2(4f, MathF.Max(10f, y60 - 2f)), "60", HorizontalAlignment.Left, -1f, 9, new Color(0.45f, 0.88f, 0.55f, 0.75f));
        }

        if (_count < 2)
        {
            return;
        }

        int oldestIdx = _count < Capacity ? 0 : _writeIndex;
        float stepX = (size.X - 6f) / Math.Max(1, Capacity - 1);
        float startOffsetX = 3f + (Capacity - _count) * stepX;

        Vector2 prevPt = Vector2.Zero;
        for (int i = 0; i < _count; i++)
        {
            float val = _samples[(oldestIdx + i) % Capacity];
            float x = startOffsetX + (i * stepX);
            float y = size.Y - (Mathf.Clamp(val / maxScale, 0f, 1f) * (size.Y - 6f)) - 3f;
            Vector2 curPt = new(x, y);

            if (i > 0)
            {
                Color segCol = val >= 60f
                    ? UiThemeHelper.SuccessGreen
                    : val >= 45f
                        ? UiThemeHelper.GoldAccent
                        : UiThemeHelper.DangerRed;
                DrawLine(prevPt, curPt, segCol, 1.8f, antialiased: true);
            }

            prevPt = curPt;
        }
    }
}

/// <summary>
/// Screen-edge combat hit flash &amp; low-life heartbeat border vignette (never obscuring the center reticle).
/// </summary>
internal sealed partial class CombatDamageVignetteControl : Control
{
    public float HitFlashAlpha { get; set; }
    public bool IsColdFlash { get; set; }
    public float LowHealthPulseAlpha { get; set; }

    public override void _Draw()
    {
        float total = MathF.Max(HitFlashAlpha, LowHealthPulseAlpha);
        if (total <= 0.01f)
        {
            return;
        }

        Vector2 sz = Size;
        if (sz.X <= 16f || sz.Y <= 16f)
        {
            return;
        }

        Color edgeCol = (HitFlashAlpha > LowHealthPulseAlpha && IsColdFlash)
            ? new Color(0.28f, 0.80f, 1.0f, total * 0.42f)
            : new Color(0.86f, 0.10f, 0.14f, total * 0.46f);

        int bands = 8;
        float bandThickness = MathF.Min(sz.X, sz.Y) * 0.085f;
        for (int i = 0; i < bands; i++)
        {
            float t = 1f - (i / (float)bands);
            Color c = new(edgeCol.R, edgeCol.G, edgeCol.B, edgeCol.A * t * t);
            float inset = (i / (float)bands) * bandThickness;
            float step = (bandThickness / bands) + 1.0f;

            // Top & Bottom strips
            DrawRect(new Rect2(0f, inset, sz.X, step), c, true);
            DrawRect(new Rect2(0f, sz.Y - inset - step, sz.X, step), c, true);
            // Left & Right strips
            DrawRect(new Rect2(inset, 0f, step, sz.Y), c, true);
            DrawRect(new Rect2(sz.X - inset - step, 0f, step, sz.Y), c, true);
        }
    }
}

/// <summary>
/// Diablo IV / Path of Exile 2 inspired sculpted circular liquid Vital Orb (Life, Fury, or Mana)
/// with animated wave meniscus, blown-glass specular highlight, and riveted forged-bronze bezel.
/// </summary>
internal sealed partial class NordicVitalOrbControl : Control
{
    private readonly Vector2[] _meniscusPts = new Vector2[17];
    private float _waveTime;

    public float FillRatio { get; set; } = 1.0f;
    public Color LiquidColor { get; set; } = UiThemeHelper.CrimsonHealth;

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree())
        {
            return;
        }
        _waveTime += (float)delta * 2.6f;
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 sz = Size;
        if (sz.X <= 16f || sz.Y <= 16f)
        {
            return;
        }

        Vector2 c = sz * 0.5f;
        float r = MathF.Min(sz.X, sz.Y) * 0.45f;

        // Outer shadow halo & dark glass cavity
        DrawCircle(c, r + 3.5f, new Color(0.02f, 0.025f, 0.038f, 0.95f));
        DrawCircle(c, r, new Color(0.04f, 0.045f, 0.065f, 0.97f));

        // Swirling clipped liquid chords
        float clamped = Mathf.Clamp(FillRatio, 0f, 1f);
        if (clamped > 0.008f)
        {
            float baseFillY = c.Y + r - (2f * r * clamped);
            int slices = 26;
            float bottomY = c.Y + r - 1f;
            float stepY = MathF.Max(1f, (bottomY - (c.Y - r)) / slices);

            for (float y = bottomY; y >= baseFillY; y -= stepY)
            {
                float dy = y - c.Y;
                float inside = (r * r) - (dy * dy);
                if (inside <= 1f) continue;

                float halfW = MathF.Sqrt(inside) - 1.5f;
                if (halfW <= 0.5f) continue;

                float depthT = Mathf.Clamp((y - baseFillY) / MathF.Max(4f, 2f * r * clamped), 0f, 1f);
                float shade = Mathf.Lerp(1.26f, 0.62f, depthT);
                Color sliceCol = new(
                    Mathf.Clamp(LiquidColor.R * shade, 0f, 1f),
                    Mathf.Clamp(LiquidColor.G * shade, 0f, 1f),
                    Mathf.Clamp(LiquidColor.B * shade, 0f, 1f),
                    0.94f);
                DrawLine(new Vector2(c.X - halfW, y), new Vector2(c.X + halfW, y), sliceCol, stepY + 1.2f);
            }

            // Bright animated wave meniscus across the liquid surface
            if (clamped < 0.985f && clamped > 0.03f)
            {
                float dyTop = baseFillY - c.Y;
                float insideTop = (r * r) - (dyTop * dyTop);
                if (insideTop > 9f)
                {
                    float halfTop = MathF.Sqrt(insideTop) - 2f;
                    Color crestCol = new(
                        Mathf.Clamp(LiquidColor.R * 1.45f + 0.18f, 0f, 1f),
                        Mathf.Clamp(LiquidColor.G * 1.45f + 0.18f, 0f, 1f),
                        Mathf.Clamp(LiquidColor.B * 1.45f + 0.18f, 0f, 1f),
                        0.92f);
                    for (int i = 0; i < _meniscusPts.Length; i++)
                    {
                        float u = i / (float)(_meniscusPts.Length - 1);
                        float x = c.X - halfTop + (u * 2f * halfTop);
                        float wave = MathF.Sin(_waveTime + u * 5.2f) * 2.1f;
                        _meniscusPts[i] = new Vector2(x, Mathf.Clamp(baseFillY + wave, c.Y - r + 2f, c.Y + r - 2f));
                    }
                    DrawPolyline(_meniscusPts, crestCol, 2.2f, true);
                }
            }
        }

        // Blown-glass upper-left specular reflection arc
        DrawArc(c, r * 0.78f, Mathf.DegToRad(202f), Mathf.DegToRad(258f), 14, new Color(1f, 1f, 1f, 0.22f), 2.4f, true);

        // Forged Nordic bronze bezel + 8 compass rivets
        DrawArc(c, r + 1.0f, 0f, Mathf.Tau, 40, UiThemeHelper.BronzeBorder, 2.8f, true);
        DrawArc(c, r - 1.5f, 0f, Mathf.Tau, 36, new Color(0.95f, 0.82f, 0.48f, 0.35f), 1.0f, true);
        for (int i = 0; i < 8; i++)
        {
            float ang = i * (Mathf.Tau / 8f);
            Vector2 stud = c + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (r + 1.2f);
            DrawCircle(stud, 1.9f, UiThemeHelper.PaleGoldText);
        }
    }
}

/// <summary>
/// Diablo IV inspired combat and exploration HUD displaying the Boss Health Bar, Zone &amp; Objective Banner,
/// bottom-center Life/Resource/XP/6-Slot Skill Action Bar with live cooldowns and input glyphs,
/// contextual Forge prompt, and fading notification toasts.
/// </summary>
public partial class HudOverlay : Control
{
    private static readonly string[] SkillActions =
    {
        "skill_primary",
        "skill_core",
        "skill_1",
        "skill_2",
        "skill_3",
        "skill_4"
    };

    private sealed class SkillSlotWidget
    {
        public required string ActionName { get; init; }
        public required PanelContainer Frame { get; init; }
        public required Label NameLabel { get; init; }
        public required ColorRect CooldownFill { get; init; }
        public required Label CooldownLabel { get; init; }
        public required Label GlyphLabel { get; init; }
    }

    private sealed class ToastEntry
    {
        public required PanelContainer Panel { get; init; }
        public required Label Label { get; init; }
        public float RemainingSeconds { get; set; }
    }

    // Events for quick-shortcut HUD buttons
    public static HudOverlay? Instance { get; private set; }

    public event Action? SkillsButtonPressed;
    public event Action? ForgeButtonPressed;
    public event Action? StashButtonPressed;
    public event Action? PortalButtonPressed;
    public event Action<LaplandWorldBuilder.RoadsideSignpostInfo>? SignpostInteractPressed;
    public event Action? ElderPortalInteractPressed;
    public event Action? VictoryExitInteractPressed;
    public event Action? MapButtonPressed;
    public event Action? QuestsButtonPressed;
    public event Action<NpcDefinition>? NpcInteractPressed;

    // Boss bar
    private PanelContainer _bossPanel = null!;
    private Label _bossNameLabel = null!;
    private ProgressBar _bossHealthBar = null!;
    private Label _bossPercentLabel = null!;

    // Top-left FPS & Zone telemetry bar
    private PanelContainer _topLeftPanel = null!;
    private Label _fpsLabel = null!;
    private FpsSparklineControl _fpsSparkline = null!;
    private Button _fpsToggleButton = null!;
    private Button? _lootFilterToggleButton;
    private Label _zoneLocationLabel = null!;
    private Label _objectiveLabel = null!;
    private Button _skillsAlertButton = null!;
    private Button _menuShortcutButton = null!;
    private bool _fpsVisible = false;
    private float _fpsSampleAccum;
    private int _framesInBucket;

    // Pause & Corrupted Spire Survival Mastery HUD Card
    private PanelContainer _pauseBannerPanel = null!;
    private CenterContainer _survivalCenterContainer = null!;
    private PanelContainer _survivalBannerPanel = null!;
    private StyleBox _survivalPanelCrimsonStyle = null!;
    private StyleBox _survivalPanelGoldStyle = null!;
    private Label _survivalTitleLabel = null!;
    private Label _survivalTimerLabel = null!;
    private ProgressBar _survivalTimerBar = null!;
    private StyleBoxFlat _survivalBarCrimsonFill = null!;
    private StyleBoxFlat _survivalBarGoldFill = null!;
    private readonly List<PanelContainer> _survivalWavePipFrames = new(6);
    private readonly List<Label> _survivalWavePipLabels = new(6);
    private StyleBox _pipClearedStyle = null!;
    private StyleBox _pipActiveStyle = null!;
    private StyleBox _pipPendingStyle = null!;
    private StyleBox _pipChestGoalStyle = null!;
    private StyleBox _pipChestUnlockedStyle = null!;
    private Label _survivalCurrentWaveLabel = null!;
    private Label _survivalNextWaveLabel = null!;

    // Bottom Action Bar
    private ProgressBar _xpBar = null!;
    private Label _levelLabel = null!;
    private Label _xpTextLabel = null!;
    private Label _goldLabel = null!;
    private Button _mountButton = null!;
    private Button _potionButton = null!;

    private NordicVitalOrbControl _healthOrb = null!;
    private Label _healthTitleLabel = null!;
    private Label _healthValueLabel = null!;

    private NordicVitalOrbControl _resourceOrb = null!;
    private Label _resourceTitleLabel = null!;
    private Label _resourceValueLabel = null!;

    private readonly List<SkillSlotWidget> _skillSlots = new();

    // Contextual Forge/NPC prompts, 3D Screen Waypoint, Quest Tracker & Toasts
    private PanelContainer _waypointHudChip = null!;
    private Label _waypointHudLabel = null!;
    private PanelContainer _questTrackerPanel = null!;
    private Button _questCollapsedButton = null!;
    private RichTextLabel _questTrackerText = null!;
    private bool _questDetailsVisible = true;
    private PanelContainer _forgePromptPanel = null!;
    private Button _forgePromptButton = null!;
    private PanelContainer _stashPromptPanel = null!;
    private Button _stashPromptButton = null!;
    private PanelContainer _portalPromptPanel = null!;
    private Button _portalPromptButton = null!;
    private PanelContainer _npcPromptPanel = null!;
    private Button _npcPromptButton = null!;
    private NpcDefinition? _nearbyNpc;
    private RunicCache3D? _nearbyCache;
    private SeitaShrine3D? _nearbyShrine;
    private CursedCairnEvent3D? _nearbyCairn;
    private LaplandWorldBuilder.RoadsideSignpostInfo? _nearbySignpost;
    private bool _nearbyElderPortal;
    private bool _nearbyVictoryExit;
    private bool _nearbyVornaThrone;
    private PanelContainer _shrineBuffPanel = null!;
    private Label _shrineBuffLabel = null!;
    private VBoxContainer _toastContainer = null!;
    private readonly List<ToastEntry> _activeToasts = new();
    private CombatDamageVignetteControl _combatVignette = null!;
    private float _hitVignetteIntensity;
    private bool _hitVignetteCold;
    private float _lowHpPulseTime;

    private CharacterClassType? _cachedSkillClass;
    private int _lastSkillBarLevel = -1;
    private int _lastSkillBarUnspent = -1;

    /// <inheritdoc />
    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        BuildLayout();
        SubscribeEvents();
        RefreshAll();
        RefreshDeviceGlyphs();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
        LootFilterService.FilterChanged -= RefreshLootFilterButton;
        UnsubscribeEvents();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        float dt = (float)delta;
        UpdateFpsCounter(dt);
        UpdatePauseBanner();
        UpdateZoneAndCompass();
        UpdateScreenWaypointChip();
        UpdateBossBar();
        UpdateSkillCooldowns();
        UpdateMountButtonState();
        UpdateContextualForgePrompt();
        UpdateCombatVignette(dt);
        UpdateToasts(dt);
        UpdateBossCinematicOverlay(dt);
    }

    private Control? _bossCinematicRoot;
    private ColorRect? _bossLetterboxTop;
    private ColorRect? _bossLetterboxBottom;
    private PanelContainer? _bossCinematicBanner;
    private Label? _bossCinematicTitleLabel;
    private Label? _bossCinematicSubtitleLabel;
    private bool _bossCinematicTargetVisible;
    private float _bossCinematicAlpha;

    private void BuildBossCinematicOverlay()
    {
        _bossCinematicRoot = new Control { Name = "BossCinematicOverlay", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _bossCinematicRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_bossCinematicRoot);

        _bossLetterboxTop = new ColorRect { Color = new Color(0.01f, 0.014f, 0.024f, 0.94f), MouseFilter = MouseFilterEnum.Ignore };
        _bossLetterboxTop.SetAnchorsPreset(LayoutPreset.TopWide);
        _bossLetterboxTop.OffsetBottom = 64f;
        _bossCinematicRoot.AddChild(_bossLetterboxTop);

        _bossLetterboxBottom = new ColorRect { Color = new Color(0.01f, 0.014f, 0.024f, 0.94f), MouseFilter = MouseFilterEnum.Ignore };
        _bossLetterboxBottom.SetAnchorsPreset(LayoutPreset.BottomWide);
        _bossLetterboxBottom.OffsetTop = -64f;
        _bossCinematicRoot.AddChild(_bossLetterboxBottom);

        Label skipHint = UiThemeHelper.CreateStyledLabel("[Space / Esc] Skip", UiThemeHelper.ParchmentText, 11);
        skipHint.HorizontalAlignment = HorizontalAlignment.Center;
        skipHint.VerticalAlignment = VerticalAlignment.Center;
        skipHint.MouseFilter = MouseFilterEnum.Ignore;
        skipHint.SetAnchorsPreset(LayoutPreset.FullRect);
        _bossLetterboxBottom.AddChild(skipHint);

        var bannerCenter = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        bannerCenter.SetAnchorsPreset(LayoutPreset.BottomWide);
        bannerCenter.OffsetTop = -172f;
        bannerCenter.OffsetBottom = -78f;
        _bossCinematicRoot.AddChild(bannerCenter);

        _bossCinematicBanner = new PanelContainer { CustomMinimumSize = new Vector2(540f, 0f), MouseFilter = MouseFilterEnum.Ignore };
        _bossCinematicBanner.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 2, 4, 24, 12));
        bannerCenter.AddChild(_bossCinematicBanner);

        var vbox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 4);
        _bossCinematicBanner.AddChild(vbox);

        _bossCinematicTitleLabel = UiThemeHelper.CreateStyledLabel("", UiThemeHelper.PaleGoldText, 26);
        _bossCinematicTitleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _bossCinematicTitleLabel.MouseFilter = MouseFilterEnum.Ignore;
        vbox.AddChild(_bossCinematicTitleLabel);

        _bossCinematicSubtitleLabel = UiThemeHelper.CreateStyledLabel("", UiThemeHelper.GoldAccent, 14);
        _bossCinematicSubtitleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _bossCinematicSubtitleLabel.MouseFilter = MouseFilterEnum.Ignore;
        vbox.AddChild(_bossCinematicSubtitleLabel);
    }

    /// <summary>Shows the cinematic letterbox bars and a lower-third boss title banner.</summary>
    public void ShowBossCinematicBanner(string title, string subtitle, Color accentColor)
    {
        if (_bossCinematicRoot is null || _bossCinematicBanner is null ||
            _bossCinematicTitleLabel is null || _bossCinematicSubtitleLabel is null)
        {
            return;
        }

        _bossCinematicTitleLabel.Text = title;
        _bossCinematicTitleLabel.AddThemeColorOverride("font_color", UiThemeHelper.PaleGoldText);
        _bossCinematicSubtitleLabel.Text = subtitle;
        _bossCinematicSubtitleLabel.AddThemeColorOverride("font_color", accentColor);
        _bossCinematicBanner.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.03f, 0.035f, 0.055f, 0.90f), accentColor, 2, 4, 28, 12));
        _bossCinematicTargetVisible = true;
        _bossCinematicRoot.Visible = true;
    }

    /// <summary>Fades out the cinematic letterbox bars and boss title banner.</summary>
    public void HideBossCinematicBanner()
    {
        _bossCinematicTargetVisible = false;
    }

    private void UpdateBossCinematicOverlay(float dt)
    {
        if (_bossCinematicRoot is null)
        {
            return;
        }

        _bossCinematicAlpha = Mathf.MoveToward(_bossCinematicAlpha, _bossCinematicTargetVisible ? 1f : 0f, dt * 3.2f);
        _bossCinematicRoot.Modulate = new Color(1f, 1f, 1f, _bossCinematicAlpha);
        _bossCinematicRoot.Visible = _bossCinematicAlpha > 0.01f || _bossCinematicTargetVisible;
    }

    /// <summary>
    /// Flashes a crisp crimson (or icy frost-blue) screen-edge vignette when the hero takes combat damage.
    /// </summary>
    public void TriggerHitVignette(float intensity, bool isCold = false)
    {
        _hitVignetteIntensity = Mathf.Clamp(MathF.Max(_hitVignetteIntensity, intensity), 0f, 1.0f);
        _hitVignetteCold = isCold;
    }

    private void UpdateCombatVignette(float dt)
    {
        if (_combatVignette is null)
        {
            return;
        }

        _lowHpPulseTime += dt * 4.2f;
        _hitVignetteIntensity = Mathf.MoveToward(_hitVignetteIntensity, 0f, dt * 3.2f);

        float lowHpAlpha = 0f;
        if (GameSession.Instance is { ActiveCharacter: not null } session &&
            session.CurrentHealth > 0f &&
            session.Stats.MaxHealth > 1f)
        {
            float hpPct = session.CurrentHealth / session.Stats.MaxHealth;
            if (hpPct < 0.32f)
            {
                float severity = Mathf.Clamp((0.32f - hpPct) / 0.25f, 0.15f, 1.0f);
                lowHpAlpha = severity * (0.42f + 0.30f * (0.5f + 0.5f * MathF.Sin(_lowHpPulseTime)));
            }
        }

        bool needsDraw = _hitVignetteIntensity > 0.01f || lowHpAlpha > 0.01f || _combatVignette.Visible;
        _combatVignette.HitFlashAlpha = _hitVignetteIntensity;
        _combatVignette.IsColdFlash = _hitVignetteCold;
        _combatVignette.LowHealthPulseAlpha = lowHpAlpha;
        _combatVignette.Visible = _hitVignetteIntensity > 0.01f || lowHpAlpha > 0.01f;
        if (needsDraw)
        {
            _combatVignette.QueueRedraw();
        }
    }

    /// <summary>
    /// Refreshes all HUD readouts from <see cref="GameSession.Instance"/>.
    /// </summary>
    public void RefreshAll()
    {
        if (_xpBar is null)
        {
            return;
        }

        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;

        if (session is null || character is null)
        {
            _bossPanel.Visible = false;
            _forgePromptPanel.Visible = false;
            return;
        }

        ComputedCharacterStats stats = session.Stats;
        bool isWarrior = character.ClassType == CharacterClassType.Warrior;

        // Objective banner
        _objectiveLabel.Text = character.GateTrialCompleted
            ? "Gate Unsealed — Beyond the Wall Awaits!"
            : "Act I: Lapland Frontier — Reach Lv 20 & Defeat Vorna at the Routamuuri Gate";
        _objectiveLabel.AddThemeColorOverride(
            "font_color",
            character.GateTrialCompleted ? UiThemeHelper.GoldAccent : UiThemeHelper.PaleGoldText);

        RefreshVitalsFast();

        Color resourceColor = isWarrior ? UiThemeHelper.WarriorFuryAmber : UiThemeHelper.SorcererManaCyan;
        _resourceOrb.LiquidColor = resourceColor;
        _resourceOrb.QueueRedraw();
        _resourceTitleLabel.AddThemeColorOverride("font_color", UiThemeHelper.PaleGoldText);

        if (_cachedSkillClass != character.ClassType)
        {
            _cachedSkillClass = character.ClassType;
            RefreshSkillNames(character.ClassType);
        }
        RefreshSkillBarState(character);

        RefreshQuestTracker(character);
        UpdateBossBar();
    }

    /// <summary>
    /// Zero-allocation fast vitals/XP/Gold/Boss refresh invoked during continuous Health/Mana regeneration
    /// so passive regen never triggers expensive UI stylebox or BBCode rebuilds.
    /// </summary>
    private void RefreshVitalsFast()
    {
        if (_xpBar is null)
        {
            return;
        }

        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is null || character is null)
        {
            return;
        }

        ComputedCharacterStats stats = session.Stats;
        bool isWarrior = character.ClassType == CharacterClassType.Warrior;

        RefreshShortcutLabels(character);
        if (_lastSkillBarLevel != character.Level || _lastSkillBarUnspent != character.UnspentSkillPoints)
        {
            RefreshSkillBarState(character);
        }

        long nextXp = Math.Max(1L, session.GetExperienceForNextLevel(character.Level));
        _levelLabel.Text = $"LV {character.Level}";
        if (character.Level >= 60)
        {
            _xpBar.MaxValue = 1.0;
            _xpBar.Value = 1.0;
            _xpTextLabel.Text = "MAX LEVEL";
        }
        else
        {
            _xpBar.MaxValue = nextXp;
            _xpBar.Value = Math.Clamp(character.Experience, 0L, nextXp);
            _xpTextLabel.Text = $"XP {character.Experience:N0} / {nextXp:N0}";
        }

        _goldLabel.Text = $"{character.Gold:N0} Gold";
        string potionGlyph = InputDeviceManager.Instance?.GetPromptGlyph("use_potion") ?? "[R]";
        _potionButton.Text = $"{potionGlyph} Potion {character.PotionCount}/{GameSession.MaxHealthPotions}";
        _potionButton.Disabled = character.PotionCount <= 0;

        float maxHp = Math.Max(1f, stats.MaxHealth);
        _healthOrb.FillRatio = Mathf.Clamp(session.CurrentHealth / maxHp, 0f, 1f);
        _healthTitleLabel.Text = "LIFE";
        _healthValueLabel.Text = $"{Mathf.CeilToInt(session.CurrentHealth)} / {Mathf.RoundToInt(maxHp)}";

        float maxRes = Math.Max(1f, stats.MaxResource);
        _resourceOrb.LiquidColor = isWarrior ? UiThemeHelper.WarriorFuryAmber : UiThemeHelper.SorcererManaCyan;
        _resourceOrb.FillRatio = Mathf.Clamp(session.CurrentResource / maxRes, 0f, 1f);
        _resourceTitleLabel.Text = isWarrior ? "FURY" : "MANA";
        _resourceValueLabel.Text = $"{Mathf.FloorToInt(session.CurrentResource)} / {Mathf.RoundToInt(maxRes)}";

        UpdateBossBar();
    }

    private void BuildLayout()
    {
        _combatVignette = new CombatDamageVignetteControl
        {
            Name = "CombatDamageVignette",
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false
        };
        _combatVignette.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_combatVignette);

        BuildBossBar();
        BuildPauseBanner();
        BuildZoneObjectiveBanner();
        BuildBossCinematicOverlay();
        BuildQuestTrackerCard();
        BuildMinimapRadar();
        BuildBottomActionBar();
        BuildContextualForgePrompt();
        BuildScreenWaypointChip();
        BuildToastFeed();
    }

    /// <summary>
    /// Toggles the right-side Quest Details panel on <c>[Q]</c> (collapsing into a tiny pill when hidden).
    /// </summary>
    public void ToggleQuestTrackerVisibility()
    {
        _questDetailsVisible = !_questDetailsVisible;
        SyncQuestTrackerVisibility();
    }

    private void SyncQuestTrackerVisibility()
    {
        if (_questTrackerPanel is not null)
        {
            _questTrackerPanel.Visible = _questDetailsVisible;
        }
        if (_questCollapsedButton is not null)
        {
            _questCollapsedButton.Visible = !_questDetailsVisible;
        }
    }

    private void BuildQuestTrackerCard()
    {
        _questTrackerPanel = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Stop
        };
        _questTrackerPanel.SetAnchorsPreset(LayoutPreset.TopRight);
        _questTrackerPanel.OffsetLeft = -450f;
        _questTrackerPanel.OffsetRight = -18f;
        _questTrackerPanel.OffsetTop = 18f;
        _questTrackerPanel.OffsetBottom = 310f;
        _questTrackerPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.05f, 0.055f, 0.07f, 0.90f), UiThemeHelper.BronzeBorder, 1, 5, 14, 12));
        AddChild(_questTrackerPanel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        _questTrackerPanel.AddChild(vbox);

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(topRow);

        Label hdr = UiThemeHelper.CreateStyledLabel("❖ QUEST DETAILS", UiThemeHelper.GoldAccent, 13);
        hdr.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        topRow.AddChild(hdr);

        var pinBtn = new Button { Text = "◆ Guide", CustomMinimumSize = new Vector2(68f, 24f) };
        UiThemeHelper.ApplyButtonTheme(pinBtn, fontSize: 11);
        pinBtn.Pressed += () =>
        {
            CharacterSaveData? c = GameSession.Instance?.ActiveCharacter;
            if (QuestService.GetTrackedQuestGuidanceXZ(c) is { } gz)
            {
                WorldMapService.SetCustomWaypoint(gz);
                GameSession.Instance?.PostNotification("◆ Quest target pinned on Minimap & World Map!");
            }
        };
        topRow.AddChild(pinBtn);

        var journalBtn = new Button { Text = "[J] Journal", CustomMinimumSize = new Vector2(76f, 24f) };
        UiThemeHelper.ApplyButtonTheme(journalBtn, fontSize: 11);
        journalBtn.Pressed += () => QuestsButtonPressed?.Invoke();
        topRow.AddChild(journalBtn);

        var hideBtn = new Button { Text = "[Q] Hide", CustomMinimumSize = new Vector2(68f, 24f) };
        UiThemeHelper.ApplyButtonTheme(hideBtn, fontSize: 11);
        hideBtn.Pressed += ToggleQuestTrackerVisibility;
        topRow.AddChild(hideBtn);

        _objectiveLabel = UiThemeHelper.CreateStyledLabel(
            "Act I: Lapland Frontier — Reach Lv 20 & Defeat Vorna at the Routamuuri Gate",
            UiThemeHelper.PaleGoldText,
            11,
            wrap: true);
        vbox.AddChild(_objectiveLabel);

        vbox.AddChild(UiThemeHelper.CreateDivider());

        _questTrackerText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _questTrackerText.AddThemeFontSizeOverride("normal_font_size", 12);
        _questTrackerText.AddThemeFontSizeOverride("bold_font_size", 14);
        vbox.AddChild(_questTrackerText);

        // Collapsed top-right pill shown when [Q] hides the Quest Details panel
        _questCollapsedButton = new Button
        {
            Text = "❖ Quests Hidden — Press [Q] to Show",
            Visible = false,
            CustomMinimumSize = new Vector2(246f, 32f)
        };
        _questCollapsedButton.SetAnchorsPreset(LayoutPreset.TopRight);
        _questCollapsedButton.OffsetLeft = -268f;
        _questCollapsedButton.OffsetRight = -18f;
        _questCollapsedButton.OffsetTop = 18f;
        _questCollapsedButton.OffsetBottom = 50f;
        UiThemeHelper.ApplyButtonTheme(_questCollapsedButton, fontSize: 12);
        _questCollapsedButton.Pressed += ToggleQuestTrackerVisibility;
        AddChild(_questCollapsedButton);
    }

    private void RefreshQuestTracker(CharacterSaveData character)
    {
        if (_questTrackerText is null)
        {
            return;
        }

        QuestService.EnsureInitialized(character);
        QuestDefinition? tracked = !string.IsNullOrWhiteSpace(character.TrackedQuestId)
            ? QuestCatalog.GetQuest(character.TrackedQuestId)
            : null;

        if (tracked is null || !QuestService.IsQuestActive(character, tracked.QuestId))
        {
            _questTrackerText.Text =
                "[color=#ffca45]! Speak to villagers in Rovakylä ([lb]E[rb]) or open [lb]J[rb] Journal to take on new Lapland tasks.[/color]";
            return;
        }

        bool ready = QuestService.AreAllObjectivesComplete(character, tracked);
        NpcDefinition? turnInNpc = QuestCatalog.GetNpc(tracked.TurnInNpcId);
        var sb = new System.Text.StringBuilder();

        string sagaTag = tracked.IsMainSaga
            ? $"[color=#ffd257]★ MAIN SAGA • Lv {tracked.RecommendedLevel}[/color]"
            : $"[color=#9ec4ea]Lv {tracked.RecommendedLevel} Quest[/color]";
        sb.AppendLine($"[b][color=#f0dcad]{UiThemeHelper.EscapeBbcode(tracked.Title)}[/color][/b]  {sagaTag}");

        if (ready)
        {
            sb.AppendLine($"[color=#5ee27a][b]★ Ready to Turn In — Speak to {UiThemeHelper.EscapeBbcode(turnInNpc?.DisplayName ?? "Villager")} ([lb]E[rb])![/b][/color]");
        }
        else
        {
            sb.AppendLine($"[color=#9b978e]{UiThemeHelper.EscapeBbcode(tracked.InProgressReminderText)}[/color]");
        }

        sb.AppendLine();
        for (int i = 0; i < tracked.Objectives.Count; i++)
        {
            QuestObjectiveDefinition obj = tracked.Objectives[i];
            int cur = QuestService.GetObjectiveProgress(character, tracked.QuestId, i);
            bool done = cur >= obj.RequiredCount;
            string col = done ? "5ee27a" : "e2e6f0";
            string sym = done ? "✓" : "•";
            sb.AppendLine($"[color=#{col}]{sym} {UiThemeHelper.EscapeBbcode(obj.Description)}  [b]({cur}/{obj.RequiredCount})[/b][/color]");
        }

        // Reward preview line
        var rewards = new List<string>();
        if (tracked.RewardXp > 0) rewards.Add($"+{tracked.RewardXp:N0} XP");
        if (tracked.RewardGold > 0) rewards.Add($"+{tracked.RewardGold:N0}g");
        if (tracked.RewardSkillPoints > 0) rewards.Add($"+{tracked.RewardSkillPoints} Skill Pt");
        if (!string.IsNullOrWhiteSpace(tracked.RewardItemSummary)) rewards.Add(tracked.RewardItemSummary);
        if (rewards.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine($"[color=#d8b455]Rewards:[/color] [color=#cfc8b8]{UiThemeHelper.EscapeBbcode(string.Join(" • ", rewards))}[/color]");
        }

        // Other active quests summary
        int otherCount = 0;
        foreach (string activeId in character.ActiveQuestIds)
        {
            if (activeId == tracked.QuestId) continue;
            QuestDefinition? other = QuestCatalog.GetQuest(activeId);
            if (other is null) continue;
            if (otherCount == 0)
            {
                sb.AppendLine();
                sb.AppendLine("[color=#8e8c84]Other Active Quests ([lb]J[rb] to switch):[/color]");
            }
            bool otherReady = QuestService.AreAllObjectivesComplete(character, other);
            NpcDefinition? otherTurnIn = otherReady ? QuestCatalog.GetNpc(other.TurnInNpcId) : null;
            string tag = otherReady
                ? $"[color=#5ee27a](Ready → {UiThemeHelper.EscapeBbcode(otherTurnIn?.DisplayName ?? "Villager")})[/color]"
                : $"[color=#8e8c84](Lv {other.RecommendedLevel})[/color]";
            sb.AppendLine($"[color=#b8b3a6]◦ {UiThemeHelper.EscapeBbcode(other.Title)}[/color] {tag}");
            otherCount++;
        }

        _questTrackerText.Text = sb.ToString();
    }

    private void BuildMinimapRadar()
    {
        var minimap = new MinimapWidget { Name = "MinimapWidget" };
        minimap.OpenFullMapRequested += () => MapButtonPressed?.Invoke();
        AddChild(minimap);
    }

    private void BuildPauseBanner()
    {
        var center = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        center.SetAnchorsPreset(LayoutPreset.TopWide);
        center.OffsetTop = 112f;
        center.OffsetBottom = 160f;
        AddChild(center);

        _pauseBannerPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _pauseBannerPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 2, 6, 22, 10));
        center.AddChild(_pauseBannerPanel);

        Label label = UiThemeHelper.CreateStyledLabel(
            "[PAUSED] GAME PAUSED — Inspect Gear / Press [P] or Close Menu to Resume",
            UiThemeHelper.GoldAccent,
            16);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.MouseFilter = MouseFilterEnum.Ignore;
        _pauseBannerPanel.AddChild(label);

        _survivalCenterContainer = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        _survivalCenterContainer.SetAnchorsPreset(LayoutPreset.TopWide);
        _survivalCenterContainer.OffsetTop = 18f;
        _survivalCenterContainer.OffsetBottom = 132f;
        AddChild(_survivalCenterContainer);

        _survivalPanelCrimsonStyle = UiThemeHelper.CreatePanelStyle(
            new Color(0.05f, 0.045f, 0.06f, 0.94f),
            UiThemeHelper.CrimsonHealthBright,
            2, 6, 16, 10);
        _survivalPanelGoldStyle = UiThemeHelper.CreatePanelStyle(
            new Color(0.06f, 0.055f, 0.04f, 0.95f),
            UiThemeHelper.GoldAccent,
            2, 6, 16, 10);

        _survivalBannerPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(590f, 0f),
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _survivalBannerPanel.AddThemeStyleboxOverride("panel", _survivalPanelCrimsonStyle);
        _survivalCenterContainer.AddChild(_survivalBannerPanel);

        var survVbox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        survVbox.AddThemeConstantOverride("separation", 5);
        _survivalBannerPanel.AddChild(survVbox);

        // Row 1: Tower Title + Bold 1:00 Countdown Clock
        var headerRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 12);
        survVbox.AddChild(headerRow);

        _survivalTitleLabel = UiThemeHelper.CreateStyledLabel("☠ CORRUPTED TOWER", UiThemeHelper.PaleGoldText, 15);
        _survivalTitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _survivalTitleLabel.MouseFilter = MouseFilterEnum.Ignore;
        headerRow.AddChild(_survivalTitleLabel);

        _survivalTimerLabel = UiThemeHelper.CreateStyledLabel("1:00", UiThemeHelper.GoldAccent, 17);
        _survivalTimerLabel.HorizontalAlignment = HorizontalAlignment.Right;
        _survivalTimerLabel.MouseFilter = MouseFilterEnum.Ignore;
        headerRow.AddChild(_survivalTimerLabel);

        // Row 2: Visual Countdown Progress Bar
        _survivalBarCrimsonFill = new StyleBoxFlat
        {
            BgColor = new Color(0.86f, 0.20f, 0.18f, 0.95f),
            BorderWidthTop = 1,
            BorderColor = new Color(1.0f, 0.58f, 0.45f, 0.75f),
            CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3
        };
        _survivalBarGoldFill = new StyleBoxFlat
        {
            BgColor = new Color(0.95f, 0.76f, 0.20f, 0.96f),
            BorderWidthTop = 1,
            BorderColor = new Color(1.0f, 0.95f, 0.65f, 0.85f),
            CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3
        };
        var barBgStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.09f, 0.08f, 0.11f, 0.95f),
            BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1,
            BorderColor = new Color(0.32f, 0.28f, 0.24f, 0.85f),
            CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3
        };

        _survivalTimerBar = new ProgressBar
        {
            MinValue = 0.0,
            MaxValue = CursedCairnEvent3D.SurvivalDurationSeconds,
            Value = CursedCairnEvent3D.SurvivalDurationSeconds,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(556f, 13f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _survivalTimerBar.AddThemeStyleboxOverride("background", barBgStyle);
        _survivalTimerBar.AddThemeStyleboxOverride("fill", _survivalBarCrimsonFill);
        survVbox.AddChild(_survivalTimerBar);

        // Row 3: 6 Visual Wave Checkpoint Pips + Current Wave Status
        var waveRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        waveRow.AddThemeConstantOverride("separation", 5);
        survVbox.AddChild(waveRow);

        _pipClearedStyle = UiThemeHelper.CreatePanelStyle(new Color(0.10f, 0.24f, 0.14f, 0.95f), UiThemeHelper.SuccessGreen, 1, 3, 6, 2);
        _pipActiveStyle = UiThemeHelper.CreatePanelStyle(new Color(0.28f, 0.14f, 0.08f, 0.96f), new Color(1.0f, 0.56f, 0.24f), 1, 3, 6, 2);
        _pipPendingStyle = UiThemeHelper.CreatePanelStyle(new Color(0.08f, 0.08f, 0.10f, 0.92f), new Color(0.28f, 0.29f, 0.34f), 1, 3, 6, 2);
        _pipChestGoalStyle = UiThemeHelper.CreatePanelStyle(new Color(0.16f, 0.13f, 0.06f, 0.95f), new Color(0.76f, 0.58f, 0.22f), 1, 3, 8, 2);
        _pipChestUnlockedStyle = UiThemeHelper.CreatePanelStyle(new Color(0.32f, 0.24f, 0.06f, 0.98f), UiThemeHelper.GoldAccent, 2, 3, 8, 2);

        _survivalWavePipFrames.Clear();
        _survivalWavePipLabels.Clear();
        for (int w = 1; w <= CursedCairnEvent3D.RequiredWavesForChest; w++)
        {
            var pipFrame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            pipFrame.AddThemeStyleboxOverride("panel", w == CursedCairnEvent3D.RequiredWavesForChest ? _pipChestGoalStyle : _pipPendingStyle);
            waveRow.AddChild(pipFrame);

            string initText = w == CursedCairnEvent3D.RequiredWavesForChest ? "★ 6 CHEST" : $"W{w}";
            Label pipLbl = UiThemeHelper.CreateStyledLabel(initText, UiThemeHelper.MutedText, 11);
            pipLbl.HorizontalAlignment = HorizontalAlignment.Center;
            pipLbl.MouseFilter = MouseFilterEnum.Ignore;
            pipFrame.AddChild(pipLbl);

            _survivalWavePipFrames.Add(pipFrame);
            _survivalWavePipLabels.Add(pipLbl);
        }

        _survivalCurrentWaveLabel = UiThemeHelper.CreateStyledLabel("", new Color(0.92f, 0.91f, 0.88f), 12);
        _survivalCurrentWaveLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _survivalCurrentWaveLabel.HorizontalAlignment = HorizontalAlignment.Right;
        _survivalCurrentWaveLabel.MouseFilter = MouseFilterEnum.Ignore;
        waveRow.AddChild(_survivalCurrentWaveLabel);

        // Row 4: Incoming Next Wave Preview / Mastery Chest Unsealed Callout
        _survivalNextWaveLabel = UiThemeHelper.CreateStyledLabel("", new Color(0.46f, 0.92f, 1.0f), 12);
        _survivalNextWaveLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _survivalNextWaveLabel.MouseFilter = MouseFilterEnum.Ignore;
        survVbox.AddChild(_survivalNextWaveLabel);
    }

    private void BuildBossBar()
    {
        var topCenter = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        topCenter.SetAnchorsPreset(LayoutPreset.TopWide);
        topCenter.OffsetTop = 18f;
        topCenter.OffsetBottom = 104f;
        AddChild(topCenter);

        _bossPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(680f, 70f),
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _bossPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.CrimsonHealthBright, 2, 4, 18, 10));
        topCenter.AddChild(_bossPanel);

        var vbox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        vbox.AddThemeConstantOverride("separation", 6);
        _bossPanel.AddChild(vbox);

        var titleRow = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        vbox.AddChild(titleRow);

        _bossNameLabel = UiThemeHelper.CreateStyledLabel("BOSS", UiThemeHelper.PaleGoldText, 18);
        _bossNameLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _bossNameLabel.MouseFilter = MouseFilterEnum.Ignore;
        titleRow.AddChild(_bossNameLabel);

        _bossPercentLabel = UiThemeHelper.CreateStyledLabel("100%", UiThemeHelper.CrimsonHealthBright, 15);
        _bossPercentLabel.MouseFilter = MouseFilterEnum.Ignore;
        titleRow.AddChild(_bossPercentLabel);

        _bossHealthBar = new ProgressBar
        {
            CustomMinimumSize = new Vector2(0f, 18f),
            ShowPercentage = false,
            MinValue = 0.0,
            MaxValue = 1.0,
            Value = 1.0,
            MouseFilter = MouseFilterEnum.Ignore
        };
        UiThemeHelper.ApplyProgressBarTheme(
            _bossHealthBar,
            UiThemeHelper.CrimsonHealthBright,
            borderColor: UiThemeHelper.BronzeBorder,
            cornerRadius: 3);
        vbox.AddChild(_bossHealthBar);
    }

    /// <summary>
    /// Shows or hides the top-left FPS readout and rolling sparkline graph (<c>[G]</c> or <c>[F3]</c>).
    /// </summary>
    public void ToggleFpsDisplay()
    {
        _fpsVisible = !_fpsVisible;
        if (_fpsLabel is not null)
        {
            _fpsLabel.Visible = _fpsVisible;
        }
        if (_fpsSparkline is not null)
        {
            _fpsSparkline.Visible = _fpsVisible;
        }
        if (_fpsToggleButton is not null)
        {
            _fpsToggleButton.Text = _fpsVisible ? "[G] Hide FPS" : "[G] Show FPS";
        }
        if (_topLeftPanel is not null)
        {
            _topLeftPanel.Size = new Vector2(_topLeftPanel.Size.X, 0f);
        }
    }

    /// <summary>
    /// Toggles the rule-based Loot Filter on or off live during gameplay (<c>[L]</c>).
    /// </summary>
    public void ToggleLootFilter()
    {
        bool next = !LootFilterService.Config.Enabled;
        LootFilterService.SetEnabled(next);
        GameSession.Instance?.PostNotification(
            next ? "Loot Filter: ON (applying active rules)" : "Loot Filter: OFF (showing all ground drops)");
        RefreshLootFilterButton();
    }

    private void RefreshLootFilterButton()
    {
        if (_lootFilterToggleButton is null || !IsInstanceValid(_lootFilterToggleButton))
        {
            return;
        }

        bool on = LootFilterService.Config.Enabled;
        _lootFilterToggleButton.Text = on ? "[L] Loot: ON" : "[L] Loot: OFF";
        _lootFilterToggleButton.Modulate = on
            ? new Color(0.68f, 1.0f, 0.78f)
            : new Color(0.74f, 0.76f, 0.80f);
    }

    private void BuildZoneObjectiveBanner()
    {
        // Clean Top-Left FPS Counter + Scrolling FPS Sparkline Graph + Zone Telemetry + [Esc] Menu button
        _topLeftPanel = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Stop
        };
        _topLeftPanel.SetAnchorsPreset(LayoutPreset.TopLeft);
        _topLeftPanel.OffsetLeft = 18f;
        _topLeftPanel.OffsetRight = 568f;
        _topLeftPanel.OffsetTop = 16f;
        _topLeftPanel.OffsetBottom = 16f;
        _topLeftPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.04f, 0.045f, 0.06f, 0.90f), UiThemeHelper.IronBorder, 1, 5, 12, 8));
        AddChild(_topLeftPanel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 5);
        _topLeftPanel.AddChild(vbox);

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(topRow);

        _fpsLabel = UiThemeHelper.CreateStyledLabel("FPS --  •  -- ms", UiThemeHelper.SuccessGreen, 12);
        _fpsLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _fpsLabel.Visible = _fpsVisible;
        topRow.AddChild(_fpsLabel);

        var spacerWhenHidden = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        topRow.AddChild(spacerWhenHidden);

        _skillsAlertButton = new Button
        {
            Text = "+1 Skill Pt [K]",
            Visible = false,
            CustomMinimumSize = new Vector2(104f, 24f)
        };
        UiThemeHelper.ApplyButtonTheme(_skillsAlertButton, isPrimary: true, fontSize: 11);
        _skillsAlertButton.Pressed += () => SkillsButtonPressed?.Invoke();
        topRow.AddChild(_skillsAlertButton);

        _fpsToggleButton = new Button
        {
            Text = _fpsVisible ? "[G] Hide FPS" : "[G] Show FPS",
            CustomMinimumSize = new Vector2(88f, 24f)
        };
        UiThemeHelper.ApplyButtonTheme(_fpsToggleButton, fontSize: 11);
        _fpsToggleButton.Pressed += ToggleFpsDisplay;
        topRow.AddChild(_fpsToggleButton);

        _lootFilterToggleButton = new Button
        {
            Text = "[L] Loot: ON",
            CustomMinimumSize = new Vector2(96f, 24f)
        };
        UiThemeHelper.ApplyButtonTheme(_lootFilterToggleButton, fontSize: 11);
        _lootFilterToggleButton.Pressed += ToggleLootFilter;
        topRow.AddChild(_lootFilterToggleButton);
        LootFilterService.FilterChanged += RefreshLootFilterButton;

        _menuShortcutButton = new Button
        {
            Text = "[Esc] Menu",
            CustomMinimumSize = new Vector2(84f, 24f)
        };
        UiThemeHelper.ApplyButtonTheme(_menuShortcutButton, fontSize: 11);
        _menuShortcutButton.Pressed += () => GameUiRoot.Instance?.ToggleSystemMenu();
        topRow.AddChild(_menuShortcutButton);

        _fpsSparkline = new FpsSparklineControl
        {
            CustomMinimumSize = new Vector2(0f, 48f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = _fpsVisible
        };
        vbox.AddChild(_fpsSparkline);

        _zoneLocationLabel = UiThemeHelper.CreateStyledLabel(
            "Rovakylä Frontier Camp  •  Camp 0m  |  Gate 725m",
            UiThemeHelper.PaleGoldText,
            12,
            wrap: false);
        vbox.AddChild(_zoneLocationLabel);

        RefreshLootFilterButton();
    }

    private void BuildBottomActionBar()
    {
        var bottomCenter = new Control
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        bottomCenter.SetAnchorsPreset(LayoutPreset.BottomWide);
        bottomCenter.OffsetTop = -172f;
        bottomCenter.OffsetBottom = -16f;
        AddChild(bottomCenter);

        var centerWrapper = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        centerWrapper.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bottomCenter.AddChild(centerWrapper);

        var barPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(960f, 152f),
            MouseFilter = MouseFilterEnum.Stop
        };
        barPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 2, 6, 16, 10));
        centerWrapper.AddChild(barPanel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 8);
        barPanel.AddChild(rootVBox);

        // Top strip: Level | XP bar | Gold | Potion
        var topStrip = new HBoxContainer();
        topStrip.AddThemeConstantOverride("separation", 12);
        rootVBox.AddChild(topStrip);

        _levelLabel = UiThemeHelper.CreateStyledLabel("LV 1", UiThemeHelper.GoldAccent, 15);
        _levelLabel.CustomMinimumSize = new Vector2(64f, 0f);
        topStrip.AddChild(_levelLabel);

        var xpStack = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 20f)
        };
        topStrip.AddChild(xpStack);

        _xpBar = new ProgressBar
        {
            ShowPercentage = false,
            MinValue = 0.0,
            MaxValue = 100.0,
            Value = 0.0
        };
        _xpBar.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        UiThemeHelper.ApplyProgressBarTheme(_xpBar, UiThemeHelper.XpGold, borderColor: UiThemeHelper.BronzeBorder, cornerRadius: 3);
        xpStack.AddChild(_xpBar);

        _xpTextLabel = UiThemeHelper.CreateStyledLabel("XP 0 / 100", UiThemeHelper.PaleGoldText, 12);
        _xpTextLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _xpTextLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        xpStack.AddChild(_xpTextLabel);

        _goldLabel = UiThemeHelper.CreateStyledLabel("0 Gold", UiThemeHelper.GoldAccent, 14);
        _goldLabel.CustomMinimumSize = new Vector2(100f, 0f);
        _goldLabel.HorizontalAlignment = HorizontalAlignment.Right;
        topStrip.AddChild(_goldLabel);

        _mountButton = new Button
        {
            Text = "[Locked] [Z] Reindeer",
            CustomMinimumSize = new Vector2(138f, 28f),
            TooltipText = "Help Ukko Joulupukki in Rovakylä Village to unlock Valkko the Lapland Reindeer ([Z])."
        };
        UiThemeHelper.ApplyButtonTheme(_mountButton, isPrimary: false, fontSize: 12);
        _mountButton.Pressed += () => PlayerController3D.Instance?.TryToggleMount();
        topStrip.AddChild(_mountButton);

        _potionButton = new Button
        {
            Text = $"[R] Potion 3/{GameSession.MaxHealthPotions}",
            CustomMinimumSize = new Vector2(134f, 28f)
        };
        UiThemeHelper.ApplyButtonTheme(_potionButton, isPrimary: false, fontSize: 13);
        _potionButton.Pressed += () => GameSession.Instance?.TryUsePotion();
        topStrip.AddChild(_potionButton);

        // Main row: Life | 6 Skill Slots | Fury/Mana
        var mainRow = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        mainRow.AddThemeConstantOverride("separation", 14);
        rootVBox.AddChild(mainRow);

        // Left: Sculpted Crimson Life Orb
        mainRow.AddChild(BuildVitalOrbWidget(
            title: "LIFE",
            liquidColor: UiThemeHelper.CrimsonHealth,
            out _healthOrb,
            out _healthTitleLabel,
            out _healthValueLabel));

        // Center: 6 Skill Slots
        var skillsRow = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        skillsRow.AddThemeConstantOverride("separation", 8);
        mainRow.AddChild(skillsRow);

        foreach (string actionName in SkillActions)
        {
            SkillSlotWidget widget = CreateSkillSlotWidget(actionName);
            string capturedAction = actionName;
            widget.Frame.GuiInput += (@event) =>
            {
                if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                {
                    CharacterSaveData? c = GameSession.Instance?.ActiveCharacter;
                    if (SkillTreeCatalog.GetAllocatedActionSkillRank(c, capturedAction) <= 0)
                    {
                        SkillsButtonPressed?.Invoke();
                    }
                }
            };
            _skillSlots.Add(widget);
            skillsRow.AddChild(widget.Frame);
        }

        // Right: Sculpted Fury / Mana Orb
        mainRow.AddChild(BuildVitalOrbWidget(
            title: "FURY",
            liquidColor: UiThemeHelper.WarriorFuryAmber,
            out _resourceOrb,
            out _resourceTitleLabel,
            out _resourceValueLabel));
    }

    private static Control BuildVitalOrbWidget(
        string title,
        Color liquidColor,
        out NordicVitalOrbControl orb,
        out Label titleLabel,
        out Label valueLabel)
    {
        var holder = new Control
        {
            CustomMinimumSize = new Vector2(112f, 96f),
            MouseFilter = MouseFilterEnum.Ignore
        };

        orb = new NordicVitalOrbControl
        {
            LiquidColor = liquidColor,
            FillRatio = 1.0f,
            MouseFilter = MouseFilterEnum.Ignore
        };
        orb.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        holder.AddChild(orb);

        var textStack = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        textStack.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        textStack.AddThemeConstantOverride("separation", 1);
        holder.AddChild(textStack);

        titleLabel = UiThemeHelper.CreateStyledLabel(title, UiThemeHelper.PaleGoldText, 11);
        titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        titleLabel.MouseFilter = MouseFilterEnum.Ignore;
        textStack.AddChild(titleLabel);

        valueLabel = UiThemeHelper.CreateStyledLabel("100 / 100", Colors.White, 12);
        valueLabel.HorizontalAlignment = HorizontalAlignment.Center;
        valueLabel.MouseFilter = MouseFilterEnum.Ignore;
        textStack.AddChild(valueLabel);

        return holder;
    }

    private static SkillSlotWidget CreateSkillSlotWidget(string actionName)
    {
        var frame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(88f, 84f)
        };
        bool isCore = string.Equals(actionName, "skill_core", StringComparison.Ordinal);
        frame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(
                UiThemeHelper.CardBg,
                isCore ? UiThemeHelper.GoldAccent : UiThemeHelper.BronzeBorder,
                isCore ? 2 : 1,
                4,
                5,
                5));

        var overlayRoot = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        frame.AddChild(overlayRoot);

        var cooldownFill = new ColorRect
        {
            Color = new Color(0.02f, 0.025f, 0.04f, 0.80f),
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        cooldownFill.SetAnchorsPreset(LayoutPreset.BottomWide);
        overlayRoot.AddChild(cooldownFill);

        var vbox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        vbox.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        vbox.AddThemeConstantOverride("separation", 2);
        overlayRoot.AddChild(vbox);

        var nameLabel = new Label
        {
            Text = actionName,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        nameLabel.AddThemeColorOverride("font_color", UiThemeHelper.ParchmentText);
        nameLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(nameLabel);

        var glyphLabel = new Label
        {
            Text = "[?]",
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        glyphLabel.AddThemeColorOverride("font_color", UiThemeHelper.GoldAccent);
        glyphLabel.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(glyphLabel);

        var cooldownLabel = new Label
        {
            Text = string.Empty,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        cooldownLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        cooldownLabel.AddThemeColorOverride("font_color", UiThemeHelper.PaleGoldText);
        cooldownLabel.AddThemeFontSizeOverride("font_size", 17);
        overlayRoot.AddChild(cooldownLabel);

        return new SkillSlotWidget
        {
            ActionName = actionName,
            Frame = frame,
            NameLabel = nameLabel,
            CooldownFill = cooldownFill,
            CooldownLabel = cooldownLabel,
            GlyphLabel = glyphLabel
        };
    }

    private void BuildContextualForgePrompt()
    {
        var promptAnchor = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        promptAnchor.SetAnchorsPreset(LayoutPreset.BottomWide);
        promptAnchor.OffsetTop = -224f;
        promptAnchor.OffsetBottom = -178f;
        AddChild(promptAnchor);

        var promptRow = new HBoxContainer();
        promptRow.AddThemeConstantOverride("separation", 12);
        promptAnchor.AddChild(promptRow);

        _npcPromptPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop
        };
        _npcPromptPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, new Color(0.50f, 0.94f, 0.58f), 2, 4, 14, 6));
        promptRow.AddChild(_npcPromptPanel);

        _npcPromptButton = new Button
        {
            Text = "Press [E] — Talk to Villager"
        };
        UiThemeHelper.ApplyButtonTheme(_npcPromptButton, isPrimary: true, fontSize: 15);
        _npcPromptButton.Pressed += () =>
        {
            if (_nearbyVictoryExit)
            {
                VictoryExitInteractPressed?.Invoke();
            }
            else if (_nearbyNpc is not null)
            {
                NpcInteractPressed?.Invoke(_nearbyNpc);
            }
            else if (_nearbyElderPortal)
            {
                ElderPortalInteractPressed?.Invoke();
            }
            else if (_nearbyCache is not null && IsInstanceValid(_nearbyCache))
            {
                _nearbyCache.TryOpen();
            }
            else if (_nearbyShrine is not null &&
                     IsInstanceValid(_nearbyShrine) &&
                     PlayerController3D.Instance is { } shrinePlayer)
            {
                _nearbyShrine.TryInvoke(shrinePlayer);
            }
            else if (_nearbyCairn is not null &&
                     IsInstanceValid(_nearbyCairn) &&
                     PlayerController3D.Instance is { } cairnPlayer)
            {
                _nearbyCairn.TryTriggerAmbush(cairnPlayer);
            }
            else if (_nearbySignpost is not null)
            {
                SignpostInteractPressed?.Invoke(_nearbySignpost);
            }
            else if (_nearbyVornaThrone &&
                     PlayerController3D.Instance is { } thronePlayer &&
                     LaplandWorldBuilder.Instance is { } throneWorld)
            {
                thronePlayer.ToggleSitOnVornaThrone(
                    throneWorld.VornaThroneSeatWorldPosition,
                    throneWorld.VornaThroneStandWorldPosition);
            }
        };
        _npcPromptPanel.AddChild(_npcPromptButton);

        _forgePromptPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop
        };
        _forgePromptPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 2, 4, 14, 6));
        promptRow.AddChild(_forgePromptPanel);

        _forgePromptButton = new Button
        {
            Text = "Press [F] — Open Rovakylä Blacksmith Forge"
        };
        UiThemeHelper.ApplyButtonTheme(_forgePromptButton, isPrimary: true, fontSize: 15);
        _forgePromptButton.Pressed += () => ForgeButtonPressed?.Invoke();
        _forgePromptPanel.AddChild(_forgePromptButton);

        _stashPromptPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop
        };
        _stashPromptPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 2, 4, 14, 6));
        promptRow.AddChild(_stashPromptPanel);

        _stashPromptButton = new Button
        {
            Text = "❖ Press [E] / [B] — Open Class Storage Strongbox"
        };
        UiThemeHelper.ApplyButtonTheme(_stashPromptButton, isPrimary: true, fontSize: 15);
        _stashPromptButton.Pressed += () => StashButtonPressed?.Invoke();
        _stashPromptPanel.AddChild(_stashPromptButton);

        _portalPromptPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop
        };
        _portalPromptPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.CraftedCyan, 2, 4, 14, 6));
        promptRow.AddChild(_portalPromptPanel);

        _portalPromptButton = new Button
        {
            Text = "❖ Press [E] / [V] — Open Waystone Portal Map"
        };
        UiThemeHelper.ApplyButtonTheme(_portalPromptButton, isPrimary: true, fontSize: 15);
        _portalPromptButton.Pressed += () => PortalButtonPressed?.Invoke();
        _portalPromptPanel.AddChild(_portalPromptButton);

        _shrineBuffPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _shrineBuffPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 1, 4, 12, 6));
        promptRow.AddChild(_shrineBuffPanel);

        _shrineBuffLabel = UiThemeHelper.CreateStyledLabel("", UiThemeHelper.PaleGoldText, 13);
        _shrineBuffLabel.MouseFilter = MouseFilterEnum.Ignore;
        _shrineBuffPanel.AddChild(_shrineBuffLabel);
    }

    private void BuildToastFeed()
    {
        var toastAnchor = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        toastAnchor.SetAnchorsPreset(LayoutPreset.TopWide);
        toastAnchor.OffsetTop = 114f;
        toastAnchor.OffsetBottom = 300f;
        AddChild(toastAnchor);

        _toastContainer = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(540f, 0f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _toastContainer.AddThemeConstantOverride("separation", 6);
        toastAnchor.AddChild(_toastContainer);
    }

    private void SubscribeEvents()
    {
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted += RefreshAll;
            session.StatsOrVitalsChanged += RefreshVitalsFast;
            session.InventoryOrEquipmentChanged += RefreshAll;
            session.SkillTreeChanged += RefreshAll;
            session.NotificationPosted += OnNotificationPosted;
        }

        QuestService.QuestsUpdated += RefreshAll;

        if (InputDeviceManager.Instance is { } input)
        {
            input.DeviceChanged += OnDeviceChanged;
            input.BindingsChanged += OnBindingsChanged;
        }
    }

    private void UnsubscribeEvents()
    {
        QuestService.QuestsUpdated -= RefreshAll;

        if (GameSession.Instance is { } session)
        {
            session.SessionStarted -= RefreshAll;
            session.StatsOrVitalsChanged -= RefreshVitalsFast;
            session.InventoryOrEquipmentChanged -= RefreshAll;
            session.SkillTreeChanged -= RefreshAll;
            session.NotificationPosted -= OnNotificationPosted;
        }

        if (InputDeviceManager.Instance is { } input)
        {
            input.DeviceChanged -= OnDeviceChanged;
            input.BindingsChanged -= OnBindingsChanged;
        }
    }

    private void OnBindingsChanged()
    {
        RefreshDeviceGlyphs();
        RefreshAll();
    }

    private void OnDeviceChanged(InputDeviceType _)
    {
        RefreshDeviceGlyphs();
        RefreshAll();
    }

    private void RefreshDeviceGlyphs()
    {
        InputDeviceManager? input = InputDeviceManager.Instance;
        foreach (SkillSlotWidget slot in _skillSlots)
        {
            slot.GlyphLabel.Text = input?.GetPromptGlyph(slot.ActionName) ?? $"[{slot.ActionName}]";
        }

        if (GameSession.Instance?.ActiveCharacter is { } character)
        {
            RefreshShortcutLabels(character);
        if (_lastSkillBarLevel != character.Level || _lastSkillBarUnspent != character.UnspentSkillPoints)
        {
            RefreshSkillBarState(character);
        }
        }
    }

    private void RefreshShortcutLabels(CharacterSaveData character)
    {
        if (_skillsAlertButton is null)
        {
            return;
        }

        string skillGlyph = InputDeviceManager.Instance?.GetPromptGlyph("toggle_skills") ?? "[K]";
        bool hasPoints = character.UnspentSkillPoints > 0;
        _skillsAlertButton.Visible = hasPoints;
        if (hasPoints)
        {
            _skillsAlertButton.Text = $"+{character.UnspentSkillPoints} Skill Pt {skillGlyph}";
        }
    }

    private void UpdateFpsCounter(float dt)
    {
        if (_fpsLabel is null || !_fpsVisible)
        {
            return;
        }

        _fpsSampleAccum += dt;
        _framesInBucket++;
        if (_fpsSampleAccum < 0.10f)
        {
            return;
        }

        float bucketFps = _framesInBucket / MathF.Max(0.001f, _fpsSampleAccum);
        _fpsSampleAccum = 0f;
        _framesInBucket = 0;

        _fpsSparkline.PushSample(bucketFps);
        float frameMs = bucketFps > 0.5f ? (1000.0f / bucketFps) : 0.0f;
        _fpsLabel.Text = $"{bucketFps:0} FPS • {frameMs:0.0} ms  (Avg {_fpsSparkline.AverageFps:0} • Min {_fpsSparkline.MinFps:0})";

        Color fpsColor = bucketFps >= 60.0f
            ? UiThemeHelper.SuccessGreen
            : bucketFps >= 45.0f
                ? UiThemeHelper.GoldAccent
                : UiThemeHelper.DangerRed;
        _fpsLabel.AddThemeColorOverride("font_color", fpsColor);
    }

    private void RefreshSkillBarState(CharacterSaveData character)
    {
        _lastSkillBarLevel = character.Level;
        _lastSkillBarUnspent = character.UnspentSkillPoints;

        foreach (SkillSlotWidget slot in _skillSlots)
        {
            SkillNodeDefinition? node = SkillTreeCatalog.GetNodeForActionSlot(character.ClassType, slot.ActionName);
            string displayName = node?.DisplayName ?? GetFallbackSkillName(character.ClassType, slot.ActionName);
            int rank = SkillTreeCatalog.GetAllocatedActionSkillRank(character, slot.ActionName);
            int maxRank = node?.MaxRank ?? 5;
            bool isCore = string.Equals(slot.ActionName, "skill_core", StringComparison.Ordinal);

            if (rank > 0)
            {
                slot.NameLabel.Text = $"{displayName}\nRk {rank}/{maxRank}";
                slot.NameLabel.AddThemeColorOverride("font_color", UiThemeHelper.ParchmentText);
                slot.GlyphLabel.AddThemeColorOverride("font_color", UiThemeHelper.GoldAccent);
                slot.Frame.TooltipText = $"{displayName} (Rank {rank}/{maxRank})";
                slot.Frame.AddThemeStyleboxOverride(
                    "panel",
                    UiThemeHelper.CreatePanelStyle(
                        UiThemeHelper.CardBg,
                        isCore ? UiThemeHelper.GoldAccent : UiThemeHelper.BronzeBorder,
                        isCore ? 2 : 1,
                        4,
                        5,
                        5));
            }
            else
            {
                // Unallocated (0 points in Skill Tree): show an unmistakably EMPTY slot — never show unlearned skill names as equipped!
                int reqLv = node?.RequiredCharacterLevel ?? 2;
                bool canUnlockNow = node is not null && SkillTreeCatalog.CanAllocateNode(character, node.NodeId, out _);
                slot.NameLabel.Text = canUnlockNow
                    ? "Empty Slot\n[K] +Learn"
                    : "Empty\n—";
                slot.NameLabel.AddThemeColorOverride(
                    "font_color",
                    canUnlockNow ? new Color(0.62f, 0.78f, 0.84f) : new Color(0.36f, 0.36f, 0.38f));
                slot.GlyphLabel.AddThemeColorOverride(
                    "font_color",
                    new Color(0.40f, 0.40f, 0.42f));
                slot.Frame.TooltipText = canUnlockNow
                    ? $"Empty Skill Slot — You have unspent points! Press [K] to unlock {displayName}."
                    : $"Empty Skill Slot — Unlock {displayName} in [K] Skill Tree (Requires Lv {reqLv}).";
                slot.Frame.AddThemeStyleboxOverride(
                    "panel",
                    UiThemeHelper.CreatePanelStyle(
                        new Color(0.035f, 0.038f, 0.048f, 0.88f),
                        canUnlockNow ? new Color(0.30f, 0.48f, 0.56f, 0.85f) : new Color(0.18f, 0.18f, 0.21f, 0.85f),
                        1,
                        4,
                        5,
                        5));
            }
        }
    }

    private void RefreshSkillNames(CharacterClassType classType)
    {
        var slotNames = new Dictionary<string, string>(StringComparer.Ordinal);
        IReadOnlyList<SkillNodeDefinition> nodes = SkillTreeCatalog.GetNodesForClass(classType);
        foreach (SkillNodeDefinition node in nodes)
        {
            if (!string.IsNullOrWhiteSpace(node.ActionSlotBinding) && !slotNames.ContainsKey(node.ActionSlotBinding))
            {
                slotNames[node.ActionSlotBinding] = node.DisplayName;
            }
        }

        foreach (SkillSlotWidget slot in _skillSlots)
        {
            if (slotNames.TryGetValue(slot.ActionName, out string? catalogName))
            {
                slot.NameLabel.Text = catalogName;
            }
            else
            {
                slot.NameLabel.Text = GetFallbackSkillName(classType, slot.ActionName);
            }
        }
    }

    private static string GetFallbackSkillName(CharacterClassType classType, string actionName)
    {
        if (classType == CharacterClassType.Warrior)
        {
            return actionName switch
            {
                "skill_primary" => "Iron Bash",
                "skill_core" => "Hammer of Ancients",
                "skill_1" => "Rallying Warcry",
                "skill_2" => "Granite Skin",
                "skill_3" => "Fell Leap",
                "skill_4" => "Wrath of Kaleva",
                _ => actionName
            };
        }

        return actionName switch
        {
            "skill_primary" => "Spark Bolt",
            "skill_core" => "Chain Lightning",
            "skill_1" => "Frost-Mist Teleport",
            "skill_2" => "Permafrost Barrier",
            "skill_3" => "Blizzard",
            "skill_4" => "Tempest of Ukko",
            _ => actionName
        };
    }

    private void BuildScreenWaypointChip()
    {
        _waypointHudChip = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _waypointHudChip.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.05f, 0.045f, 0.02f, 0.88f), UiThemeHelper.GoldAccent, 1, 5, 10, 4));
        AddChild(_waypointHudChip);

        _waypointHudLabel = UiThemeHelper.CreateStyledLabel("◆ 0m", UiThemeHelper.GoldAccent, 13);
        _waypointHudLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _waypointHudLabel.MouseFilter = MouseFilterEnum.Ignore;
        _waypointHudChip.AddChild(_waypointHudLabel);
    }

    private void UpdateScreenWaypointChip()
    {
        if (_waypointHudChip is null)
        {
            return;
        }

        if (WorldMapService.CustomWaypointXZ is not { } wp ||
            PlayerController3D.Instance is not { } player ||
            GetViewport()?.GetCamera3D() is not { } cam)
        {
            _waypointHudChip.Visible = false;
            return;
        }

        float wy = LaplandWorldBuilder.Instance?.SampleLaplandHeight(wp.X, wp.Y) ?? player.GlobalPosition.Y;
        Vector3 worldTarget = new(wp.X, wy + 2.8f, wp.Y);
        int distMeters = Mathf.RoundToInt(new Vector2(player.GlobalPosition.X - wp.X, player.GlobalPosition.Z - wp.Y).Length());

        Vector2 vpSize = GetViewportRect().Size;
        if (vpSize.X <= 10f || vpSize.Y <= 10f)
        {
            _waypointHudChip.Visible = false;
            return;
        }

        bool isBehind = cam.IsPositionBehind(worldTarget);
        Vector2 screenPos = cam.UnprojectPosition(worldTarget);
        if (isBehind)
        {
            Vector2 center = vpSize * 0.5f;
            Vector2 dir = (center - screenPos).Normalized();
            if (dir.LengthSquared() < 0.001f) dir = Vector2.Down;
            screenPos = center + dir * MathF.Max(vpSize.X, vpSize.Y);
        }

        float marginX = 110f;
        float marginTop = 105f;
        float marginBottom = 205f;
        bool clamped = screenPos.X < marginX || screenPos.X > vpSize.X - marginX ||
                       screenPos.Y < marginTop || screenPos.Y > vpSize.Y - marginBottom;

        Vector2 clampedPos = new(
            Mathf.Clamp(screenPos.X, marginX, vpSize.X - marginX),
            Mathf.Clamp(screenPos.Y, marginTop, vpSize.Y - marginBottom));

        string arrow = "";
        if (clamped)
        {
            arrow = clampedPos.X <= marginX + 1f ? "◀ "
                  : clampedPos.X >= vpSize.X - marginX - 1f ? " ▶"
                  : clampedPos.Y <= marginTop + 1f ? "▲ "
                  : "▼ ";
        }

        _waypointHudLabel.Text = arrow.EndsWith('▶')
            ? $"◆ {distMeters}m{arrow}"
            : $"{arrow}◆ {distMeters}m";
        _waypointHudChip.Visible = true;
        Vector2 chipSize = _waypointHudChip.Size.X > 1f ? _waypointHudChip.Size : new Vector2(88f, 28f);
        _waypointHudChip.Position = clampedPos - (chipSize * 0.5f);
    }

    private void UpdateZoneAndCompass()
    {
        if (_zoneLocationLabel is null)
        {
            return;
        }

        PlayerController3D? player = PlayerController3D.Instance;
        if (player is null)
        {
            return;
        }

        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;
        Vector3 pos = player.GlobalPosition;
        if (ChallengeDungeonService.IsPlayerInsideDungeon && ChallengeDungeonService.ActivePlan is { } riftPlan)
        {
            string bossStatus = ChallengeDungeonService.ActiveArena?.IsBossAlive == true ? "Boss Alive" : "★ Boss Slain";
            _zoneLocationLabel.Text = $"❖ {riftPlan.DungeonTitle}  •  No Portals • 1 Life  |  {bossStatus}";
            return;
        }

        string subZone = world?.GetSubZoneLabelAt(pos) ?? "Lapland Frontier";
        Vector3 town = world?.TownSpawnPoint ?? new Vector3(0f, 0f, 2f);
        Vector3 gate = world?.GateWorldPosition ?? new Vector3(0f, 0f, -725f);
        float campDist = new Vector2(pos.X - town.X, pos.Z - town.Z).Length();
        float gateDist = new Vector2(pos.X - gate.X, pos.Z - gate.Z).Length();

        string deathstoneSuffix = "";
        if (PlayerDeathstone3D.ActiveDeathstone is { } stone && IsInstanceValid(stone))
        {
            float stoneDist = new Vector2(pos.X - stone.GlobalPosition.X, pos.Z - stone.GlobalPosition.Z).Length();
            deathstoneSuffix = $"  |  ☠ Deathstone {Mathf.RoundToInt(stoneDist)}m";
        }

        string pinSuffix = "";
        if (WorldMapService.CustomWaypointXZ is { } wp)
        {
            float pinDist = new Vector2(pos.X - wp.X, pos.Z - wp.Y).Length();
            pinSuffix = $"  |  ◆ Pin {Mathf.RoundToInt(pinDist)}m";
        }

        string skyBadge = world is not null ? $"  •  {world.GetCurrentSkyMoodLabel()}" : "";
        _zoneLocationLabel.Text = $"{subZone}{skyBadge}  •  Camp {Mathf.RoundToInt(campDist)}m  |  Gate {Mathf.RoundToInt(gateDist)}m{pinSuffix}{deathstoneSuffix}";
    }

    private void UpdatePauseBanner()
    {
        bool paused = GameUiRoot.Instance?.IsWorldPaused == true;
        if (_pauseBannerPanel is not null)
        {
            _pauseBannerPanel.Visible = paused;
        }

        if (_survivalBannerPanel is not null)
        {
            var rift = ChallengeDungeonService.GetLiveHudState();
            var hud = CursedCairnEvent3D.ActiveHudState;
            var siege = OccupiedStronghold3D.ActiveSiegeHudState;
            _survivalBannerPanel.Visible = rift.IsActive || hud.IsVisible || siege.IsVisible;

            if (rift.IsActive)
            {
                bool bossShown = _bossPanel is not null && _bossPanel.Visible;
                _survivalCenterContainer.OffsetTop = bossShown ? 98f : 18f;
                _survivalCenterContainer.OffsetBottom = bossShown ? 214f : 134f;

                _survivalBannerPanel.AddThemeStyleboxOverride(
                    "panel",
                    rift.ExitPortalReady ? _survivalPanelGoldStyle : _survivalPanelCrimsonStyle);
                _survivalTimerBar.AddThemeStyleboxOverride(
                    "fill",
                    rift.ExitPortalReady ? _survivalBarGoldFill : _survivalBarCrimsonFill);

                for (int i = 0; i < _survivalWavePipFrames.Count; i++)
                {
                    _survivalWavePipFrames[i].Visible = false;
                }

                _survivalTitleLabel.Text = rift.ExitPortalReady
                    ? $"★ {rift.Title.ToUpperInvariant()} — BOSS SLAIN!"
                    : $"❖ CHALLENGE RIFT: {rift.Title.ToUpperInvariant()}";
                _survivalTitleLabel.AddThemeColorOverride(
                    "font_color",
                    rift.ExitPortalReady ? UiThemeHelper.GoldAccent : new Color(1.0f, 0.72f, 0.42f));

                int elapsed = Mathf.FloorToInt(rift.ElapsedSeconds);
                _survivalTimerLabel.Text = $"TIME {elapsed / 60}:{elapsed % 60:00}";
                _survivalTimerLabel.AddThemeColorOverride(
                    "font_color",
                    rift.ExitPortalReady ? UiThemeHelper.GoldAccent : UiThemeHelper.PaleGoldText);

                _survivalTimerBar.MaxValue = Math.Max(1, rift.TotalMobs + 1);
                _survivalTimerBar.Value = Math.Min(rift.TotalMobs + 1, rift.MobsSlain + (rift.BossSlain ? 1 : 0));

                string bossTag = rift.BossSlain
                    ? $"✓ {rift.BossName} [SLAIN]"
                    : $"★ {rift.BossName} [ALIVE]";
                _survivalCurrentWaveLabel.Text = $"Foes Slain: {rift.MobsSlain}/{rift.TotalMobs}   •   Yellow Boss: {bossTag}";
                _survivalNextWaveLabel.Text = rift.ExitPortalReady
                    ? "★ Claim the Golden Hoard & press [E] at the Golden Return Portal!"
                    : "☠ No Waystone Portals Inside  •  1 Life Only (Death returns to town & seals rift!)";
                _survivalNextWaveLabel.AddThemeColorOverride(
                    "font_color",
                    rift.ExitPortalReady ? UiThemeHelper.GoldAccent : new Color(0.96f, 0.72f, 0.48f));
            }
            else if (hud.IsVisible)
            {
                bool bossShown = _bossPanel is not null && _bossPanel.Visible;
                _survivalCenterContainer.OffsetTop = bossShown ? 98f : 18f;
                _survivalCenterContainer.OffsetBottom = bossShown ? 214f : 134f;

                _survivalBannerPanel.AddThemeStyleboxOverride(
                    "panel",
                    hud.MasteryReached ? _survivalPanelGoldStyle : _survivalPanelCrimsonStyle);
                _survivalTimerBar.AddThemeStyleboxOverride(
                    "fill",
                    hud.MasteryReached ? _survivalBarGoldFill : _survivalBarCrimsonFill);

                int secsLeft = Mathf.CeilToInt(hud.RemainingSeconds);
                string clock = hud.IsPostTrialResult
                    ? (hud.MasteryReached ? "★ CHEST READY" : "0:00 ENDED")
                    : $"TIME {secsLeft / 60}:{secsLeft % 60:00}";

                _survivalTitleLabel.Text = hud.MasteryReached
                    ? $"★ {hud.TowerTitle.ToUpperInvariant()} — MASTERY UNLOCKED!"
                    : $"☠ {hud.TowerTitle.ToUpperInvariant()}";
                _survivalTitleLabel.AddThemeColorOverride(
                    "font_color",
                    hud.MasteryReached ? UiThemeHelper.GoldAccent : new Color(1.0f, 0.56f, 0.44f));

                _survivalTimerLabel.Text = clock;
                _survivalTimerLabel.AddThemeColorOverride(
                    "font_color",
                    hud.MasteryReached
                        ? UiThemeHelper.GoldAccent
                        : (secsLeft <= 12 ? UiThemeHelper.CrimsonHealthBright : UiThemeHelper.PaleGoldText));

                _survivalTimerBar.MaxValue = MathF.Max(1f, hud.TotalSeconds);
                _survivalTimerBar.Value = Mathf.Clamp(hud.RemainingSeconds, 0f, hud.TotalSeconds);

                for (int i = 0; i < _survivalWavePipFrames.Count; i++)
                {
                    _survivalWavePipFrames[i].Visible = true;
                    int waveNum = i + 1;
                    bool isChestWave = waveNum == CursedCairnEvent3D.RequiredWavesForChest;
                    bool cleared = hud.WavesCleared >= waveNum;
                    bool active = !hud.IsPostTrialResult && hud.CurrentWave == waveNum;

                    if (isChestWave && cleared)
                    {
                        _survivalWavePipFrames[i].AddThemeStyleboxOverride("panel", _pipChestUnlockedStyle);
                        _survivalWavePipLabels[i].Text = "★ 6 CHEST ✓";
                        _survivalWavePipLabels[i].AddThemeColorOverride("font_color", UiThemeHelper.GoldAccent);
                    }
                    else if (cleared)
                    {
                        _survivalWavePipFrames[i].AddThemeStyleboxOverride("panel", _pipClearedStyle);
                        _survivalWavePipLabels[i].Text = $"✓ W{waveNum}";
                        _survivalWavePipLabels[i].AddThemeColorOverride("font_color", UiThemeHelper.SuccessGreen);
                    }
                    else if (active)
                    {
                        _survivalWavePipFrames[i].AddThemeStyleboxOverride("panel", _pipActiveStyle);
                        _survivalWavePipLabels[i].Text = isChestWave ? "▶ ★ 6 CHEST" : $"▶ W{waveNum}";
                        _survivalWavePipLabels[i].AddThemeColorOverride("font_color", new Color(1.0f, 0.72f, 0.36f));
                    }
                    else
                    {
                        _survivalWavePipFrames[i].AddThemeStyleboxOverride("panel", isChestWave ? _pipChestGoalStyle : _pipPendingStyle);
                        _survivalWavePipLabels[i].Text = isChestWave ? "★ 6 CHEST" : $"W{waveNum}";
                        _survivalWavePipLabels[i].AddThemeColorOverride(
                            "font_color",
                            isChestWave ? UiThemeHelper.PaleGoldText : UiThemeHelper.MutedText);
                    }
                }

                _survivalCurrentWaveLabel.Text = hud.CurrentWaveSummary;
                _survivalNextWaveLabel.Text = hud.NextWavePreview;
                _survivalNextWaveLabel.AddThemeColorOverride(
                    "font_color",
                    hud.IsPostTrialResult
                        ? (hud.MasteryReached ? UiThemeHelper.GoldAccent : new Color(1.0f, 0.62f, 0.48f))
                        : (hud.CurrentWave + 1 == CursedCairnEvent3D.RequiredWavesForChest
                            ? UiThemeHelper.GoldAccent
                            : new Color(0.46f, 0.92f, 1.0f)));
            }
            else if (siege.IsVisible)
            {
                bool bossShown = _bossPanel is not null && _bossPanel.Visible;
                _survivalCenterContainer.OffsetTop = bossShown ? 98f : 18f;
                _survivalCenterContainer.OffsetBottom = bossShown ? 214f : 134f;

                _survivalBannerPanel.AddThemeStyleboxOverride(
                    "panel",
                    siege.IsCelebrationBanner ? _survivalPanelGoldStyle : _survivalPanelCrimsonStyle);
                _survivalTimerBar.AddThemeStyleboxOverride(
                    "fill",
                    siege.IsCelebrationBanner ? _survivalBarGoldFill : _survivalBarCrimsonFill);

                for (int i = 0; i < _survivalWavePipFrames.Count; i++)
                {
                    _survivalWavePipFrames[i].Visible = false;
                }

                _survivalTitleLabel.Text = siege.IsCelebrationBanner
                    ? $"★ {siege.CampTitle.ToUpperInvariant()} — SETTLEMENT LIBERATED!"
                    : $"⚔ OCCUPIED CAMP: {siege.CampTitle.ToUpperInvariant()} (Lv {siege.AreaLevel})";
                _survivalTitleLabel.AddThemeColorOverride(
                    "font_color",
                    siege.IsCelebrationBanner ? UiThemeHelper.GoldAccent : new Color(1.0f, 0.60f, 0.42f));

                int leftCount = Math.Max(0, siege.TotalCount - siege.ClearedCount);
                _survivalTimerLabel.Text = siege.IsCelebrationBanner
                    ? "★ FREED!"
                    : $"{leftCount} / {siege.TotalCount} LEFT";
                _survivalTimerLabel.AddThemeColorOverride(
                    "font_color",
                    siege.IsCelebrationBanner ? UiThemeHelper.GoldAccent : UiThemeHelper.PaleGoldText);

                _survivalTimerBar.MaxValue = Math.Max(1, siege.TotalCount);
                _survivalTimerBar.Value = Mathf.Clamp(siege.ClearedCount, 0, siege.TotalCount);

                string bossState = siege.BossAlive
                    ? $"★ Camp Boss: {siege.BossName} [ALIVE]"
                    : $"✓ Camp Boss Defeated ({siege.BossName})";
                _survivalCurrentWaveLabel.Text = siege.IsCelebrationBanner
                    ? $"Cleared {siege.TotalCount}/{siege.TotalCount} Raiders & Camp Boss!"
                    : $"Raiders Remaining: {siege.RemainingRaiders}   •   {bossState}";
                _survivalNextWaveLabel.Text = siege.StatusSubtitle;
                _survivalNextWaveLabel.AddThemeColorOverride(
                    "font_color",
                    siege.IsCelebrationBanner ? UiThemeHelper.GoldAccent : new Color(0.46f, 0.92f, 1.0f));
            }
        }
    }

    private void UpdateBossBar()
    {
        GameSession? session = GameSession.Instance;
        if (session is null || string.IsNullOrWhiteSpace(session.CurrentBossName))
        {
            _bossPanel.Visible = false;
            return;
        }

        _bossPanel.Visible = true;
        _bossNameLabel.Text = session.CurrentBossName;
        float ratio = Mathf.Clamp(session.CurrentBossHealthRatio, 0.0f, 1.0f);
        _bossHealthBar.Value = ratio;
        _bossPercentLabel.Text = $"{Mathf.RoundToInt(ratio * 100.0f)}%";
    }

    private void UpdateSkillCooldowns()
    {
        PlayerController3D? player = PlayerController3D.Instance;
        foreach (SkillSlotWidget slot in _skillSlots)
        {
            float remaining = player?.GetCooldownRemaining(slot.ActionName) ?? 0.0f;
            float duration = player?.GetCooldownDuration(slot.ActionName) ?? 0.0f;

            if (remaining > 0.05f)
            {
                float ratio = duration > 0.01f ? Mathf.Clamp(remaining / duration, 0.0f, 1.0f) : 1.0f;
                float slotHeight = slot.Frame.Size.Y > 0.0f ? slot.Frame.Size.Y - 10.0f : 74.0f;
                slot.CooldownFill.Visible = true;
                slot.CooldownFill.OffsetTop = -slotHeight * ratio;
                slot.CooldownLabel.Visible = true;
                slot.CooldownLabel.Text = remaining >= 10.0f
                    ? $"{Mathf.CeilToInt(remaining)}s"
                    : $"{remaining:0.0}s";
            }
            else
            {
                slot.CooldownFill.Visible = false;
                slot.CooldownLabel.Visible = false;
            }
        }
    }

    private bool? _lastMountUnlocked;
    private bool? _lastIsMounted;
    private string _lastMountGlyph = string.Empty;
    private int _lastMountLockoutSec = -1;

    private void UpdateMountButtonState()
    {
        if (_mountButton is null)
        {
            return;
        }

        bool unlocked = GameSession.Instance?.ActiveCharacter?.ReindeerUnlocked == true;
        bool mounted = PlayerController3D.Instance?.IsMounted == true;
        string glyph = InputDeviceManager.Instance?.GetPromptGlyph("toggle_mount") ?? "[Z]";
        int lockoutSec = Mathf.CeilToInt(PlayerController3D.Instance?.MountLockoutRemainingSeconds ?? 0f);

        if (_lastMountUnlocked == unlocked
            && _lastIsMounted == mounted
            && _lastMountGlyph == glyph
            && _lastMountLockoutSec == lockoutSec)
        {
            return;
        }

        _lastMountUnlocked = unlocked;
        _lastIsMounted = mounted;
        _lastMountGlyph = glyph;
        _lastMountLockoutSec = lockoutSec;

        if (!unlocked)
        {
            _mountButton.Text = $"[Locked] {glyph} Reindeer";
            _mountButton.TooltipText = "Speak to Ukko Joulupukki in Rovakylä Village to earn Valkko the Lapland Reindeer!";
            UiThemeHelper.ApplyButtonTheme(_mountButton, isPrimary: false, fontSize: 12);
            _mountButton.Modulate = new Color(0.75f, 0.75f, 0.78f, 0.92f);
        }
        else if (mounted)
        {
            _mountButton.Text = $"▶ {glyph} Dismount";
            _mountButton.TooltipText = "Riding Valkko (+72% Speed, hold [Shift] to Gallop!). Press [Z] or use any skill to dismount.";
            UiThemeHelper.ApplyButtonTheme(_mountButton, isPrimary: true, fontSize: 12);
            _mountButton.Modulate = Colors.White;
        }
        else if (lockoutSec > 0)
        {
            _mountButton.Text = $"⏳ {glyph} {lockoutSec}s";
            _mountButton.TooltipText = $"Knocked off Valkko! You can remount in {lockoutSec}s.";
            UiThemeHelper.ApplyButtonTheme(_mountButton, isPrimary: false, fontSize: 12);
            _mountButton.Modulate = new Color(0.96f, 0.56f, 0.34f, 0.92f);
        }
        else
        {
            _mountButton.Text = $"▶ {glyph} Ride";
            _mountButton.TooltipText = "Summon Valkko the Lapland Reindeer (+72% Speed, hold [Shift] to Gallop!).";
            UiThemeHelper.ApplyButtonTheme(_mountButton, isPrimary: false, fontSize: 12);
            _mountButton.Modulate = Colors.White;
        }
    }

    private void UpdateContextualForgePrompt()
    {
        PlayerController3D? player = PlayerController3D.Instance;
        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;

        bool nearForge = player is not null
            && world is not null
            && world.IsPlayerNearForge(player.GlobalPosition);
        _forgePromptPanel.Visible = nearForge;

        bool nearStash = player is not null
            && world is not null
            && world.IsPlayerNearTownStash(player.GlobalPosition);
        _stashPromptPanel.Visible = nearStash;

        bool nearPortal = player is not null
            && world is not null
            && world.IsPlayerNearTownPortal(player.GlobalPosition);
        _portalPromptPanel.Visible = nearPortal;

        if (player is { ActiveShrineRemainingSeconds: > 0f, ActiveShrineBlessing: not SeitaBlessingKind.None })
        {
            int secs = Mathf.CeilToInt(player.ActiveShrineRemainingSeconds);
            _shrineBuffLabel.Text = $"⛩ {SeitaShrine3D.GetBlessingShortSummary(player.ActiveShrineBlessing)}  [{secs / 60}:{secs % 60:00}]";
            _shrineBuffLabel.AddThemeColorOverride("font_color", SeitaShrine3D.GetBlessingAccentColor(player.ActiveShrineBlessing));
            _shrineBuffPanel.Visible = true;
        }
        else
        {
            _shrineBuffPanel.Visible = false;
        }

        QuestNpc3D? npcNode = player is not null && world is not null
            ? world.FindNearestNpc(player.GlobalPosition)
            : null;

        _nearbyElderPortal = false;
        _nearbyVictoryExit = false;
        _nearbyVornaThrone = false;

        if (player is not null &&
            world is not null &&
            world.IsPlayerNearVictoryExitPortal(player.GlobalPosition))
        {
            _nearbyVictoryExit = true;
            _nearbyNpc = null;
            _nearbyCache = null;
            _nearbyShrine = null;
            _nearbyCairn = null;
            _nearbySignpost = null;
            _npcPromptButton.Text = "★ Press [E] — Step Through Golden Return Portal → Rovakylä";
            _npcPromptPanel.Visible = true;
        }
        else if (npcNode is not null)
        {
            _nearbyNpc = npcNode.Definition;
            _nearbyCache = null;
            _nearbyShrine = null;
            _nearbyCairn = null;
            _nearbySignpost = null;
            NpcQuestMarkerKind marker = npcNode.CurrentMarkerState;
            string badge = marker == NpcQuestMarkerKind.ReadyToTurnIn
                ? " ★ Claim Quest Reward!"
                : marker == NpcQuestMarkerKind.AvailableQuest
                    ? " ! New Quest"
                    : "";
            _npcPromptButton.Text = string.Equals(npcNode.Definition.NpcId, "npc_elder_otso", StringComparison.Ordinal)
                ? $"❖ Press [E] — Elder {npcNode.Definition.DisplayName} (Challenge Rifts & Run Stats)"
                : $"Press [E] — Talk to {npcNode.Definition.DisplayName}{badge}";
            _npcPromptPanel.Visible = true;
        }
        else if (player is not null &&
                 world is not null &&
                 world.IsPlayerNearHealingWell(player.GlobalPosition))
        {
            _nearbyElderPortal = false;
            _nearbyNpc = null;
            _nearbyCache = null;
            _nearbyShrine = null;
            _nearbyCairn = null;
            _nearbySignpost = null;
            _npcPromptButton.Text = "✦ Press [E] — Drink from Rovakylä Healing Well (Refill 10/10 Potions & Life)";
            _npcPromptPanel.Visible = true;
        }
        else if (player is not null &&
                 world is not null &&
                 world.IsPlayerNearElderPortal(player.GlobalPosition))
        {
            _nearbyElderPortal = true;
            _nearbyNpc = null;
            _nearbyCache = null;
            _nearbyShrine = null;
            _nearbyCairn = null;
            _nearbySignpost = null;
            _npcPromptButton.Text = ChallengeDungeonService.IsPortalOpen
                ? $"❖ Press [E] — Enter Active Rift ({ChallengeDungeonService.ActivePlan?.DungeonTitle}) / Run Stats"
                : "❖ Press [E] — Elder Challenge Rift Portal (1,000g) & Run Stats";
            _npcPromptPanel.Visible = true;
        }
        else if (player is not null &&
                 world is not null &&
                 world.FindNearestClosedCache(player.GlobalPosition) is { } runicCache)
        {
            _nearbyNpc = null;
            _nearbyCache = runicCache;
            _nearbyShrine = null;
            _nearbyCairn = null;
            _nearbySignpost = null;
            _npcPromptButton.Text = $"◆ Press [E] — Open {runicCache.DisplayTitle}";
            _npcPromptPanel.Visible = true;
        }
        else if (player is not null &&
                 world is not null &&
                 world.FindNearestReadyShrine(player.GlobalPosition) is { } seitaShrine)
        {
            _nearbyNpc = null;
            _nearbyCache = null;
            _nearbyShrine = seitaShrine;
            _nearbyCairn = null;
            _nearbySignpost = null;
            _npcPromptButton.Text = $"⛩ Press [E] — Invoke {seitaShrine.DisplayTitle} (90s Blessing)";
            _npcPromptPanel.Visible = true;
        }
        else if (player is not null &&
                 world is not null &&
                 world.FindNearestReadyCairn(player.GlobalPosition) is { } cursedCairn)
        {
            _nearbyNpc = null;
            _nearbyCache = null;
            _nearbyShrine = null;
            _nearbyCairn = cursedCairn;
            _nearbySignpost = null;
            _npcPromptButton.Text = $"☠ Press [E] — Unseal {cursedCairn.DisplayTitle} (1:00 Survival • 6 Waves for Chest)";
            _npcPromptPanel.Visible = true;
        }
        else if (player is not null &&
                 world is not null &&
                 world.FindNearestTeleportSignpost(player.GlobalPosition) is { } signpost)
        {
            _nearbyNpc = null;
            _nearbyCache = null;
            _nearbyShrine = null;
            _nearbyCairn = null;
            _nearbySignpost = signpost;
            _npcPromptButton.Text = $"Press [E] — Open Waystone Map & Portal ({signpost.Title})";
            _npcPromptPanel.Visible = true;
        }
        else if (player is not null &&
                 world is not null &&
                 (player.IsSeatedOnThrone || world.IsPlayerNearVornaThrone(player.GlobalPosition)))
        {
            _nearbyNpc = null;
            _nearbyCache = null;
            _nearbyShrine = null;
            _nearbyCairn = null;
            _nearbySignpost = null;
            _nearbyVornaThrone = true;
            _npcPromptButton.Text = player.IsSeatedOnThrone
                ? "♛ Press [E] — Stand Up from Vorna's Throne"
                : "♛ Press [E] — Sit on Vorna's Antler Throne";
            _npcPromptPanel.Visible = true;
        }
        else
        {
            _nearbyNpc = null;
            _nearbyCache = null;
            _nearbyShrine = null;
            _nearbyCairn = null;
            _nearbySignpost = null;
            _npcPromptPanel.Visible = false;
        }
    }

    private void OnNotificationPosted(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || _toastContainer is null)
        {
            return;
        }

        // Cap visible toasts at 4
        while (_activeToasts.Count >= 4)
        {
            ToastEntry oldest = _activeToasts[0];
            _activeToasts.RemoveAt(0);
            oldest.Panel.QueueFree();
        }

        var panel = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 1, 4, 14, 7));

        Label label = UiThemeHelper.CreateStyledLabel(text, UiThemeHelper.PaleGoldText, 14, wrap: true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.MouseFilter = MouseFilterEnum.Ignore;
        panel.AddChild(label);

        _toastContainer.AddChild(panel);
        _activeToasts.Add(new ToastEntry
        {
            Panel = panel,
            Label = label,
            RemainingSeconds = 3.6f
        });
    }

    private void UpdateToasts(float dt)
    {
        for (int i = _activeToasts.Count - 1; i >= 0; i--)
        {
            ToastEntry entry = _activeToasts[i];
            entry.RemainingSeconds -= dt;
            if (entry.RemainingSeconds <= 0.0f)
            {
                entry.Panel.QueueFree();
                _activeToasts.RemoveAt(i);
                continue;
            }

            if (entry.RemainingSeconds < 0.8f)
            {
                float alpha = Mathf.Clamp(entry.RemainingSeconds / 0.8f, 0.0f, 1.0f);
                entry.Panel.Modulate = new Color(1.0f, 1.0f, 1.0f, alpha);
            }
        }
    }
}

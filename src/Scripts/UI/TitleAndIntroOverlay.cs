using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Core.Save;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Full-bleed animated Title Key-Art canvas drawing <c>title_keyart_beyond_the_wall.jpg</c>
/// with subtle Ken Burns breathing motion, drifting Lapland snow motes, rising watchfire embers,
/// and adaptive darkening when entering the Hero Hall stage.
/// </summary>
internal sealed partial class TitleKeyArtCanvas : Control
{
    private struct ParticleMote
    {
        public Vector2 Uv;
        public Vector2 VelUv;
        public float Size;
        public bool IsEmber;
        public float Phase;
    }

    private readonly ParticleMote[] _motes = new ParticleMote[56];
    private float _elapsed;

    public bool DimForHeroHall { get; set; }

    public override void _Ready()
    {
        var rng = new Random(7419);
        for (int i = 0; i < _motes.Length; i++)
        {
            bool ember = i < 18;
            _motes[i] = new ParticleMote
            {
                Uv = ember
                    ? new Vector2(0.72f + (float)rng.NextDouble() * 0.24f, 0.55f + (float)rng.NextDouble() * 0.42f)
                    : new Vector2((float)rng.NextDouble(), (float)rng.NextDouble()),
                VelUv = ember
                    ? new Vector2(-0.015f - (float)rng.NextDouble() * 0.025f, -0.055f - (float)rng.NextDouble() * 0.065f)
                    : new Vector2(0.018f + (float)rng.NextDouble() * 0.025f, 0.032f + (float)rng.NextDouble() * 0.045f),
                Size = ember ? (1.6f + (float)rng.NextDouble() * 2.1f) : (1.3f + (float)rng.NextDouble() * 2.2f),
                IsEmber = ember,
                Phase = (float)rng.NextDouble() * Mathf.Tau
            };
        }
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree())
        {
            return;
        }

        float dt = (float)delta;
        _elapsed += dt;
        for (int i = 0; i < _motes.Length; i++)
        {
            ParticleMote m = _motes[i];
            m.Uv += m.VelUv * dt;
            if (m.IsEmber)
            {
                if (m.Uv.Y < 0.28f || m.Uv.X < 0.45f)
                {
                    m.Uv = new Vector2(0.80f + ((i * 37 % 19) / 100f), 0.88f + ((i * 13 % 11) / 100f));
                }
            }
            else
            {
                if (m.Uv.X > 1.03f) m.Uv.X -= 1.06f;
                if (m.Uv.Y > 1.03f) m.Uv.Y -= 1.06f;
            }
            _motes[i] = m;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 sz = Size;
        if (sz.X <= 16f || sz.Y <= 16f)
        {
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, sz), new Color(0.02f, 0.025f, 0.038f, 1f), true);

        if (UiThemeHelper.LoadUiArtTexture(UiThemeHelper.TitleKeyArtPath) is { } tex)
        {
            Vector2 ts = tex.GetSize();
            if (ts.X > 1f && ts.Y > 1f)
            {
                float breath = 0.5f + 0.5f * MathF.Sin(_elapsed * 0.22f);
                float zoom = 1.015f + breath * 0.038f;
                float scale = MathF.Max(sz.X / ts.X, sz.Y / ts.Y) * zoom;
                Vector2 drawSize = ts * scale;
                Vector2 offset = (sz - drawSize) * 0.5f + new Vector2((breath - 0.5f) * 18f, -breath * 8f);
                DrawTextureRect(tex, new Rect2(offset, drawSize), false);
            }
        }

        // Left-side atmospheric gradient scrim on Splash stage so menu text gleams while heroes, fire & Routamuuri shine!
        if (!DimForHeroHall)
        {
            int bands = 22;
            float leftSpan = sz.X * 0.50f;
            for (int i = 0; i < bands; i++)
            {
                float t = 1f - (i / (float)bands);
                float alpha = t * t * 0.82f;
                float x = (i / (float)bands) * leftSpan;
                DrawRect(new Rect2(x, 0f, (leftSpan / bands) + 1.5f, sz.Y), new Color(0.015f, 0.02f, 0.035f, alpha), true);
            }
        }
        else
        {
            DrawRect(new Rect2(Vector2.Zero, sz), new Color(0.018f, 0.022f, 0.034f, 0.68f), true);
        }

        // Drifting Lapland snow & rising watchfire embers
        for (int i = 0; i < _motes.Length; i++)
        {
            ParticleMote m = _motes[i];
            Vector2 p = new(m.Uv.X * sz.X, m.Uv.Y * sz.Y);
            float twinkle = 0.55f + 0.45f * MathF.Sin(_elapsed * 3.1f + m.Phase);
            Color c = m.IsEmber
                ? new Color(1.0f, 0.58f, 0.16f, 0.72f * twinkle)
                : new Color(0.84f, 0.93f, 1.0f, 0.42f * twinkle);
            DrawCircle(p, m.Size, c);
        }
    }
}

/// <summary>
/// Cropped aspect-fill painted portrait banner with beveled metallic frame and bottom gradient vignette.
/// </summary>
internal sealed partial class FramedArtBannerControl : Control
{
    public string ArtResPath { get; set; } = UiThemeHelper.WarriorPortraitPath;
    public Color FrameColor { get; set; } = UiThemeHelper.BronzeBorder;
    public bool IsHighlighted { get; set; }
    public float BottomScrimFraction { get; set; } = 0.35f;

    public override void _Draw()
    {
        Vector2 sz = Size;
        if (sz.X <= 8f || sz.Y <= 8f)
        {
            return;
        }

        Rect2 rect = new(Vector2.Zero, sz);
        DrawRect(rect, new Color(0.04f, 0.045f, 0.06f, 1f), true);

        if (UiThemeHelper.LoadUiArtTexture(ArtResPath) is { } tex)
        {
            Vector2 ts = tex.GetSize();
            if (ts.X > 1f && ts.Y > 1f)
            {
                // Crop aspect-fill (bias slightly toward upper-center face/helm!)
                float targetAspect = sz.X / sz.Y;
                float srcAspect = ts.X / ts.Y;
                Rect2 srcRect;
                if (srcAspect > targetAspect)
                {
                    float cropW = ts.Y * targetAspect;
                    srcRect = new Rect2((ts.X - cropW) * 0.5f, 0f, cropW, ts.Y);
                }
                else
                {
                    float cropH = ts.X / targetAspect;
                    srcRect = new Rect2(0f, (ts.Y - cropH) * 0.20f, ts.X, cropH);
                }
                DrawTextureRectRegion(tex, rect.Grow(-2f), srcRect);
            }
        }

        if (BottomScrimFraction > 0.02f)
        {
            float bandH = sz.Y * BottomScrimFraction;
            int steps = 8;
            for (int i = 0; i < steps; i++)
            {
                float t = i / (float)steps;
                float y = sz.Y - bandH + t * bandH;
                DrawRect(new Rect2(2f, y, sz.X - 4f, (bandH / steps) + 1f), new Color(0.02f, 0.025f, 0.04f, t * 0.85f), true);
            }
        }

        Color border = IsHighlighted ? UiThemeHelper.GoldAccent : FrameColor;
        DrawRect(rect, border, false, IsHighlighted ? 2.2f : 1.4f);
        DrawRect(rect.Grow(-3f), new Color(border.R, border.G, border.B, 0.35f), false, 1.0f);
        DrawCircle(new Vector2(5f, 5f), 1.8f, UiThemeHelper.PaleGoldText);
        DrawCircle(new Vector2(sz.X - 5f, 5f), 1.8f, UiThemeHelper.PaleGoldText);
        DrawCircle(new Vector2(5f, sz.Y - 5f), 1.8f, UiThemeHelper.PaleGoldText);
        DrawCircle(new Vector2(sz.X - 5f, sz.Y - 5f), 1.8f, UiThemeHelper.PaleGoldText);
    }
}

/// <summary>
/// Full-screen Nordic Starting / Splash Screen &amp; Graphical Hero Hall presented on launch.
/// Stage 1 shows the animated painted Routamuuri Key-Art with 1-click Continue or Enter Hero Hall;
/// Stage 2 presents Saved Champions and New Hero Creation with painted Soturi &amp; Tietäjä portraits.
/// </summary>
public partial class TitleAndIntroOverlay : Control
{
    private const string DefaultWarriorName = "Väinö";
    private const string DefaultSorcererName = "Aino";

    private TitleKeyArtCanvas _keyArtCanvas = null!;
    private Control _splashStageRoot = null!;
    private Control _heroHallStageRoot = null!;

    // Stage 1: Starting Splash controls
    private ScrollContainer _splashHeroesScroll = null!;
    private VBoxContainer _splashSavedHeroesBox = null!;
    private Button _splashHeroHallButton = null!;

    // Stage 2: Graphical Hero Hall controls
    private VBoxContainer _characterListContainer = null!;
    private Label _emptyRosterLabel = null!;
    private Button _warriorCardButton = null!;
    private FramedArtBannerControl _warriorPortraitBanner = null!;
    private Button _sorcererCardButton = null!;
    private FramedArtBannerControl _sorcererPortraitBanner = null!;
    private LineEdit _nameEdit = null!;
    private Label _validationLabel = null!;
    private Button _enterFrontierButton = null!;

    private CharacterClassType _selectedClass = CharacterClassType.Warrior;
    private bool _hasUserEditedName;
    private Guid _pendingDeleteCharacterId = Guid.Empty;

    /// <summary>
    /// Opens directly to the Hall of Champions roster &amp; character creator stage (used by Return to Character Select).
    /// </summary>
    public void OpenHeroHallDirectly()
    {
        RefreshCharacters();
        SetStage(heroHall: true);
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        BuildLayout();
        SelectClass(CharacterClassType.Warrior, overwriteDefaultName: true);
        RefreshCharacters();
        SetStage(heroHall: false);

        VisibilityChanged += () =>
        {
            if (Visible)
            {
                SetStage(heroHall: false);
                RefreshCharacters();
            }
        };
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible)
        {
            return;
        }

        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } &&
            _heroHallStageRoot is not null &&
            _heroHallStageRoot.Visible)
        {
            SetStage(heroHall: false);
            GetViewport()?.SetInputAsHandled();
        }
    }

    private void SetStage(bool heroHall)
    {
        if (_splashStageRoot is null || _heroHallStageRoot is null || _keyArtCanvas is null)
        {
            return;
        }

        _splashStageRoot.Visible = !heroHall;
        _heroHallStageRoot.Visible = heroHall;
        _keyArtCanvas.DimForHeroHall = heroHall;
        _keyArtCanvas.QueueRedraw();
    }

    /// <summary>
    /// Reloads the saved character roster from <see cref="SaveManager.Instance"/>.
    /// </summary>
    public void RefreshCharacters()
    {
        RefreshCharactersInternal(Guid.Empty);
    }

    private void RefreshCharactersInternal(Guid pendingDeleteId)
    {
        if (_characterListContainer is null)
        {
            return;
        }

        foreach (Node child in _characterListContainer.GetChildren())
        {
            child.QueueFree();
        }

        _pendingDeleteCharacterId = pendingDeleteId;

        List<CharacterSaveData> characters = SaveManager.Instance?.ListCharacters() ?? new List<CharacterSaveData>();
        _emptyRosterLabel.Visible = characters.Count == 0;

        if (_splashSavedHeroesBox is not null && _splashHeroesScroll is not null)
        {
            foreach (Node child in _splashSavedHeroesBox.GetChildren())
            {
                child.QueueFree();
            }
            _splashHeroesScroll.Visible = characters.Count > 0;
            _splashHeroesScroll.CustomMinimumSize = new Vector2(0f, MathF.Min(172f, characters.Count * 56f));
        }

        for (int i = 0; i < characters.Count; i++)
        {
            CharacterSaveData c = characters[i];
            _characterListContainer.AddChild(CreateSavedCharacterRow(c));

            if (_splashSavedHeroesBox is not null)
            {
                string cls = c.ClassType == CharacterClassType.Warrior ? "Soturi Warrior" : "Tietäjä Sorcerer";
                string prefix = i == 0 ? "▶  CONTINUE" : "▶  PLAY";
                var heroBtn = new Button
                {
                    Text = $"{prefix}  —  {c.CharacterName}  (Lv {c.Level} {cls})",
                    CustomMinimumSize = new Vector2(0f, 48f),
                    SizeFlagsHorizontal = SizeFlags.ExpandFill
                };
                UiThemeHelper.ApplyButtonTheme(heroBtn, isPrimary: i == 0, fontSize: 15);
                CharacterSaveData captured = c;
                heroBtn.Pressed += () =>
                {
                    NordicAudioService.Play(NordicSfxKind.LevelUpHorn, 0.85f);
                    StartGameWithCharacter(captured);
                };
                _splashSavedHeroesBox.AddChild(heroBtn);
            }
        }

        if (_splashHeroHallButton is not null)
        {
            _splashHeroHallButton.Text = characters.Count > 0
                ? $"⚔  MANAGE CHAMPIONS & NEW HERO  ({characters.Count} Saved)"
                : "⚔  NEW GAME  —  FORGE CHAMPION";
        }
    }

    private void BuildLayout()
    {
        _keyArtCanvas = new TitleKeyArtCanvas
        {
            Name = "TitleKeyArtCanvas",
            MouseFilter = MouseFilterEnum.Stop
        };
        _keyArtCanvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_keyArtCanvas);

        BuildSplashStage();
        BuildHeroHallStage();
    }

    private void BuildSplashStage()
    {
        _splashStageRoot = new Control
        {
            Name = "SplashStageRoot",
            MouseFilter = MouseFilterEnum.Ignore
        };
        _splashStageRoot.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_splashStageRoot);

        // Left-aligned Ornate Nordic Title Crest & Main Menu Stack (leaving the Routamuuri Gate, Heroes & Campfire unobstructed!)
        var leftColumn = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        leftColumn.SetAnchorsPreset(LayoutPreset.LeftWide);
        leftColumn.OffsetLeft = 84f;
        leftColumn.OffsetRight = 610f;
        leftColumn.OffsetTop = 76f;
        leftColumn.OffsetBottom = -64f;
        leftColumn.Alignment = BoxContainer.AlignmentMode.Center;
        leftColumn.AddThemeConstantOverride("separation", 18);
        _splashStageRoot.AddChild(leftColumn);

        // Ornate Title Crest Card
        var crestCard = new PanelContainer();
        crestCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.045f, 0.050f, 0.068f, 0.90f), UiThemeHelper.GoldAccent, 2, 6, 26, 22));
        leftColumn.AddChild(crestCard);

        var crestVBox = new VBoxContainer();
        crestVBox.AddThemeConstantOverride("separation", 6);
        crestCard.AddChild(crestVBox);

        Label overline = UiThemeHelper.CreateStyledLabel("❖   MYTHIC FINNISH LAPLAND ACTION RPG   ❖", UiThemeHelper.BronzeBorder, 12);
        overline.HorizontalAlignment = HorizontalAlignment.Center;
        crestVBox.AddChild(overline);

        var mainTitle = new Label
        {
            Text = "BEYOND THE WALL",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        mainTitle.AddThemeColorOverride("font_color", UiThemeHelper.GoldAccent);
        mainTitle.AddThemeColorOverride("font_outline_color", new Color(0.02f, 0.02f, 0.03f, 0.98f));
        mainTitle.AddThemeConstantOverride("outline_size", 8);
        mainTitle.AddThemeFontSizeOverride("font_size", 46);
        crestVBox.AddChild(mainTitle);

        Label subTitle = UiThemeHelper.CreateStyledLabel(
            "ACT I  •  SOUTH OF THE ROUTAMUURI",
            UiThemeHelper.PaleGoldText,
            15);
        subTitle.HorizontalAlignment = HorizontalAlignment.Center;
        crestVBox.AddChild(subTitle);

        crestVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        Label tagline = UiThemeHelper.CreateStyledLabel(
            "Forty meters of black granite and blood-runes hold back the cursed North. Temper honest bog-iron in Rovakylä, ride Korvatunturi's white bull-reindeer, and prove your Sisu against Vorna at the Permafrost Gate.",
            UiThemeHelper.ParchmentText,
            13,
            wrap: true);
        tagline.HorizontalAlignment = HorizontalAlignment.Center;
        crestVBox.AddChild(tagline);

        // Graphical Main Menu Plate
        var menuPlate = new PanelContainer();
        menuPlate.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.055f, 0.060f, 0.080f, 0.93f), UiThemeHelper.BronzeBorder, 2, 6, 22, 20));
        leftColumn.AddChild(menuPlate);

        var menuVBox = new VBoxContainer();
        menuVBox.AddThemeConstantOverride("separation", 12);
        menuPlate.AddChild(menuVBox);

        _splashHeroesScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new Vector2(0f, 0f)
        };
        menuVBox.AddChild(_splashHeroesScroll);

        _splashSavedHeroesBox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _splashSavedHeroesBox.AddThemeConstantOverride("separation", 8);
        _splashHeroesScroll.AddChild(_splashSavedHeroesBox);

        _splashHeroHallButton = new Button
        {
            Text = "⚔  CHAMPIONS & NEW HERO",
            CustomMinimumSize = new Vector2(0f, 48f)
        };
        UiThemeHelper.ApplyButtonTheme(_splashHeroHallButton, isPrimary: true, fontSize: 16);
        _splashHeroHallButton.Pressed += () =>
        {
            NordicAudioService.Play(NordicSfxKind.ForgeAnvilClang, 0.65f);
            SetStage(heroHall: true);
        };
        menuVBox.AddChild(_splashHeroHallButton);

        var prologueBtn = new Button
        {
            Text = "📖  PROLOGUE — TALE OF THE ROUTAMUURI",
            CustomMinimumSize = new Vector2(0f, 44f)
        };
        UiThemeHelper.ApplyButtonTheme(prologueBtn, isPrimary: false, fontSize: 14);
        prologueBtn.Pressed += () => GameUiRoot.Instance?.OpenStoryScreen(NordicStoryCatalog.PrologueStoryId);
        menuVBox.AddChild(prologueBtn);

        menuVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.IronBorder, 1f));

        var quitBtn = new Button
        {
            Text = "✕  EXIT TO DESKTOP",
            CustomMinimumSize = new Vector2(0f, 40f)
        };
        UiThemeHelper.ApplyButtonTheme(quitBtn, isDanger: true, fontSize: 14);
        quitBtn.Pressed += () => GetTree().Quit(0);
        menuVBox.AddChild(quitBtn);

        // Bottom-right version & lore watermark
        var cornerBadge = UiThemeHelper.CreateStyledLabel(
            "Beyond the Wall  •  Act I: The Lapland Frontier  •  Vulkan Forward+",
            new Color(0.78f, 0.76f, 0.70f, 0.78f),
            12);
        cornerBadge.SetAnchorsPreset(LayoutPreset.BottomRight);
        cornerBadge.OffsetLeft = -480f;
        cornerBadge.OffsetRight = -28f;
        cornerBadge.OffsetTop = -38f;
        cornerBadge.OffsetBottom = -14f;
        cornerBadge.HorizontalAlignment = HorizontalAlignment.Right;
        _splashStageRoot.AddChild(cornerBadge);
    }

    private void BuildHeroHallStage()
    {
        _heroHallStageRoot = new MarginContainer
        {
            Name = "HeroHallStageRoot",
            Visible = false
        };
        _heroHallStageRoot.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _heroHallStageRoot.AddThemeConstantOverride("margin_left", 52);
        _heroHallStageRoot.AddThemeConstantOverride("margin_right", 52);
        _heroHallStageRoot.AddThemeConstantOverride("margin_top", 34);
        _heroHallStageRoot.AddThemeConstantOverride("margin_bottom", 34);
        AddChild(_heroHallStageRoot);

        var masterFrame = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        masterFrame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(new Color(0.050f, 0.054f, 0.070f, 0.94f), UiThemeHelper.GoldAccent, 2, 6, 24, 20));
        _heroHallStageRoot.AddChild(masterFrame);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 14);
        masterFrame.AddChild(rootVBox);

        // Top Bar with Back to Starting Screen button
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 14);
        rootVBox.AddChild(headerRow);

        var backBtn = new Button
        {
            Text = "← Starting Screen [Esc]",
            CustomMinimumSize = new Vector2(210f, 38f)
        };
        UiThemeHelper.ApplyButtonTheme(backBtn, fontSize: 14);
        backBtn.Pressed += () => SetStage(heroHall: false);
        headerRow.AddChild(backBtn);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titleCol.AddThemeConstantOverride("separation", 2);
        headerRow.AddChild(titleCol);

        var titleLabel = UiThemeHelper.CreateSectionHeader("HALL OF CHAMPIONS  —  BEYOND THE WALL", 24);
        titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        titleCol.AddChild(titleLabel);

        var subLabel = UiThemeHelper.CreateStyledLabel(
            "Choose a veteran defender of Rovakylä or forge a new Soturi Warrior or Tietäjä Sorcerer",
            UiThemeHelper.PaleGoldText,
            13);
        subLabel.HorizontalAlignment = HorizontalAlignment.Center;
        titleCol.AddChild(subLabel);

        var storyShortcutBtn = new Button
        {
            Text = "📖 Watch Prologue",
            CustomMinimumSize = new Vector2(180f, 38f)
        };
        UiThemeHelper.ApplyButtonTheme(storyShortcutBtn, fontSize: 13);
        storyShortcutBtn.Pressed += () => GameUiRoot.Instance?.OpenStoryScreen(NordicStoryCatalog.PrologueStoryId);
        headerRow.AddChild(storyShortcutBtn);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        // 3-Column Graphical Body
        var columns = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        columns.AddThemeConstantOverride("separation", 18);
        rootVBox.AddChild(columns);

        columns.AddChild(BuildSavedRosterColumn());
        columns.AddChild(BuildNewHeroColumn());
        columns.AddChild(BuildPrologueColumn());
    }

    private Control BuildSavedRosterColumn()
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.90f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.BronzeBorder, 2, 4, 16, 14));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vbox);

        var headerRow = new HBoxContainer();
        vbox.AddChild(headerRow);

        Label header = UiThemeHelper.CreateSectionHeader("SAVED CHAMPIONS", 18);
        header.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(header);

        var refreshBtn = new Button { Text = "↻ Refresh" };
        UiThemeHelper.ApplyButtonTheme(refreshBtn, fontSize: 12);
        refreshBtn.Pressed += RefreshCharacters;
        headerRow.AddChild(refreshBtn);

        vbox.AddChild(UiThemeHelper.CreateDivider());

        _emptyRosterLabel = UiThemeHelper.CreateStyledLabel(
            "No champions forged yet.\nChoose Soturi or Tietäjä in the center panel to begin your saga.",
            UiThemeHelper.MutedText,
            14,
            wrap: true);
        vbox.AddChild(_emptyRosterLabel);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        vbox.AddChild(scroll);

        _characterListContainer = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _characterListContainer.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_characterListContainer);

        return panel;
    }

    private Control CreateSavedCharacterRow(CharacterSaveData character)
    {
        bool isWarrior = character.ClassType == CharacterClassType.Warrior;
        Color classAccent = isWarrior ? UiThemeHelper.WarriorFuryAmber : UiThemeHelper.SorcererManaCyan;

        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        card.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, classAccent, 1, 4, 12, 10));

        var outerRow = new HBoxContainer();
        outerRow.AddThemeConstantOverride("separation", 12);
        card.AddChild(outerRow);

        // Mini painted Class Portrait Medallion!
        var miniPortrait = new FramedArtBannerControl
        {
            ArtResPath = isWarrior ? UiThemeHelper.WarriorPortraitPath : UiThemeHelper.SorcererPortraitPath,
            FrameColor = classAccent,
            BottomScrimFraction = 0.15f,
            CustomMinimumSize = new Vector2(78f, 74f),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore
        };
        outerRow.AddChild(miniPortrait);

        var vbox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        vbox.AddThemeConstantOverride("separation", 5);
        outerRow.AddChild(vbox);

        var topRow = new HBoxContainer();
        vbox.AddChild(topRow);

        Label nameLabel = UiThemeHelper.CreateStyledLabel(character.CharacterName, UiThemeHelper.PaleGoldText, 17);
        nameLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        topRow.AddChild(nameLabel);

        Label levelLabel = UiThemeHelper.CreateStyledLabel($"Lv {character.Level}", UiThemeHelper.GoldAccent, 15);
        topRow.AddChild(levelLabel);

        string gateState = character.GateTrialCompleted ? "★ Gate Unsealed" : "Act I: Lapland";
        Label metaLabel = UiThemeHelper.CreateStyledLabel(
            $"{UiThemeHelper.FormatClassName(character.ClassType)}  •  {character.Gold:N0}g  •  {gateState}",
            UiThemeHelper.MutedText,
            12,
            wrap: true);
        vbox.AddChild(metaLabel);

        var actionsRow = new HBoxContainer();
        actionsRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(actionsRow);

        var continueButton = new Button
        {
            Text = "▶ Enter World",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyButtonTheme(continueButton, isPrimary: true, fontSize: 13);
        continueButton.Pressed += () => StartGameWithCharacter(character);
        actionsRow.AddChild(continueButton);

        bool awaitingConfirm = _pendingDeleteCharacterId == character.CharacterId;
        var deleteButton = new Button
        {
            Text = awaitingConfirm ? "Confirm?" : "Delete"
        };
        UiThemeHelper.ApplyButtonTheme(deleteButton, isDanger: true, fontSize: 12);
        deleteButton.Pressed += () => OnDeleteCharacterClicked(character.CharacterId);
        actionsRow.AddChild(deleteButton);

        return card;
    }

    private Control BuildNewHeroColumn()
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.32f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.GoldAccent, 2, 4, 18, 14));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("FORGE NEW CHAMPION", 18));
        vbox.AddChild(UiThemeHelper.CreateDivider());

        var classRow = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        classRow.AddThemeConstantOverride("separation", 14);
        vbox.AddChild(classRow);

        (_warriorCardButton, _warriorPortraitBanner) = CreateGraphicalClassCard(
            "WARRIOR  —  Soturi",
            "Bog-Iron & Raivo  •  Hammer of the Ancients",
            "• Crushing 2H Mauls, Dane-Axes & Heavy Plate\n• Builds Fury in melee combat\n• Earth-splitting slams, warcries & leaps",
            UiThemeHelper.WarriorPortraitPath,
            UiThemeHelper.WarriorFuryAmber,
            () => SelectClass(CharacterClassType.Warrior, overwriteDefaultName: false));
        classRow.AddChild(_warriorCardButton);

        (_sorcererCardButton, _sorcererPortraitBanner) = CreateGraphicalClassCard(
            "SORCERER  —  Tietäjä",
            "Runic Väkivoima  •  Chain Lightning",
            "• Birch-Crystal Staves & Runic Wards\n• Channels rapid-regenerating Mana\n• Arcing lightning, frost blinks & blizzards",
            UiThemeHelper.SorcererPortraitPath,
            UiThemeHelper.SorcererManaCyan,
            () => SelectClass(CharacterClassType.Sorcerer, overwriteDefaultName: false));
        classRow.AddChild(_sorcererCardButton);

        var nameRow = new HBoxContainer();
        nameRow.AddThemeConstantOverride("separation", 12);
        vbox.AddChild(nameRow);

        Label namePrompt = UiThemeHelper.CreateStyledLabel("Champion Name:", UiThemeHelper.PaleGoldText, 15);
        nameRow.AddChild(namePrompt);

        _nameEdit = new LineEdit
        {
            PlaceholderText = "Enter hero name...",
            MaxLength = 24,
            Text = DefaultWarriorName,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        UiThemeHelper.ApplyLineEditTheme(_nameEdit, 17);
        _nameEdit.TextChanged += OnNameTextChanged;
        _nameEdit.TextSubmitted += _ => OnEnterFrontierPressed();
        nameRow.AddChild(_nameEdit);

        _validationLabel = UiThemeHelper.CreateStyledLabel(string.Empty, UiThemeHelper.DangerRed, 13, wrap: true);
        _validationLabel.Visible = false;
        vbox.AddChild(_validationLabel);

        _enterFrontierButton = new Button
        {
            Text = "⚔  ENTER THE LAPLAND FRONTIER",
            CustomMinimumSize = new Vector2(0f, 50f)
        };
        UiThemeHelper.ApplyButtonTheme(_enterFrontierButton, isPrimary: true, fontSize: 17);
        _enterFrontierButton.Pressed += OnEnterFrontierPressed;
        vbox.AddChild(_enterFrontierButton);

        return panel;
    }

    private static (Button CardButton, FramedArtBannerControl Banner) CreateGraphicalClassCard(
        string title,
        string subtitle,
        string bullets,
        string portraitResPath,
        Color accentColor,
        Action onPressed)
    {
        var button = new Button
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 300f)
        };
        UiThemeHelper.ApplyCardButtonTheme(button, accentColor, isSelected: false, paddingH: 12, paddingV: 12);
        button.Pressed += onPressed;

        var margin = new MarginContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_top", 12);
        margin.AddThemeConstantOverride("margin_bottom", 12);
        button.AddChild(margin);

        var inner = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        inner.AddThemeConstantOverride("separation", 7);
        margin.AddChild(inner);

        var banner = new FramedArtBannerControl
        {
            ArtResPath = portraitResPath,
            FrameColor = accentColor,
            BottomScrimFraction = 0.25f,
            CustomMinimumSize = new Vector2(0f, 156f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.15f,
            MouseFilter = MouseFilterEnum.Ignore
        };
        inner.AddChild(banner);

        Label titleLbl = UiThemeHelper.CreateStyledLabel(title, UiThemeHelper.PaleGoldText, 16);
        titleLbl.HorizontalAlignment = HorizontalAlignment.Center;
        titleLbl.MouseFilter = MouseFilterEnum.Ignore;
        inner.AddChild(titleLbl);

        Label subLbl = UiThemeHelper.CreateStyledLabel(subtitle, accentColor, 12, wrap: true);
        subLbl.HorizontalAlignment = HorizontalAlignment.Center;
        subLbl.MouseFilter = MouseFilterEnum.Ignore;
        inner.AddChild(subLbl);

        inner.AddChild(UiThemeHelper.CreateDivider(accentColor, 1f));

        Label bodyLbl = UiThemeHelper.CreateStyledLabel(bullets, UiThemeHelper.ParchmentText, 12, wrap: true);
        bodyLbl.MouseFilter = MouseFilterEnum.Ignore;
        inner.AddChild(bodyLbl);

        return (button, banner);
    }

    private Control BuildPrologueColumn()
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.85f
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 16, 14));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateSectionHeader("THE ROUTAMUURI CHRONICLE", 18));
        vbox.AddChild(UiThemeHelper.CreateDivider());

        var artPreview = new FramedArtBannerControl
        {
            ArtResPath = "res://Assets/Storyboards/story_routamuuri_wall.jpg",
            FrameColor = UiThemeHelper.GoldAccent,
            BottomScrimFraction = 0.30f,
            CustomMinimumSize = new Vector2(0f, 128f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        vbox.AddChild(artPreview);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        vbox.AddChild(scroll);

        var prologueLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false
        };
        prologueLabel.AddThemeFontSizeOverride("normal_font_size", 14);
        prologueLabel.AddThemeFontSizeOverride("italics_font_size", 14);
        prologueLabel.Text =
            "[color=#e2ddd2][i]Where the shattered Sampo punched into Lapland's permafrost, the dead forgot how to stay buried. Rather than move somewhere warm, our stubborn ancestors raised forty meters of granite and blood-runes—the [b][color=#dfb455]Routamuuri[/color][/b]—and built Rovakylä right next door.[/i][/color]\n\n" +
            "[color=#96948c]• Forge 1-Temper + 20-Rank Bog-Iron Gear in Town\n• Earn Valkko the Reindeer Mount ([lb]Z[rb]) from Ukko Joulupukki\n• Purify Cursed Cairns & Slay Vorna at the Gate[/color]";
        scroll.AddChild(prologueLabel);

        var controlsCard = new PanelContainer();
        controlsCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 12, 8));
        vbox.AddChild(controlsCard);

        var controlsText = UiThemeHelper.CreateStyledLabel(
            "Move: [WASD]  •  Dodge: [Shift]  •  Mount: [Z]  •  Potion: [R]\n" +
            "Skills: [LMB] [RMB] [1-4]   •   Interact / Signposts: [E]\n" +
            "[C] Hero  •  [K] Skills  •  [J] Quests  •  [M] Map  •  [F] Forge",
            UiThemeHelper.MutedText,
            11,
            wrap: true);
        controlsCard.AddChild(controlsText);

        return panel;
    }

    private void SelectClass(CharacterClassType classType, bool overwriteDefaultName)
    {
        _selectedClass = classType;
        bool isWarrior = classType == CharacterClassType.Warrior;

        UiThemeHelper.ApplyCardButtonTheme(
            _warriorCardButton,
            UiThemeHelper.WarriorFuryAmber,
            isSelected: isWarrior);
        UiThemeHelper.ApplyCardButtonTheme(
            _sorcererCardButton,
            UiThemeHelper.SorcererManaCyan,
            isSelected: !isWarrior);

        if (_warriorPortraitBanner is not null)
        {
            _warriorPortraitBanner.IsHighlighted = isWarrior;
            _warriorPortraitBanner.QueueRedraw();
        }
        if (_sorcererPortraitBanner is not null)
        {
            _sorcererPortraitBanner.IsHighlighted = !isWarrior;
            _sorcererPortraitBanner.QueueRedraw();
        }

        if (overwriteDefaultName || !_hasUserEditedName)
        {
            _nameEdit.Text = isWarrior ? DefaultWarriorName : DefaultSorcererName;
        }

        _validationLabel.Visible = false;
    }

    private void OnNameTextChanged(string newText)
    {
        string trimmed = newText.Trim();
        _hasUserEditedName = !string.IsNullOrEmpty(trimmed)
            && !string.Equals(trimmed, DefaultWarriorName, StringComparison.Ordinal)
            && !string.Equals(trimmed, DefaultSorcererName, StringComparison.Ordinal);
        _validationLabel.Visible = false;
    }

    private void OnDeleteCharacterClicked(Guid characterId)
    {
        if (_pendingDeleteCharacterId != characterId)
        {
            RefreshCharactersInternal(characterId);
            return;
        }

        SaveManager.Instance?.DeleteCharacter(characterId);
        RefreshCharacters();
    }

    private void OnEnterFrontierPressed()
    {
        string trimmedName = _nameEdit.Text.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            _validationLabel.Text = "Please enter a champion name before crossing the frontier.";
            _validationLabel.Visible = true;
            return;
        }

        if (SaveManager.Instance is null)
        {
            _validationLabel.Text = "SaveManager is unavailable.";
            _validationLabel.Visible = true;
            return;
        }

        CharacterSaveData created = SaveManager.Instance.CreateNewCharacter(trimmedName, _selectedClass);
        StartGameWithCharacter(created);
        GameUiRoot.Instance?.OpenStoryScreen(NordicStoryCatalog.PrologueStoryId);
    }

    private void StartGameWithCharacter(CharacterSaveData character)
    {
        if (GameSession.Instance is null)
        {
            _validationLabel.Text = "GameSession is unavailable.";
            _validationLabel.Visible = true;
            return;
        }

        _validationLabel.Visible = false;
        GameSession.Instance.StartWithCharacter(character);
    }
}

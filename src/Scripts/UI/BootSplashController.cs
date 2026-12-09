using System;
using BeyondTheWall.Core.Audio;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Full-screen animated boot/loading overlay playing <c>beyond_the_wall_loading_animation.ogv</c>
/// on top of <see cref="TitleAndIntroOverlay"/> with a stylized Nordic "BEYOND THE WALL" title
/// crest, brief loading progress bar, and a looping Routamuuri wait state that enters the main menu
/// when the player clicks <b>START</b> (or presses <c>[Enter]</c> / <c>[Space]</c>).
/// </summary>
public partial class BootSplashController : Control
{
    public const string MainScenePath = "res://Scenes/Main.tscn";
    public const string LoadingVideoPath = "res://Assets/Cinematics/beyond_the_wall_loading_animation.ogv";
    public const string BootFramePath = "res://Assets/UI/boot_splash_frame.png";

    private const float BriefLoadSeconds = 1.60f;

    /// <summary>
    /// Raised once the fade-out crossfade finishes and the overlay is hidden.
    /// </summary>
    public event Action? Finished;

    private VideoStreamPlayer? _videoPlayer;
    private Control? _crestContainer;
    private VBoxContainer _loadingGroup = null!;
    private Label _statusLabel = null!;
    private ProgressBar _progressBar = null!;
    private VBoxContainer _startGroup = null!;
    private Button _startButton = null!;

    private bool _layoutBuilt;
    private float _elapsed;
    private bool _readyForStart;
    private bool _fadingOut;
    private bool _musicSuppressed;

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_musicSuppressed && NordicAudioService.Instance is { } audio)
        {
            audio.IsStoryMusicActive = false;
            _musicSuppressed = false;
        }
    }

    /// <summary>
    /// Builds the overlay lazily (skipped completely in automated/headless runs) and starts the
    /// looping Routamuuri boot intro with the "BEYOND THE WALL" crest and Start gate.
    /// </summary>
    public void StartIntro()
    {
        if (!_layoutBuilt)
        {
            BuildLayout();
            _layoutBuilt = true;
        }

        _elapsed = 0f;
        _readyForStart = false;
        _fadingOut = false;

        Visible = true;
        Modulate = Colors.White;

        _statusLabel.Text = "Awakening the Lapland Frontier...";
        _progressBar.Value = 0.0;
        _loadingGroup.Visible = true;
        _startGroup.Visible = false;
        _startGroup.Modulate = new Color(1f, 1f, 1f, 0f);
        _startButton.Disabled = false;

        if (NordicAudioService.Instance is { } audio)
        {
            audio.IsStoryMusicActive = true;
            _musicSuppressed = true;
        }

        if (_videoPlayer is not null && AssetExists(LoadingVideoPath))
        {
            _videoPlayer.Stop();
            _videoPlayer.VolumeDb = -5.0f;
            _videoPlayer.Stream = new VideoStreamTheora { File = LoadingVideoPath };
            _videoPlayer.Play();
        }

        PlayCrestEntranceTween();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        if (!_fadingOut && NordicAudioService.Instance is { } audio && !audio.IsStoryMusicActive)
        {
            audio.IsStoryMusicActive = true;
            _musicSuppressed = true;
        }

        _elapsed += (float)delta;

        if (_fadingOut || _readyForStart)
        {
            return;
        }

        float frac = Mathf.Clamp(_elapsed / BriefLoadSeconds, 0f, 1f);
        _progressBar.Value = frac * 100.0;

        if (frac >= 1.0f)
        {
            RevealStartButton();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!Visible || _fadingOut || !_readyForStart)
        {
            return;
        }

        if (@event is InputEventKey { Pressed: true, Echo: false } key &&
            (key.Keycode is Key.Enter or Key.KpEnter or Key.Space))
        {
            OnStartPressed();
            GetViewport().SetInputAsHandled();
        }
    }

    private void BuildLayout()
    {
        // 1. Deep midnight canvas fill
        var bgRect = new ColorRect
        {
            Name = "BootMidnightBg",
            Color = new Color(0.015f, 0.02f, 0.035f, 1f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        bgRect.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bgRect);

        // 2. Frame-0 still texture underneath video for seamless continuity from native boot_splash
        var frameRect = new TextureRect
        {
            Name = "BootSplashFrame",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore
        };
        frameRect.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (UiThemeHelper.LoadUiArtTexture(BootFramePath) is { } frameTex)
        {
            frameRect.Texture = frameTex;
        }
        AddChild(frameRect);

        // 3. Animated Routamuuri Theora video player (loops audio + visuals smoothly until Start is clicked)
        _videoPlayer = new VideoStreamPlayer
        {
            Name = "LoadingVideoPlayer",
            Expand = true,
            Loop = true,
            VolumeDb = -5.0f,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _videoPlayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_videoPlayer);

        // 4. Smooth GradientTexture2D top & bottom scrims (zero stepped horizontal banding)
        AddChild(CreateVerticalScrimRect(
            "BootTopScrim",
            anchorTop: 0.0f,
            anchorBottom: 0.28f,
            new Color(0.015f, 0.02f, 0.035f, 0.62f),
            new Color(0.015f, 0.02f, 0.035f, 0.0f)));
        AddChild(CreateVerticalScrimRect(
            "BootBottomScrim",
            anchorTop: 0.74f,
            anchorBottom: 1.0f,
            new Color(0.015f, 0.02f, 0.035f, 0.0f),
            new Color(0.015f, 0.02f, 0.035f, 0.78f)));

        // 5. Upper-center game title crest positioned cleanly in aurora sky above the stone wall
        var crestCenter = new CenterContainer
        {
            Name = "TitleCrestContainer",
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0.03f,
            AnchorBottom = 0.28f,
            OffsetTop = 14f,
            OffsetBottom = 14f,
            Modulate = new Color(1f, 1f, 1f, 0f)
        };
        AddChild(crestCenter);
        _crestContainer = crestCenter;

        var crestVBox = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        crestVBox.AddThemeConstantOverride("separation", 6);
        crestCenter.AddChild(crestVBox);

        Label overline = new()
        {
            Text = "❖   MYTHIC FINNISH LAPLAND ACTION RPG   ❖",
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        overline.AddThemeColorOverride(
            "font_color",
            new Color(UiThemeHelper.PaleGoldText.R, UiThemeHelper.PaleGoldText.G, UiThemeHelper.PaleGoldText.B, 0.92f));
        overline.AddThemeColorOverride("font_outline_color", new Color(0.015f, 0.02f, 0.035f, 0.96f));
        overline.AddThemeConstantOverride("outline_size", 4);
        overline.AddThemeFontSizeOverride("font_size", 13);
        crestVBox.AddChild(overline);

        var titleFont = new SystemFont
        {
            FontNames = new[] { "Cinzel", "Palatino Linotype", "Georgia", "Times New Roman", "Segoe UI" },
            FontWeight = 700
        };
        Label mainTitle = new()
        {
            Text = "BEYOND THE WALL",
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        mainTitle.AddThemeFontOverride("font", titleFont);
        mainTitle.AddThemeFontSizeOverride("font_size", 72);
        mainTitle.AddThemeColorOverride("font_color", UiThemeHelper.GoldAccent);
        mainTitle.AddThemeColorOverride("font_outline_color", new Color(0.02f, 0.02f, 0.035f, 0.98f));
        mainTitle.AddThemeConstantOverride("outline_size", 10);
        mainTitle.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.85f));
        mainTitle.AddThemeConstantOverride("shadow_offset_y", 4);
        mainTitle.AddThemeConstantOverride("shadow_outline_size", 8);
        crestVBox.AddChild(mainTitle);

        Control divider = UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f);
        divider.CustomMinimumSize = new Vector2(460f, 14f);
        divider.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        divider.MouseFilter = MouseFilterEnum.Ignore;
        crestVBox.AddChild(divider);

        Label subtitle = new()
        {
            Text = "ACT I  •  SOUTH OF THE ROUTAMUURI",
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        subtitle.AddThemeColorOverride("font_color", UiThemeHelper.PaleGoldText);
        subtitle.AddThemeColorOverride("font_outline_color", new Color(0.015f, 0.02f, 0.035f, 0.96f));
        subtitle.AddThemeConstantOverride("outline_size", 5);
        subtitle.AddThemeFontSizeOverride("font_size", 16);
        crestVBox.AddChild(subtitle);

        // 6. Bottom-center footer holding initial brief loading bar, then Start button
        var footerAnchor = new Control
        {
            Name = "LoadingAndStartFooter",
            MouseFilter = MouseFilterEnum.Pass,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 1.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = -300f,
            OffsetRight = 300f,
            OffsetTop = -142f,
            OffsetBottom = -36f
        };
        AddChild(footerAnchor);

        _loadingGroup = new VBoxContainer
        {
            Name = "LoadingBarGroup",
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.End
        };
        _loadingGroup.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _loadingGroup.AddThemeConstantOverride("separation", 8);
        footerAnchor.AddChild(_loadingGroup);

        _statusLabel = new Label
        {
            Text = "Awakening the Lapland Frontier...",
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _statusLabel.AddThemeColorOverride("font_color", UiThemeHelper.ParchmentText);
        _statusLabel.AddThemeColorOverride("font_outline_color", new Color(0.015f, 0.02f, 0.035f, 0.96f));
        _statusLabel.AddThemeConstantOverride("outline_size", 4);
        _statusLabel.AddThemeFontSizeOverride("font_size", 14);
        _loadingGroup.AddChild(_statusLabel);

        _progressBar = new ProgressBar
        {
            CustomMinimumSize = new Vector2(580f, 10f),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            ShowPercentage = false,
            MinValue = 0.0,
            MaxValue = 100.0,
            Value = 0.0,
            MouseFilter = MouseFilterEnum.Ignore
        };
        UiThemeHelper.ApplyProgressBarTheme(
            _progressBar,
            UiThemeHelper.GoldAccent,
            new Color(0.03f, 0.035f, 0.055f, 0.88f),
            UiThemeHelper.BronzeBorder,
            cornerRadius: 3);
        _loadingGroup.AddChild(_progressBar);

        _startGroup = new VBoxContainer
        {
            Name = "StartButtonGroup",
            Visible = false,
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = MouseFilterEnum.Pass,
            Alignment = BoxContainer.AlignmentMode.End
        };
        _startGroup.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _startGroup.AddThemeConstantOverride("separation", 8);
        footerAnchor.AddChild(_startGroup);

        _startButton = new Button
        {
            Text = "⚔   START   ⚔",
            CustomMinimumSize = new Vector2(280f, 54f),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter
        };
        UiThemeHelper.ApplyButtonTheme(_startButton, isPrimary: true, fontSize: 20);
        _startButton.Pressed += OnStartPressed;
        _startGroup.AddChild(_startButton);

        Label startHint = new()
        {
            Text = "Press [Enter] or [Space] to Enter",
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        startHint.AddThemeColorOverride("font_color", new Color(0.84f, 0.82f, 0.76f, 0.76f));
        startHint.AddThemeColorOverride("font_outline_color", new Color(0.015f, 0.02f, 0.035f, 0.94f));
        startHint.AddThemeConstantOverride("outline_size", 3);
        startHint.AddThemeFontSizeOverride("font_size", 12);
        _startGroup.AddChild(startHint);
    }

    private static TextureRect CreateVerticalScrimRect(
        string name,
        float anchorTop,
        float anchorBottom,
        Color topColor,
        Color bottomColor)
    {
        var grad = new Gradient { InterpolationMode = Gradient.InterpolationModeEnum.Cubic };
        grad.SetColor(0, topColor);
        grad.SetColor(1, bottomColor);

        var gradTex = new GradientTexture2D
        {
            Gradient = grad,
            Width = 1,
            Height = 256,
            Fill = GradientTexture2D.FillEnum.Linear,
            FillFrom = new Vector2(0f, 0f),
            FillTo = new Vector2(0f, 1f)
        };

        return new TextureRect
        {
            Name = name,
            Texture = gradTex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = TextureFilterEnum.Linear,
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = anchorTop,
            AnchorBottom = anchorBottom
        };
    }

    private void PlayCrestEntranceTween()
    {
        if (_crestContainer is null)
        {
            return;
        }

        _crestContainer.OffsetTop = 14f;
        _crestContainer.OffsetBottom = 14f;
        _crestContainer.Modulate = new Color(1f, 1f, 1f, 0f);

        Tween crestTween = CreateTween();
        crestTween.SetParallel(true);
        crestTween.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        crestTween.TweenProperty(_crestContainer, "modulate", Colors.White, 0.85f);
        crestTween.TweenProperty(_crestContainer, "offset_top", 0f, 0.85f);
        crestTween.TweenProperty(_crestContainer, "offset_bottom", 0f, 0.85f);
    }

    private void RevealStartButton()
    {
        _readyForStart = true;
        _loadingGroup.Visible = false;
        _startGroup.Visible = true;
        _startGroup.Modulate = new Color(1f, 1f, 1f, 0f);

        Tween startTween = CreateTween();
        startTween.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        startTween.TweenProperty(_startGroup, "modulate", Colors.White, 0.45f);
    }

    private void OnStartPressed()
    {
        if (_fadingOut)
        {
            return;
        }

        NordicAudioService.Play(NordicSfxKind.ForgeAnvilClang, 0.52f);
        BeginFadeOut();
    }

    private void BeginFadeOut()
    {
        if (_fadingOut)
        {
            return;
        }

        _fadingOut = true;
        _startButton.Disabled = true;

        if (NordicAudioService.Instance is { } audio)
        {
            audio.IsStoryMusicActive = false;
        }
        _musicSuppressed = false;

        Tween fadeTween = CreateTween();
        fadeTween.SetParallel(true);
        fadeTween.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        fadeTween.TweenProperty(this, "modulate", new Color(1f, 1f, 1f, 0f), 0.45f);
        if (_videoPlayer is not null && IsInstanceValid(_videoPlayer))
        {
            fadeTween.TweenProperty(_videoPlayer, "volume_db", -40.0f, 0.45f);
        }
        fadeTween.Chain().TweenCallback(Callable.From(CompleteFadeOut));
    }

    private void CompleteFadeOut()
    {
        if (_videoPlayer is not null && IsInstanceValid(_videoPlayer))
        {
            _videoPlayer.Stop();
        }

        Visible = false;
        Finished?.Invoke();
    }

    private static bool AssetExists(string resPath) =>
        ResourceLoader.Exists(resPath) ||
        FileAccess.FileExists(resPath) ||
        System.IO.File.Exists(ProjectSettings.GlobalizePath(resPath));
}

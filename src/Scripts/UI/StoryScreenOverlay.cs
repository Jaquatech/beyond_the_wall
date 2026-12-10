using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Full-screen widescreen painted-art canvas drawing the high-resolution Lapland winter paintings
/// with a smooth cinematic Ken Burns slow zoom/pan and bottom cinema subtitle vignette
/// (falling back gracefully if no GPU device is present).
/// </summary>
internal sealed partial class StoryCinematicBackdrop : Control
{
    private static readonly Dictionary<StoryIllustrationKind, Texture2D?> CachedPaintings = new();

    public StoryIllustrationKind Kind { get; set; } = StoryIllustrationKind.RoutamuuriWall;
    public float KenBurnsProgress { get; set; }

    public override void _Draw()
    {
        Vector2 sz = Size;
        if (sz.X <= 16f || sz.Y <= 16f)
        {
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, sz), new Color(0.02f, 0.03f, 0.05f, 1f), true);

        Texture2D? tex = GetOrLoadPainting(Kind);
        if (tex is not null)
        {
            Vector2 texSize = tex.GetSize();
            if (texSize.X > 1f && texSize.Y > 1f)
            {
                // Cover full viewport while applying subtle Ken Burns 1.00x -> 1.075x zoom & drift
                float zoom = 1.0f + Mathf.Clamp(KenBurnsProgress, 0f, 1f) * 0.075f;
                float scale = MathF.Max(sz.X / texSize.X, sz.Y / texSize.Y) * zoom;
                Vector2 drawSize = texSize * scale;
                float driftX = (((int)Kind % 2 == 0) ? -1f : 1f) * (KenBurnsProgress - 0.5f) * 24f;
                Vector2 pos = (sz - drawSize) * 0.5f + new Vector2(driftX, -KenBurnsProgress * 10f);
                DrawTextureRect(tex, new Rect2(pos, drawSize), false);
            }
        }

        DrawCinemaVignette(this, sz);
    }

    internal static void DrawCinemaVignette(Control canvas, Vector2 sz)
    {
        // Seamless vertex-colored cinema letterbox gradients (zero overlapping strips / seam lines)
        Color clear = new(0.015f, 0.02f, 0.035f, 0f);
        Color bottomMid = new(0.015f, 0.02f, 0.035f, 0.28f);
        Color bottomDark = new(0.015f, 0.02f, 0.035f, 0.90f);
        Color topDark = new(0.015f, 0.02f, 0.035f, 0.72f);

        float bottomBandH = sz.Y * 0.34f;
        float bottomTopY = sz.Y - bottomBandH;
        float bottomMidY = sz.Y - (bottomBandH * 0.45f);
        canvas.DrawPolygon(
            new[] { new Vector2(0f, bottomTopY), new Vector2(sz.X, bottomTopY), new Vector2(sz.X, bottomMidY), new Vector2(0f, bottomMidY) },
            new[] { clear, clear, bottomMid, bottomMid });
        canvas.DrawPolygon(
            new[] { new Vector2(0f, bottomMidY), new Vector2(sz.X, bottomMidY), new Vector2(sz.X, sz.Y), new Vector2(0f, sz.Y) },
            new[] { bottomMid, bottomMid, bottomDark, bottomDark });

        float topBandH = sz.Y * 0.14f;
        canvas.DrawPolygon(
            new[] { Vector2.Zero, new Vector2(sz.X, 0f), new Vector2(sz.X, topBandH), new Vector2(0f, topBandH) },
            new[] { topDark, topDark, clear, clear });
    }

    private static Texture2D? GetOrLoadPainting(StoryIllustrationKind kind)
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return null;
        }

        if (CachedPaintings.TryGetValue(kind, out Texture2D? cached) && cached is not null && GodotObject.IsInstanceValid(cached))
        {
            return cached;
        }

        string resPath = kind switch
        {
            StoryIllustrationKind.PermafrostExcavation => "res://Assets/Storyboards/story_permafrost_excavation.jpg",
            StoryIllustrationKind.RoutamuuriWall => "res://Assets/Storyboards/story_routamuuri_wall.jpg",
            StoryIllustrationKind.RovakylaHearth => "res://Assets/Storyboards/story_rovakyla_village.jpg",
            StoryIllustrationKind.KorvatunturiTrapper => "res://Assets/Storyboards/story_korvatunturi_trapper.jpg",
            StoryIllustrationKind.FrozenInarinlampi => "res://Assets/Storyboards/story_frozen_inarinlampi.jpg",
            StoryIllustrationKind.SevenSeitaStones => "res://Assets/Storyboards/story_seven_seita.jpg",
            StoryIllustrationKind.VikingDrakkar => "res://Assets/Storyboards/story_viking_drakkar.jpg",
            StoryIllustrationKind.RuskaBirchWolves => "res://Assets/Storyboards/story_ruska_wolves.jpg",
            StoryIllustrationKind.KainuuWatchtower => "res://Assets/Storyboards/story_kainuu_watchtower.jpg",
            StoryIllustrationKind.KontioBearWoods => "res://Assets/Storyboards/story_kontio_bear_woods.jpg",
            StoryIllustrationKind.KultajokiGoldCamp => "res://Assets/Storyboards/story_kultajoki_gold_camp.jpg",
            StoryIllustrationKind.KultajokiBanditAmbush => "res://Assets/Storyboards/story_kultajoki_bandit_ambush.jpg",
            StoryIllustrationKind.PillagerStockade => "res://Assets/Storyboards/story_pillager_stockade.jpg",
            StoryIllustrationKind.PillagerAmbush => "res://Assets/Storyboards/story_pillager_ambush.jpg",
            StoryIllustrationKind.PillagerCourtyard => "res://Assets/Storyboards/story_pillager_courtyard.jpg",
            _ => "res://Assets/Storyboards/story_rovakyla_village.jpg"
        };

        string absPath = ProjectSettings.GlobalizePath(resPath);
        if (System.IO.File.Exists(absPath))
        {
            var img = new Image();
            if (img.Load(absPath) == Error.Ok)
            {
                ImageTexture created = ImageTexture.CreateFromImage(img);
                CachedPaintings[kind] = created;
                return created;
            }
        }

        if (FileAccess.FileExists(resPath))
        {
            byte[] bytes = FileAccess.GetFileAsBytes(resPath);
            if (bytes.Length > 0)
            {
                var img = new Image();
                Error err = resPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                    ? img.LoadPngFromBuffer(bytes)
                    : img.LoadJpgFromBuffer(bytes);
                if (err == Error.Ok && !img.IsEmpty())
                {
                    ImageTexture created = ImageTexture.CreateFromImage(img);
                    CachedPaintings[kind] = created;
                    return created;
                }
            }
        }

        if (ResourceLoader.Exists(resPath) && GD.Load<Texture2D>(resPath) is { } importedTex)
        {
            CachedPaintings[kind] = importedTex;
            return importedTex;
        }

        return null;
    }
}

internal sealed partial class StoryCinemaVignetteOverlay : Control
{
    public override void _Draw()
    {
        Vector2 sz = Size;
        if (sz.X > 16f && sz.Y > 16f)
        {
            StoryCinematicBackdrop.DrawCinemaVignette(this, sz);
        }
    }
}

/// <summary>
/// Full-screen painted Nordic winter storyboard player with optional animated Flow .ogv cinematics,
/// slow Ken Burns camera fallback, story music, spoken storyteller voiceover, and timed movie subtitles.
/// </summary>
public partial class StoryScreenOverlay : Control
{
    public event Action? Closed;

    private StoryCinematicBackdrop _backdrop = null!;
    private TextureRect _cinematicHoldFrame = null!;
    private VideoStreamPlayer _cinematicPlayer = null!;
    private StoryCinemaVignetteOverlay _videoVignette = null!;
    private Label _titleLabel = null!;
    private Label _chapterBadgeLabel = null!;
    private Label _subtitleTextLabel = null!;
    private ProgressBar _beatProgressBar = null!;
    private Label _pageIndicatorLabel = null!;
    private Button _voiceToggleButton = null!;
    private Button _prevButton = null!;
    private Button _nextButton = null!;
    private AudioStreamPlayer _narrationPlayer = null!;
    private AudioStreamPlayer _musicPlayer = null!;
    private readonly Dictionary<string, AudioStreamMP3?> _cachedNarrationClips = new(StringComparer.Ordinal);
    private string? _activeVideoResPath;
    private Tween? _cinematicFadeTween;
    private Tween? _cinematicHoldTween;

    private NordicStoryDefinition? _activeStory;
    private int _slideIndex;
    private readonly List<string> _subtitleBeats = new();
    private int _beatIndex;
    private float _beatDuration = 5.5f;
    private float _beatElapsed;
    private float _slideElapsed;
    private bool _voiceEnabled = true;
    private string? _resolvedVoiceId;
    private bool _voiceChecked;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        BuildLayout();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (NordicAudioService.Instance is { } audio)
        {
            audio.IsStoryMusicActive = false;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!Visible || _activeStory is null)
        {
            return;
        }

        float dt = (float)delta;
        _slideElapsed += dt;
        _beatElapsed += dt;

        float totalSlideEst = MathF.Max(6f, _subtitleBeats.Count * 6.0f);
        _backdrop.KenBurnsProgress = Mathf.Clamp(_slideElapsed / totalSlideEst, 0f, 1f);
        _backdrop.QueueRedraw();

        if (_beatProgressBar is not null)
        {
            _beatProgressBar.Value = Mathf.Clamp(_beatElapsed / MathF.Max(1f, _beatDuration), 0f, 1f);
        }

        bool stillSpeaking = _voiceEnabled && (
            (_narrationPlayer is not null && _narrationPlayer.Playing) ||
            (!string.IsNullOrEmpty(_resolvedVoiceId) && DisplayServer.TtsIsSpeaking()));
        if (_beatElapsed >= _beatDuration && !stillSpeaking)
        {
            AdvanceBeatOrSlide(manualClick: false);
        }
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || _activeStory is null)
        {
            return;
        }

        if (@event is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode is Key.Space or Key.Enter or Key.Right or Key.D)
            {
                AdvanceBeatOrSlide(manualClick: true);
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode is Key.Left or Key.A && _slideIndex > 0)
            {
                StopTtsSafe();
                _slideIndex--;
                StartSlide();
                GetViewport().SetInputAsHandled();
            }
        }
    }

    public void OpenStory(NordicStoryDefinition story)
    {
        EnsureNarratorVoiceResolved();
        _activeStory = story;
        _slideIndex = 0;
        if (NordicAudioService.Instance is { } audio)
        {
            audio.IsStoryMusicActive = true;
        }
        StartStoryMusicIfAvailable(story.StoryId);
        StartSlide();
    }

    public void StopNarrationAndClose()
    {
        StopTtsSafe();
        StopCinematicAndMusic();
        Closed?.Invoke();
    }

    private void StartSlide()
    {
        if (_activeStory is null || _activeStory.Slides.Count == 0 || _titleLabel is null)
        {
            return;
        }

        StopTtsSafe();
        _slideIndex = Math.Clamp(_slideIndex, 0, _activeStory.Slides.Count - 1);
        NordicStorySlide slide = _activeStory.Slides[_slideIndex];

        _titleLabel.Text = $"{_activeStory.Title}   —   {_activeStory.Subtitle}";
        _chapterBadgeLabel.Text = slide.ChapterCaption;
        _backdrop.Kind = slide.Illustration;
        _slideElapsed = 0f;
        _backdrop.KenBurnsProgress = 0f;
        _backdrop.QueueRedraw();
        _activeVideoResPath = null;
        ClearCinematicHoldFrame();

        NordicAudioService.Play(NordicSfxKind.FrostWind, 0.50f);

        SplitIntoSubtitleBeats(slide.BodyText, _subtitleBeats);
        _beatIndex = 0;
        StartCurrentSubtitleBeat();
    }

    private void StartCurrentSubtitleBeat()
    {
        if (_activeStory is null || _subtitleBeats.Count == 0)
        {
            return;
        }

        _beatIndex = Math.Clamp(_beatIndex, 0, _subtitleBeats.Count - 1);
        NordicStorySlide slide = _activeStory.Slides[Math.Clamp(_slideIndex, 0, _activeStory.Slides.Count - 1)];
        TryStartSlideCinematic(_activeStory.StoryId, _slideIndex, _beatIndex, slide.Illustration);
        string line = _subtitleBeats[_beatIndex];
        _subtitleTextLabel.Text = line;

        // Estimate comfortable reading & spoken duration (~15 chars/sec, clamped 4.2s..9.5s),
        // automatically overridden below if a studio neural MP3 clip is loaded!
        _beatDuration = Mathf.Clamp(1.8f + (line.Length / 16.5f), 4.2f, 9.5f);
        _beatElapsed = 0f;

        int totalSlides = _activeStory.Slides.Count;
        _pageIndicatorLabel.Text =
            $"Scene {_slideIndex + 1} / {totalSlides}  (Subtitle {_beatIndex + 1}/{_subtitleBeats.Count})   •   [Space / Click] Next   •   [Esc] Skip";

        _prevButton.Disabled = _slideIndex <= 0 && _beatIndex <= 0;
        bool isVeryEnd = _slideIndex >= totalSlides - 1 && _beatIndex >= _subtitleBeats.Count - 1;
        _nextButton.Text = isVeryEnd ? "Enter Lapland  ✓" : "Next  →";
        UiThemeHelper.ApplyButtonTheme(_nextButton, isPrimary: true, fontSize: 14);

        SpeakBeatIfEnabled(line);
    }

    private void AdvanceBeatOrSlide(bool manualClick)
    {
        if (_activeStory is null)
        {
            StopNarrationAndClose();
            return;
        }

        StopTtsSafe();

        if (_beatIndex < _subtitleBeats.Count - 1)
        {
            _beatIndex++;
            StartCurrentSubtitleBeat();
            return;
        }

        if (_slideIndex < _activeStory.Slides.Count - 1)
        {
            _slideIndex++;
            StartSlide();
            return;
        }

        if (manualClick || _beatElapsed >= _beatDuration)
        {
            StopNarrationAndClose();
        }
    }

    private static void SplitIntoSubtitleBeats(string rawBody, List<string> dest)
    {
        dest.Clear();
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            dest.Add("...");
            return;
        }

        string[] paragraphs = rawBody.Split(new[] { "\n\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string para in paragraphs)
        {
            string trimmed = para.Trim();
            if (trimmed.Length <= 135)
            {
                dest.Add(trimmed);
                continue;
            }

            // Split longer paragraphs cleanly on sentence boundaries ('. ') so subtitles stay movie-sized (1–2 lines)!
            int start = 0;
            while (start < trimmed.Length)
            {
                int searchFrom = Math.Min(trimmed.Length - 1, start + 55);
                int dot = trimmed.IndexOf(". ", searchFrom, StringComparison.Ordinal);
                if (dot < 0 || dot - start > 175)
                {
                    dest.Add(trimmed[start..].Trim());
                    break;
                }

                dest.Add(trimmed[start..(dot + 1)].Trim());
                start = dot + 2;
            }
        }

        if (dest.Count == 0)
        {
            dest.Add(rawBody.Trim());
        }
    }

    private void EnsureNarratorVoiceResolved()
    {
        if (_voiceChecked)
        {
            return;
        }
        _voiceChecked = true;

        if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            string[] enVoices = DisplayServer.TtsGetVoicesForLanguage("en");
            if (enVoices is { Length: > 0 })
            {
                // Prefer a deeper male/natural voice if installed (e.g. David / Ryan / George / Mark)
                _resolvedVoiceId = enVoices[0];
                foreach (string v in enVoices)
                {
                    if (v.Contains("David", StringComparison.OrdinalIgnoreCase) ||
                        v.Contains("George", StringComparison.OrdinalIgnoreCase) ||
                        v.Contains("Mark", StringComparison.OrdinalIgnoreCase) ||
                        v.Contains("Guy", StringComparison.OrdinalIgnoreCase))
                    {
                        _resolvedVoiceId = v;
                        break;
                    }
                }
            }
        }
        catch
        {
            _resolvedVoiceId = null;
        }
    }

    private void SpeakBeatIfEnabled(string text)
    {
        if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // First try the pre-rendered studio neural human voiceover MP3 clip for this exact story/slide/beat!
        AudioStreamMP3? neuralClip = TryLoadStudioNarrationClip();
        if (neuralClip is not null)
        {
            float clipLen = (float)neuralClip.GetLength();
            if (clipLen > 0.5f)
            {
                _beatDuration = Mathf.Clamp(clipLen + 0.65f, 4.2f, 28.0f);
            }

            if (!_voiceEnabled)
            {
                return;
            }

            float vol = NordicAudioService.Instance?.MasterVolume ?? 0.76f;
            if (vol <= 0.02f)
            {
                return;
            }

            _narrationPlayer.Stop();
            _narrationPlayer.Stream = neuralClip;
            _narrationPlayer.VolumeDb = Mathf.LinearToDb(Mathf.Clamp(vol * 0.92f, 0.01f, 1.0f));
            _narrationPlayer.PitchScale = 1.0f;
            _narrationPlayer.Play();
            return;
        }

        if (!_voiceEnabled || string.IsNullOrEmpty(_resolvedVoiceId))
        {
            return;
        }

        float fallbackVol = NordicAudioService.Instance?.MasterVolume ?? 0.76f;
        if (fallbackVol <= 0.02f)
        {
            return;
        }

        try
        {
            DisplayServer.TtsStop();
            // Keep natural 1.0f pitch so OS fallback TTS never gets metallic 90s ring-modulation!
            DisplayServer.TtsSpeak(text, _resolvedVoiceId, Mathf.Clamp(Mathf.RoundToInt(fallbackVol * 85f), 10, 100), 1.0f, 0.96f);
        }
        catch
        {
            // Safe fallback to silent subtitles.
        }
    }

    private AudioStreamMP3? TryLoadStudioNarrationClip()
    {
        if (_activeStory is null)
        {
            return null;
        }

        string key = $"{_activeStory.StoryId}_s{_slideIndex}_b{_beatIndex}";
        if (_cachedNarrationClips.TryGetValue(key, out AudioStreamMP3? cached))
        {
            return cached;
        }

        string resPath = $"res://Assets/Audio/Narration/{key}.mp3";
        string absPath = ProjectSettings.GlobalizePath(resPath);
        if (System.IO.File.Exists(absPath))
        {
            try
            {
                byte[] bytes = System.IO.File.ReadAllBytes(absPath);
                if (bytes.Length > 128)
                {
                    var mp3 = new AudioStreamMP3 { Data = bytes };
                    _cachedNarrationClips[key] = mp3;
                    return mp3;
                }
            }
            catch
            {
                // Fall through to PCK / ResourceLoader
            }
        }

        if (FileAccess.FileExists(resPath))
        {
            try
            {
                byte[] bytes = FileAccess.GetFileAsBytes(resPath);
                if (bytes.Length > 128)
                {
                    var mp3 = new AudioStreamMP3 { Data = bytes };
                    _cachedNarrationClips[key] = mp3;
                    return mp3;
                }
            }
            catch
            {
                // Fall through to ResourceLoader
            }
        }

        if (ResourceLoader.Exists(resPath) && GD.Load<AudioStreamMP3>(resPath) is { } importedMp3)
        {
            _cachedNarrationClips[key] = importedMp3;
            return importedMp3;
        }

        _cachedNarrationClips[key] = null;
        return null;
    }

    private void ClearCinematicHoldFrame()
    {
        if (_cinematicHoldTween is not null && IsInstanceValid(_cinematicHoldTween))
        {
            _cinematicHoldTween.Kill();
        }
        _cinematicHoldTween = null;

        if (_cinematicHoldFrame is not null && IsInstanceValid(_cinematicHoldFrame))
        {
            _cinematicHoldFrame.Visible = false;
            _cinematicHoldFrame.Texture = null;
            _cinematicHoldFrame.Scale = Vector2.One;
        }
    }

    private void StopCinematicAndMusic()
    {
        if (_cinematicFadeTween is not null && IsInstanceValid(_cinematicFadeTween))
        {
            _cinematicFadeTween.Kill();
        }
        _cinematicFadeTween = null;
        ClearCinematicHoldFrame();

        if (_cinematicPlayer is not null && IsInstanceValid(_cinematicPlayer))
        {
            _cinematicPlayer.Stop();
            _cinematicPlayer.Visible = false;
            _cinematicPlayer.Modulate = Colors.White;
        }
        if (_videoVignette is not null && IsInstanceValid(_videoVignette))
        {
            _videoVignette.Visible = false;
        }
        _activeVideoResPath = null;

        if (_musicPlayer is not null && IsInstanceValid(_musicPlayer) && _musicPlayer.Playing)
        {
            _musicPlayer.Stop();
        }
        if (NordicAudioService.Instance is { } audio)
        {
            audio.IsStoryMusicActive = false;
        }
    }

    private void TryStartSlideCinematic(string storyId, int slideIndex, int beatIndex, StoryIllustrationKind kind)
    {
        if (_cinematicPlayer is null || RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        string? resPath = ResolveSlideCinematicPath(storyId, slideIndex, beatIndex, kind);
        if (resPath is not null)
        {
            if (!string.Equals(_activeVideoResPath, resPath, StringComparison.Ordinal))
            {
                if (_cinematicFadeTween is not null && IsInstanceValid(_cinematicFadeTween))
                {
                    _cinematicFadeTween.Kill();
                }

                bool crossfadeFromHold = _cinematicHoldFrame is not null && IsInstanceValid(_cinematicHoldFrame) && _cinematicHoldFrame.Visible;
                _cinematicPlayer.Stop();
                _cinematicPlayer.Stream = new VideoStreamTheora { File = resPath };
                _cinematicPlayer.Visible = true;
                _cinematicPlayer.Modulate = new Color(1f, 1f, 1f, crossfadeFromHold ? 0.0f : 0.15f);
                _videoVignette.Visible = true;
                _videoVignette.QueueRedraw();
                _cinematicPlayer.Play();
                _activeVideoResPath = resPath;

                _cinematicFadeTween = CreateTween();
                _cinematicFadeTween.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
                _cinematicFadeTween.TweenProperty(_cinematicPlayer, "modulate", Colors.White, 0.50f);
                _cinematicFadeTween.TweenCallback(Callable.From(ClearCinematicHoldFrame));
            }
            else if (_cinematicPlayer.IsPlaying())
            {
                _cinematicPlayer.Visible = true;
                _videoVignette.Visible = true;
            }
            return;
        }

        if (_cinematicFadeTween is not null && IsInstanceValid(_cinematicFadeTween))
        {
            _cinematicFadeTween.Kill();
        }
        _cinematicFadeTween = null;
        ClearCinematicHoldFrame();

        _cinematicPlayer.Stop();
        _cinematicPlayer.Visible = false;
        _cinematicPlayer.Modulate = Colors.White;
        _videoVignette.Visible = false;
        _activeVideoResPath = null;
    }

    private void OnCinematicFinished()
    {
        if (_cinematicPlayer is null || !IsInstanceValid(_cinematicPlayer) || !_cinematicPlayer.Visible)
        {
            return;
        }

        Texture2D? lastTex = _cinematicPlayer.GetVideoTexture();
        Image? img = lastTex?.GetImage();
        if (img is not null && !img.IsEmpty() && _cinematicHoldFrame is not null && IsInstanceValid(_cinematicHoldFrame))
        {
            if (_cinematicFadeTween is not null && IsInstanceValid(_cinematicFadeTween))
            {
                _cinematicFadeTween.Kill();
            }
            _cinematicFadeTween = null;

            if (_cinematicHoldTween is not null && IsInstanceValid(_cinematicHoldTween))
            {
                _cinematicHoldTween.Kill();
            }

            _cinematicHoldFrame.Texture = ImageTexture.CreateFromImage(img);
            _cinematicHoldFrame.Scale = Vector2.One;
            _cinematicHoldFrame.PivotOffset = _cinematicHoldFrame.Size * 0.5f;
            _cinematicHoldFrame.Visible = true;

            _cinematicPlayer.Visible = false;
            _cinematicPlayer.Modulate = Colors.White;
            if (_videoVignette is not null && IsInstanceValid(_videoVignette))
            {
                _videoVignette.Visible = true;
            }

            _cinematicHoldTween = CreateTween();
            _cinematicHoldTween.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
            _cinematicHoldTween.TweenProperty(_cinematicHoldFrame, "scale", new Vector2(1.04f, 1.04f), 12.0f);
            return;
        }

        if (_cinematicFadeTween is not null && IsInstanceValid(_cinematicFadeTween))
        {
            _cinematicFadeTween.Kill();
        }

        _cinematicFadeTween = CreateTween();
        _cinematicFadeTween.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        _cinematicFadeTween.TweenProperty(_cinematicPlayer, "modulate", new Color(1f, 1f, 1f, 0f), 1.0f);
        _cinematicFadeTween.TweenCallback(Callable.From(() =>
        {
            if (_cinematicPlayer is not null && IsInstanceValid(_cinematicPlayer) && !_cinematicPlayer.IsPlaying())
            {
                _cinematicPlayer.Visible = false;
                _cinematicPlayer.Modulate = Colors.White;
                if (_videoVignette is not null && IsInstanceValid(_videoVignette))
                {
                    _videoVignette.Visible = false;
                }
            }
        }));
    }

    private static string? ResolveSlideCinematicPath(string storyId, int slideIndex, int beatIndex, StoryIllustrationKind kind)
    {
        static bool Exists(string resPath) =>
            ResourceLoader.Exists(resPath) ||
            System.IO.File.Exists(ProjectSettings.GlobalizePath(resPath)) ||
            FileAccess.FileExists(resPath);

        for (int b = beatIndex; b >= 0; b--)
        {
            string beatSpecific = $"res://Assets/Cinematics/{storyId}_s{slideIndex}_b{b}.ogv";
            if (Exists(beatSpecific))
            {
                return beatSpecific;
            }

            if (string.Equals(storyId, NordicStoryCatalog.PrologueStoryId, StringComparison.Ordinal))
            {
                string prologueBeatPath = $"res://Assets/Cinematics/prologue_s{slideIndex}_b{b}.ogv";
                if (Exists(prologueBeatPath))
                {
                    return prologueBeatPath;
                }
            }
        }

        string storySpecific = $"res://Assets/Cinematics/{storyId}_s{slideIndex}.ogv";
        if (Exists(storySpecific))
        {
            return storySpecific;
        }

        if (string.Equals(storyId, NordicStoryCatalog.PrologueStoryId, StringComparison.Ordinal))
        {
            string prologuePath = $"res://Assets/Cinematics/prologue_s{slideIndex}.ogv";
            if (Exists(prologuePath))
            {
                return prologuePath;
            }
        }

        string illuStem = kind switch
        {
            StoryIllustrationKind.PermafrostExcavation => "story_permafrost_excavation",
            StoryIllustrationKind.RoutamuuriWall => "story_routamuuri_wall",
            StoryIllustrationKind.RovakylaHearth => "story_rovakyla_village",
            StoryIllustrationKind.KorvatunturiTrapper => "story_korvatunturi_trapper",
            StoryIllustrationKind.FrozenInarinlampi => "story_frozen_inarinlampi",
            StoryIllustrationKind.SevenSeitaStones => "story_seven_seita",
            StoryIllustrationKind.VikingDrakkar => "story_viking_drakkar",
            StoryIllustrationKind.RuskaBirchWolves => "story_ruska_wolves",
            StoryIllustrationKind.KainuuWatchtower => "story_kainuu_watchtower",
            StoryIllustrationKind.KontioBearWoods => "story_kontio_bear_woods",
            StoryIllustrationKind.KultajokiGoldCamp => "story_kultajoki_gold_camp",
            StoryIllustrationKind.KultajokiBanditAmbush => "story_kultajoki_bandit_ambush",
            StoryIllustrationKind.PillagerStockade => "story_pillager_stockade",
            StoryIllustrationKind.PillagerAmbush => "story_pillager_ambush",
            StoryIllustrationKind.PillagerCourtyard => "story_pillager_courtyard",
            _ => "story_rovakyla_village"
        };
        string illuPath = $"res://Assets/Cinematics/{illuStem}.ogv";
        return Exists(illuPath) ? illuPath : null;
    }

    private void StartStoryMusicIfAvailable(string storyId)
    {
        if (_musicPlayer is null || RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        float vol = NordicAudioService.Instance?.MasterVolume ?? 0.76f;
        if (vol <= 0.02f)
        {
            return;
        }

        string[] candidates =
        {
            $"res://Assets/Audio/Music/{storyId}.mp3",
            $"res://Assets/Audio/Music/{storyId}.ogg",
            "res://Assets/Audio/Music/music_prologue_theme.mp3",
            "res://Assets/Audio/Music/music_prologue_theme.ogg",
            "res://Assets/Audio/Music/music_prologue_theme.wav"
        };

        foreach (string resPath in candidates)
        {
            string absPath = ProjectSettings.GlobalizePath(resPath);
            AudioStream? stream = null;
            if (resPath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(absPath))
            {
                try
                {
                    byte[] bytes = System.IO.File.ReadAllBytes(absPath);
                    if (bytes.Length > 128)
                    {
                        stream = new AudioStreamMP3 { Data = bytes, Loop = true };
                    }
                }
                catch
                {
                    // Fallback below
                }
            }
            if (stream is null && resPath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) && FileAccess.FileExists(resPath))
            {
                try
                {
                    byte[] bytes = FileAccess.GetFileAsBytes(resPath);
                    if (bytes.Length > 128)
                    {
                        stream = new AudioStreamMP3 { Data = bytes, Loop = true };
                    }
                }
                catch
                {
                    // Fallback below
                }
            }
            if (stream is null && ResourceLoader.Exists(resPath))
            {
                stream = GD.Load<AudioStream>(resPath);
            }

            if (stream is not null)
            {
                _musicPlayer.Stop();
                _musicPlayer.Stream = stream;
                _musicPlayer.VolumeDb = Mathf.LinearToDb(Mathf.Clamp(vol * 0.42f, 0.01f, 1.0f));
                _musicPlayer.Play();
                return;
            }
        }
    }

    private void StopTtsSafe()
    {
        if (_narrationPlayer is not null && _narrationPlayer.Playing)
        {
            _narrationPlayer.Stop();
        }

        if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            DisplayServer.TtsStop();
        }
        catch
        {
            // Safe no-op
        }
    }

    private void BuildLayout()
    {
        // Full-bleed painted Lapland concept-art backdrop (clicking anywhere advances subtitle/scene!)
        _backdrop = new StoryCinematicBackdrop
        {
            MouseFilter = MouseFilterEnum.Stop
        };
        _backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _backdrop.GuiInput += @ev =>
        {
            if (@ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                AdvanceBeatOrSlide(manualClick: true);
                _backdrop.AcceptEvent();
            }
        };
        AddChild(_backdrop);

        _cinematicHoldFrame = new TextureRect
        {
            Name = "CinematicHoldFrame",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _cinematicHoldFrame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_cinematicHoldFrame);

        _cinematicPlayer = new VideoStreamPlayer
        {
            Name = "CinematicVideoPlayer",
            Expand = true,
            Loop = false,
            VolumeDb = -10.0f,
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Always
        };
        _cinematicPlayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _cinematicPlayer.Finished += OnCinematicFinished;
        AddChild(_cinematicPlayer);

        _videoVignette = new StoryCinemaVignetteOverlay
        {
            Name = "CinematicVideoVignette",
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _videoVignette.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_videoVignette);

        _narrationPlayer = new AudioStreamPlayer
        {
            Name = "StudioStorytellerVoice",
            ProcessMode = ProcessModeEnum.Always
        };
        AddChild(_narrationPlayer);

        _musicPlayer = new AudioStreamPlayer
        {
            Name = "StoryMusicPlayer",
            VolumeDb = -14.0f,
            ProcessMode = ProcessModeEnum.Always
        };
        AddChild(_musicPlayer);

        // Top subtle header bar (Story Title + Narrator Toggle + Skip)
        var topMargin = new MarginContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        topMargin.SetAnchorsPreset(LayoutPreset.TopWide);
        topMargin.OffsetBottom = 68f;
        topMargin.AddThemeConstantOverride("margin_left", 36);
        topMargin.AddThemeConstantOverride("margin_right", 36);
        topMargin.AddThemeConstantOverride("margin_top", 18);
        AddChild(topMargin);

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 12);
        topMargin.AddChild(topRow);

        _titleLabel = UiThemeHelper.CreateStyledLabel("THE ROUTAMUURI", new Color(0.92f, 0.84f, 0.62f, 0.92f), 15);
        _titleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        topRow.AddChild(_titleLabel);

        _voiceToggleButton = new Button
        {
            Text = "[Voice ON] Narrator: ON",
            CustomMinimumSize = new Vector2(142f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(_voiceToggleButton, fontSize: 12);
        _voiceToggleButton.Pressed += () =>
        {
            _voiceEnabled = !_voiceEnabled;
            _voiceToggleButton.Text = _voiceEnabled ? "[Voice ON] Narrator: ON" : "[Voice OFF] Narrator: OFF";
            if (!_voiceEnabled)
            {
                StopTtsSafe();
            }
            else if (_subtitleBeats.Count > 0)
            {
                SpeakBeatIfEnabled(_subtitleBeats[Math.Clamp(_beatIndex, 0, _subtitleBeats.Count - 1)]);
            }
        };
        topRow.AddChild(_voiceToggleButton);

        var skipBtn = new Button
        {
            Text = "Skip Story [Esc]",
            CustomMinimumSize = new Vector2(138f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(skipBtn, fontSize: 12);
        skipBtn.Pressed += StopNarrationAndClose;
        topRow.AddChild(skipBtn);

        // Bottom Cinematic Movie Subtitle Overlay + Controls
        var bottomMargin = new MarginContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        bottomMargin.SetAnchorsPreset(LayoutPreset.BottomWide);
        bottomMargin.OffsetTop = -235f;
        bottomMargin.OffsetBottom = 0f;
        bottomMargin.AddThemeConstantOverride("margin_left", 140);
        bottomMargin.AddThemeConstantOverride("margin_right", 140);
        bottomMargin.AddThemeConstantOverride("margin_bottom", 24);
        AddChild(bottomMargin);

        var bottomVBox = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = MouseFilterEnum.Ignore
        };
        bottomVBox.AddThemeConstantOverride("separation", 10);
        bottomMargin.AddChild(bottomVBox);

        _chapterBadgeLabel = UiThemeHelper.CreateStyledLabel("I. THE DAY WINTER BROKE", UiThemeHelper.GoldAccent, 14);
        _chapterBadgeLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _chapterBadgeLabel.AddThemeColorOverride("font_outline_color", new Color(0.02f, 0.02f, 0.04f, 0.98f));
        _chapterBadgeLabel.AddThemeConstantOverride("outline_size", 6);
        bottomVBox.AddChild(_chapterBadgeLabel);

        // Movie-style crisp outlined subtitle text directly over the painted winter art!
        _subtitleTextLabel = new Label
        {
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(0f, 68f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _subtitleTextLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.96f, 0.90f, 1.0f));
        _subtitleTextLabel.AddThemeColorOverride("font_outline_color", new Color(0.02f, 0.025f, 0.04f, 0.98f));
        _subtitleTextLabel.AddThemeConstantOverride("outline_size", 9);
        _subtitleTextLabel.AddThemeFontSizeOverride("font_size", 22);
        bottomVBox.AddChild(_subtitleTextLabel);

        _beatProgressBar = new ProgressBar
        {
            ShowPercentage = false,
            MinValue = 0.0,
            MaxValue = 1.0,
            Value = 0.0,
            CustomMinimumSize = new Vector2(420f, 4f),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore
        };
        UiThemeHelper.ApplyProgressBarTheme(_beatProgressBar, UiThemeHelper.GoldAccent, new Color(1f, 1f, 1f, 0.12f), new Color(0f, 0f, 0f, 0f), 2);
        bottomVBox.AddChild(_beatProgressBar);

        var navRow = new HBoxContainer();
        navRow.AddThemeConstantOverride("separation", 14);
        bottomVBox.AddChild(navRow);

        _prevButton = new Button
        {
            Text = "← Previous",
            CustomMinimumSize = new Vector2(118f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(_prevButton, fontSize: 13);
        _prevButton.Pressed += () =>
        {
            StopTtsSafe();
            if (_beatIndex > 0)
            {
                _beatIndex--;
                StartCurrentSubtitleBeat();
            }
            else if (_slideIndex > 0)
            {
                _slideIndex--;
                StartSlide();
            }
        };
        navRow.AddChild(_prevButton);

        _pageIndicatorLabel = UiThemeHelper.CreateStyledLabel("", new Color(0.76f, 0.78f, 0.82f, 0.88f), 12);
        _pageIndicatorLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _pageIndicatorLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _pageIndicatorLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
        _pageIndicatorLabel.AddThemeConstantOverride("outline_size", 4);
        navRow.AddChild(_pageIndicatorLabel);

        _nextButton = new Button
        {
            Text = "Next  →",
            CustomMinimumSize = new Vector2(148f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(_nextButton, isPrimary: true, fontSize: 14);
        _nextButton.Pressed += () => AdvanceBeatOrSlide(manualClick: true);
        navRow.AddChild(_nextButton);
    }
}

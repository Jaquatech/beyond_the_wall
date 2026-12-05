using System;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Procedural Nordic woodcut &amp; silhouette illustration canvas rendered for static story panels.
/// Zero external image files required — draws crisp layered winter fells, aurora, antlers, cabins, and rune-walls.
/// </summary>
internal sealed partial class StoryIllustrationCanvas : Control
{
    public StoryIllustrationKind Kind { get; set; } = StoryIllustrationKind.RoutamuuriWall;

    public override void _Draw()
    {
        Vector2 sz = Size;
        if (sz.X <= 16f || sz.Y <= 16f)
        {
            return;
        }

        // 1. Deep Arctic Night Sky + Aurora Ribbon
        DrawRect(new Rect2(Vector2.Zero, sz), new Color(0.03f, 0.045f, 0.075f, 1f), true);
        DrawRect(new Rect2(0f, 0f, sz.X, sz.Y * 0.55f), new Color(0.05f, 0.08f, 0.13f, 0.75f), true);

        Color auroraCol = Kind switch
        {
            StoryIllustrationKind.PermafrostExcavation or StoryIllustrationKind.KorvatunturiTrapper => new Color(0.82f, 0.24f, 0.22f, 0.22f),
            StoryIllustrationKind.RovakylaHearth => new Color(0.92f, 0.62f, 0.24f, 0.18f),
            _ => new Color(0.24f, 0.82f, 0.76f, 0.22f)
        };

        for (int band = 0; band < 3; band++)
        {
            float yBase = sz.Y * (0.16f + band * 0.08f);
            Vector2 prev = new(0f, yBase);
            for (int seg = 1; seg <= 20; seg++)
            {
                float x = (seg / 20f) * sz.X;
                float y = yBase + MathF.Sin(seg * 0.55f + band * 1.4f) * 16f;
                Vector2 cur = new(x, y);
                DrawLine(prev, cur, auroraCol, 14f - band * 3f, true);
                prev = cur;
            }
        }

        // Crisp winter stars
        var rng = new Random(107 + (int)Kind * 31);
        for (int s = 0; s < 38; s++)
        {
            var sp = new Vector2((float)rng.NextDouble() * sz.X, (float)rng.NextDouble() * sz.Y * 0.58f);
            DrawCircle(sp, s % 5 == 0 ? 1.8f : 1.1f, new Color(0.92f, 0.96f, 1.0f, 0.65f));
        }

        // Distant Lapland Fell Ridge
        Vector2[] farFell =
        {
            new(0f, sz.Y * 0.68f),
            new(sz.X * 0.22f, sz.Y * 0.44f),
            new(sz.X * 0.48f, sz.Y * 0.56f),
            new(sz.X * 0.76f, sz.Y * 0.38f),
            new(sz.X, sz.Y * 0.58f),
            new(sz.X, sz.Y),
            new(0f, sz.Y)
        };
        DrawColoredPolygon(farFell, new Color(0.09f, 0.12f, 0.17f, 1f));

        // Snowy foreground ground plane
        DrawRect(new Rect2(0f, sz.Y * 0.68f, sz.X, sz.Y * 0.32f), new Color(0.76f, 0.82f, 0.89f, 1f), true);
        DrawRect(new Rect2(0f, sz.Y * 0.80f, sz.X, sz.Y * 0.20f), new Color(0.62f, 0.69f, 0.78f, 1f), true);

        // Scene-specific woodcut focal artwork
        switch (Kind)
        {
            case StoryIllustrationKind.RoutamuuriWall:
                DrawRoutamuuriScene(sz);
                break;
            case StoryIllustrationKind.PermafrostExcavation:
                DrawExcavationScene(sz);
                break;
            case StoryIllustrationKind.RovakylaHearth:
                DrawRovakylaCabinScene(sz);
                break;
            case StoryIllustrationKind.KorvatunturiTrapper:
                DrawTrapperSleighScene(sz);
                break;
            case StoryIllustrationKind.FrozenInarinlampi:
                DrawFrozenLakeScene(sz);
                break;
            case StoryIllustrationKind.SevenSeitaStones:
                DrawSeitaStonesScene(sz);
                break;
        }

        // Pine tree silhouettes framing left & right edges
        DrawSpruceSilhouette(new Vector2(sz.X * 0.07f, sz.Y * 0.86f), 46f);
        DrawSpruceSilhouette(new Vector2(sz.X * 0.13f, sz.Y * 0.90f), 34f);
        DrawSpruceSilhouette(new Vector2(sz.X * 0.92f, sz.Y * 0.88f), 48f);

        // Crisp bronze woodcut border
        DrawRect(new Rect2(Vector2.Zero, sz), UiThemeHelper.BronzeBorder, false, 2.0f);
    }

    private void DrawRoutamuuriScene(Vector2 sz)
    {
        // Colossal black stone wall across horizon + glowing cyan Iron Gate + crooked road sign
        DrawRect(new Rect2(0f, sz.Y * 0.44f, sz.X, sz.Y * 0.25f), new Color(0.07f, 0.08f, 0.10f), true);
        for (int b = 0; b < 14; b++)
        {
            DrawRect(new Rect2(b * (sz.X / 14f) + 4f, sz.Y * 0.41f, (sz.X / 14f) - 8f, sz.Y * 0.04f), new Color(0.07f, 0.08f, 0.10f), true);
        }

        // Glowing Gate Archway
        Rect2 gate = new(sz.X * 0.44f, sz.Y * 0.49f, sz.X * 0.12f, sz.Y * 0.20f);
        DrawRect(gate, new Color(0.04f, 0.05f, 0.07f), true);
        DrawRect(gate, new Color(0.36f, 0.90f, 1.0f), false, 2.2f);
        DrawLine(new Vector2(sz.X * 0.50f, gate.Position.Y), new Vector2(sz.X * 0.50f, gate.End.Y), new Color(0.36f, 0.90f, 1.0f), 2.0f);

        // Winding gravel road & crooked wooden signpost in snow
        Vector2[] road =
        {
            new(sz.X * 0.46f, sz.Y * 0.69f),
            new(sz.X * 0.54f, sz.Y * 0.69f),
            new(sz.X * 0.64f, sz.Y),
            new(sz.X * 0.36f, sz.Y)
        };
        DrawColoredPolygon(road, new Color(0.32f, 0.26f, 0.20f));
        DrawLine(new Vector2(sz.X * 0.65f, sz.Y * 0.88f), new Vector2(sz.X * 0.66f, sz.Y * 0.72f), new Color(0.16f, 0.12f, 0.09f), 4f);
        DrawRect(new Rect2(sz.X * 0.62f, sz.Y * 0.73f, 38f, 12f), new Color(0.28f, 0.20f, 0.13f), true);
        DrawCircle(new Vector2(sz.X * 0.675f, sz.Y * 0.76f), 4.2f, new Color(1.0f, 0.82f, 0.32f));
    }

    private void DrawExcavationScene(Vector2 sz)
    {
        // Deep blasted permafrost pit with giant ancient antlers jutting out of the ice
        Vector2[] pit =
        {
            new(sz.X * 0.22f, sz.Y * 0.68f),
            new(sz.X * 0.78f, sz.Y * 0.68f),
            new(sz.X * 0.64f, sz.Y * 0.94f),
            new(sz.X * 0.36f, sz.Y * 0.94f)
        };
        DrawColoredPolygon(pit, new Color(0.06f, 0.09f, 0.14f));

        Vector2 root = new(sz.X * 0.50f, sz.Y * 0.86f);
        Color hornCol = new(0.88f, 0.82f, 0.68f);
        DrawLine(root, root + new Vector2(-68f, -78f), hornCol, 5.5f, true);
        DrawLine(root + new Vector2(-38f, -44f), root + new Vector2(-76f, -36f), hornCol, 3.8f, true);
        DrawLine(root + new Vector2(-52f, -60f), root + new Vector2(-42f, -96f), hornCol, 3.8f, true);

        DrawLine(root, root + new Vector2(68f, -78f), hornCol, 5.5f, true);
        DrawLine(root + new Vector2(38f, -44f), root + new Vector2(76f, -36f), hornCol, 3.8f, true);
        DrawLine(root + new Vector2(52f, -60f), root + new Vector2(42f, -96f), hornCol, 3.8f, true);

        // Two glowing red eyes down in the sawdust & ice
        DrawCircle(root + new Vector2(-11f, -10f), 3.4f, new Color(1.0f, 0.24f, 0.20f));
        DrawCircle(root + new Vector2(11f, -10f), 3.4f, new Color(1.0f, 0.24f, 0.20f));
    }

    private void DrawRovakylaCabinScene(Vector2 sz)
    {
        // Snow-roofed timber cabin with warm lit windows + wolf eyes in the dark trees
        Rect2 cabin = new(sz.X * 0.34f, sz.Y * 0.54f, sz.X * 0.26f, sz.Y * 0.22f);
        DrawRect(cabin, new Color(0.22f, 0.14f, 0.09f), true);
        Vector2[] roof =
        {
            new(cabin.Position.X - 14f, cabin.Position.Y + 4f),
            new(cabin.Position.X + cabin.Size.X * 0.5f, cabin.Position.Y - 34f),
            new(cabin.End.X + 14f, cabin.Position.Y + 4f)
        };
        DrawColoredPolygon(roof, new Color(0.92f, 0.95f, 0.99f));

        // Glowing hearth windows
        DrawRect(new Rect2(cabin.Position.X + 22f, cabin.Position.Y + 18f, 26f, 22f), new Color(1.0f, 0.78f, 0.32f), true);
        DrawRect(new Rect2(cabin.End.X - 48f, cabin.Position.Y + 18f, 26f, 22f), new Color(1.0f, 0.78f, 0.32f), true);

        // Glowing amber wolf eyes peering from the right snowbank
        for (int w = 0; w < 3; w++)
        {
            Vector2 wp = new(sz.X * (0.74f + w * 0.06f), sz.Y * (0.74f + (w % 2) * 0.04f));
            DrawCircle(wp, 2.4f, new Color(1.0f, 0.68f, 0.16f));
            DrawCircle(wp + new Vector2(5.5f, 0f), 2.4f, new Color(1.0f, 0.68f, 0.16f));
        }
    }

    private void DrawTrapperSleighScene(Vector2 sz)
    {
        // Overturned red sleigh + iron cage bars + proud white reindeer Valkko + golden sleigh-bells
        Vector2 sc = new(sz.X * 0.38f, sz.Y * 0.78f);
        DrawRect(new Rect2(sc - new Vector2(54f, 24f), new Vector2(108f, 36f)), new Color(0.62f, 0.13f, 0.14f), true);
        for (int bar = -42; bar <= 42; bar += 14)
        {
            DrawLine(sc + new Vector2(bar, -52f), sc + new Vector2(bar, -24f), new Color(0.22f, 0.24f, 0.28f), 2.5f);
        }
        DrawLine(sc + new Vector2(-46f, -52f), sc + new Vector2(46f, -52f), new Color(0.22f, 0.24f, 0.28f), 3f);

        // Brass sleigh-bells gleaming in the snow
        DrawCircle(sc + new Vector2(72f, 12f), 6.5f, new Color(1.0f, 0.84f, 0.26f));
        DrawCircle(sc + new Vector2(88f, 16f), 5.5f, new Color(1.0f, 0.84f, 0.26f));

        // White Reindeer Valkko silhouette on right
        Vector2 rc = new(sz.X * 0.68f, sz.Y * 0.74f);
        Color whiteFur = new(0.95f, 0.96f, 0.98f);
        DrawRect(new Rect2(rc - new Vector2(28f, 12f), new Vector2(56f, 22f)), whiteFur, true);
        DrawLine(rc + new Vector2(-22f, 10f), rc + new Vector2(-24f, 38f), whiteFur, 4.5f);
        DrawLine(rc + new Vector2(22f, 10f), rc + new Vector2(24f, 38f), whiteFur, 4.5f);
        DrawLine(rc + new Vector2(-24f, -8f), rc + new Vector2(-36f, -34f), whiteFur, 8f);
        DrawCircle(rc + new Vector2(-42f, -36f), 9f, whiteFur);
        DrawLine(rc + new Vector2(-38f, -44f), rc + new Vector2(-22f, -68f), new Color(0.88f, 0.82f, 0.68f), 3f);
        DrawLine(rc + new Vector2(-38f, -44f), rc + new Vector2(-52f, -64f), new Color(0.88f, 0.82f, 0.68f), 3f);
    }

    private void DrawFrozenLakeScene(Vector2 sz)
    {
        // Shimmering blue ice oval + wooden pier + frozen net posts
        Rect2 lake = new(sz.X * 0.18f, sz.Y * 0.72f, sz.X * 0.64f, sz.Y * 0.20f);
        DrawRect(lake, new Color(0.46f, 0.74f, 0.90f), true);
        DrawRect(new Rect2(sz.X * 0.60f, sz.Y * 0.74f, sz.X * 0.22f, 10f), new Color(0.28f, 0.20f, 0.14f), true);
        DrawCircle(new Vector2(sz.X * 0.61f, sz.Y * 0.68f), 5.0f, new Color(1.0f, 0.80f, 0.32f));
        DrawLine(new Vector2(sz.X * 0.61f, sz.Y * 0.68f), new Vector2(sz.X * 0.61f, sz.Y * 0.76f), new Color(0.22f, 0.16f, 0.11f), 3f);
    }

    private void DrawSeitaStonesScene(Vector2 sz)
    {
        // Seven jagged monoliths with glowing cyan runes
        for (int i = 0; i < 7; i++)
        {
            float x = sz.X * (0.22f + i * 0.093f);
            float h = (i == 3 ? 74f : 48f + (i % 2) * 14f);
            float y = sz.Y * 0.78f;
            DrawRect(new Rect2(x - 10f, y - h, 20f, h), new Color(0.14f, 0.16f, 0.20f), true);
            DrawLine(new Vector2(x, y - h + 14f), new Vector2(x, y - 14f), new Color(0.32f, 0.90f, 1.0f), 2.5f);
        }
    }

    private void DrawSpruceSilhouette(Vector2 basePos, float height)
    {
        Color darkPine = new(0.05f, 0.08f, 0.09f);
        for (int tier = 0; tier < 3; tier++)
        {
            float yBot = basePos.Y - tier * (height * 0.28f);
            float yTop = yBot - height * 0.45f;
            float halfW = (height * 0.34f) * (1f - tier * 0.22f);
            DrawColoredPolygon(new[]
            {
                new Vector2(basePos.X, yTop),
                new Vector2(basePos.X + halfW, yBot),
                new Vector2(basePos.X - halfW, yBot)
            }, darkPine);
        }
    }
}

/// <summary>
/// Full-screen static illustrated storyboard modal presenting dark-humored Finnish Lapland tales
/// (Prologue on Character Creation + Frontier Side Stories on Quest Acceptance or from the Journal).
/// </summary>
public partial class StoryScreenOverlay : Control
{
    public event Action? Closed;

    private Label _titleLabel = null!;
    private Label _subtitleLabel = null!;
    private StoryIllustrationCanvas _illustration = null!;
    private Label _chapterLabel = null!;
    private Label _bodyLabel = null!;
    private Label _pageIndicatorLabel = null!;
    private Button _prevButton = null!;
    private Button _nextButton = null!;

    private NordicStoryDefinition? _activeStory;
    private int _slideIndex;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        BuildLayout();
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
                OnNextOrFinishPressed();
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode is Key.Left or Key.A && _slideIndex > 0)
            {
                _slideIndex--;
                RefreshSlide();
                GetViewport().SetInputAsHandled();
            }
        }
    }

    public void OpenStory(NordicStoryDefinition story)
    {
        _activeStory = story;
        _slideIndex = 0;
        RefreshSlide();
    }

    private void RefreshSlide()
    {
        if (_activeStory is null || _activeStory.Slides.Count == 0 || _titleLabel is null)
        {
            return;
        }

        _slideIndex = Math.Clamp(_slideIndex, 0, _activeStory.Slides.Count - 1);
        NordicStorySlide slide = _activeStory.Slides[_slideIndex];
        int total = _activeStory.Slides.Count;

        _titleLabel.Text = _activeStory.Title;
        _subtitleLabel.Text = _activeStory.Subtitle;
        _illustration.Kind = slide.Illustration;
        _illustration.QueueRedraw();

        _chapterLabel.Text = slide.ChapterCaption;
        _bodyLabel.Text = slide.BodyText;
        _pageIndicatorLabel.Text = $"Panel {_slideIndex + 1} of {total}   •   [Space / →] Next   •   [Esc] Skip";

        _prevButton.Disabled = _slideIndex <= 0;
        bool isLast = _slideIndex >= total - 1;
        _nextButton.Text = isLast ? "Enter the Cold  ✓" : "Next Panel  →";
        UiThemeHelper.ApplyButtonTheme(_nextButton, isPrimary: true, fontSize: 15);
    }

    private void OnNextOrFinishPressed()
    {
        if (_activeStory is null)
        {
            Closed?.Invoke();
            return;
        }

        NordicAudioService.Play(NordicSfxKind.FrostWind, 0.55f);
        if (_slideIndex < _activeStory.Slides.Count - 1)
        {
            _slideIndex++;
            RefreshSlide();
        }
        else
        {
            Closed?.Invoke();
        }
    }

    private void BuildLayout()
    {
        var scrim = new ColorRect
        {
            Color = new Color(0.015f, 0.02f, 0.03f, 0.94f),
            MouseFilter = MouseFilterEnum.Stop
        };
        scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(scrim);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var frame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(860f, 610f)
        };
        frame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 2, 6, 28, 22));
        center.AddChild(frame);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 12);
        frame.AddChild(vbox);

        // Header
        var topRow = new HBoxContainer();
        vbox.AddChild(topRow);

        var titleStack = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titleStack.AddThemeConstantOverride("separation", 2);
        topRow.AddChild(titleStack);

        _titleLabel = UiThemeHelper.CreateSectionHeader("TALE OF THE ROUTAMUURI", 20);
        titleStack.AddChild(_titleLabel);

        _subtitleLabel = UiThemeHelper.CreateStyledLabel("", UiThemeHelper.MutedText, 13);
        titleStack.AddChild(_subtitleLabel);

        var skipBtn = new Button { Text = "Skip Story [Esc]" };
        UiThemeHelper.ApplyButtonTheme(skipBtn, fontSize: 13);
        skipBtn.Pressed += () => Closed?.Invoke();
        topRow.AddChild(skipBtn);

        vbox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        // Procedural Woodcut Story Illustration Frame
        _illustration = new StoryIllustrationCanvas
        {
            CustomMinimumSize = new Vector2(800f, 248f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        vbox.AddChild(_illustration);

        // Story Caption & Deadpan Narrative Box
        var textCard = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 165f)
        };
        textCard.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, UiThemeHelper.BronzeBorder, 1, 4, 18, 14));
        vbox.AddChild(textCard);

        var textVBox = new VBoxContainer();
        textVBox.AddThemeConstantOverride("separation", 8);
        textCard.AddChild(textVBox);

        _chapterLabel = UiThemeHelper.CreateStyledLabel("CHAPTER I", UiThemeHelper.GoldAccent, 15);
        textVBox.AddChild(_chapterLabel);

        _bodyLabel = UiThemeHelper.CreateStyledLabel("", UiThemeHelper.ParchmentText, 15, wrap: true);
        _bodyLabel.SizeFlagsVertical = SizeFlags.ExpandFill;
        textVBox.AddChild(_bodyLabel);

        // Footer Navigation
        var navRow = new HBoxContainer();
        navRow.AddThemeConstantOverride("separation", 12);
        vbox.AddChild(navRow);

        _prevButton = new Button
        {
            Text = "← Previous",
            CustomMinimumSize = new Vector2(130f, 40f)
        };
        UiThemeHelper.ApplyButtonTheme(_prevButton, fontSize: 14);
        _prevButton.Pressed += () =>
        {
            if (_slideIndex > 0)
            {
                _slideIndex--;
                RefreshSlide();
            }
        };
        navRow.AddChild(_prevButton);

        _pageIndicatorLabel = UiThemeHelper.CreateStyledLabel("Panel 1 of 4", UiThemeHelper.MutedText, 13);
        _pageIndicatorLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _pageIndicatorLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        navRow.AddChild(_pageIndicatorLabel);

        _nextButton = new Button
        {
            Text = "Next Panel  →",
            CustomMinimumSize = new Vector2(175f, 40f)
        };
        UiThemeHelper.ApplyButtonTheme(_nextButton, isPrimary: true, fontSize: 15);
        _nextButton.Pressed += OnNextOrFinishPressed;
        navRow.AddChild(_nextButton);
    }
}

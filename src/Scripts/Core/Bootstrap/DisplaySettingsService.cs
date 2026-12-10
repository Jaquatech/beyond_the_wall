using System;
using Godot;

namespace BeyondTheWall.Core.Bootstrap;

/// <summary>
/// Manages display mode (Windowed / Borderless / Fullscreen) and standard resolution presets
/// from 3440x1440 down to 1280x720 across Windows and macOS.
/// </summary>
public static class DisplaySettingsService
{
    public readonly record struct ResolutionPreset(int Width, int Height, string Label);

    public static readonly ResolutionPreset[] StandardResolutions =
    {
        new(3440, 1440, "3440 × 1440 (21:9 UWQHD)"),
        new(2560, 1440, "2560 × 1440 (16:9 QHD)"),
        new(2560, 1080, "2560 × 1080 (21:9 UWFHD)"),
        new(1920, 1200, "1920 × 1200 (16:10 WUXGA)"),
        new(1920, 1080, "1920 × 1080 (16:9 Full HD)"),
        new(1600, 900, "1600 × 900 (16:9 HD+)"),
        new(1366, 768, "1366 × 768 (16:9 HD)"),
        new(1280, 800, "1280 × 800 (16:10)"),
        new(1280, 720, "1280 × 720 (16:9 720p)")
    };

    public static string ActiveDisplayMode { get; private set; } = "Windowed";
    public static int ActiveWidth { get; private set; } = 1920;
    public static int ActiveHeight { get; private set; } = 1080;

    public static string NormalizeDisplayMode(string? mode)
    {
        if (string.Equals(mode, "Borderless", StringComparison.OrdinalIgnoreCase))
        {
            return "Borderless";
        }

        if (string.Equals(mode, "Fullscreen", StringComparison.OrdinalIgnoreCase))
        {
            return "Fullscreen";
        }

        return "Windowed";
    }

    public static int FindClosestResolutionIndex(int width, int height)
    {
        for (int i = 0; i < StandardResolutions.Length; i++)
        {
            if (StandardResolutions[i].Width == width && StandardResolutions[i].Height == height)
            {
                return i;
            }
        }

        int bestIdx = 4; // 1920x1080 default
        long bestScore = long.MaxValue;
        for (int i = 0; i < StandardResolutions.Length; i++)
        {
            long dw = StandardResolutions[i].Width - width;
            long dh = StandardResolutions[i].Height - height;
            long score = dw * dw + dh * dh;
            if (score < bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }

        return bestIdx;
    }

    public static void ApplyDisplaySettings(Viewport? viewport, string? displayMode, int width, int height)
    {
        ActiveDisplayMode = NormalizeDisplayMode(displayMode);
        ActiveWidth = Math.Clamp(width, 1280, 3440);
        ActiveHeight = Math.Clamp(height, 720, 1440);

        if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (viewport is Window win)
        {
            win.ContentScaleAspect = Window.ContentScaleAspectEnum.Expand;
        }

        if (string.Equals(ActiveDisplayMode, "Windowed", StringComparison.Ordinal))
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, false);

            int screen = DisplayServer.WindowGetCurrentScreen();
            Vector2I screenSize = DisplayServer.ScreenGetSize(screen);
            int targetW = screenSize.X > 0 ? Math.Min(ActiveWidth, screenSize.X) : ActiveWidth;
            int targetH = screenSize.Y > 0 ? Math.Min(ActiveHeight, screenSize.Y) : ActiveHeight;
            DisplayServer.WindowSetSize(new Vector2I(targetW, targetH));

            Rect2I usable = DisplayServer.ScreenGetUsableRect(screen);
            if (usable.Size.X > 0 && usable.Size.Y > 0)
            {
                int posX = Math.Max(usable.Position.X, usable.Position.X + (usable.Size.X - targetW) / 2);
                int posY = Math.Max(usable.Position.Y, usable.Position.Y + (usable.Size.Y - targetH) / 2);
                DisplayServer.WindowSetPosition(new Vector2I(posX, posY));
            }

            if (viewport is not null)
            {
                viewport.Scaling3DScale = OS.HasFeature("macos") ? 0.60f : 1.0f;
            }
        }
        else
        {
            DisplayServer.WindowMode targetMode =
                string.Equals(ActiveDisplayMode, "Fullscreen", StringComparison.Ordinal) && !OS.HasFeature("macos")
                    ? DisplayServer.WindowMode.ExclusiveFullscreen
                    : DisplayServer.WindowMode.Fullscreen;
            DisplayServer.WindowSetMode(targetMode);

            if (viewport is not null)
            {
                int screen = DisplayServer.WindowGetCurrentScreen();
                Vector2I screenSize = DisplayServer.ScreenGetSize(screen);
                float scale = screenSize.Y > 0
                    ? Mathf.Clamp((float)ActiveHeight / screenSize.Y, 0.45f, 1.0f)
                    : 1.0f;
                if (OS.HasFeature("macos"))
                {
                    scale = Math.Min(scale, 0.60f);
                }
                viewport.Scaling3DScale = scale;
            }
        }
    }
}

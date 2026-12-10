namespace BeyondTheWall.Core.Models;

/// <summary>
/// Persisted global graphics, camera, world, and audio preferences stored in <c>user_settings.json</c>.
/// </summary>
public sealed class UserSettingsConfig
{
    public string DisplayMode { get; set; } = "Windowed";
    public int ResolutionWidth { get; set; } = 1920;
    public int ResolutionHeight { get; set; } = 1080;
    public string DetailPreset { get; set; } = "Balanced";
    public string LightingMode { get; set; } = "AutoCycle";
    public float UsvaMistIntensity { get; set; } = 1.25f;
    public bool CombatCameraAssistEnabled { get; set; } = true;
    public float MouseSensitivityMultiplier { get; set; } = 1.0f;
    public float MasterVolume { get; set; } = 0.76f;
    public float MusicVolume { get; set; } = 1.0f;
    public float SfxVolume { get; set; } = 1.0f;
}

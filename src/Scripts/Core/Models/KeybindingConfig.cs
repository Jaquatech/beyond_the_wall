using System;
using System.Collections.Generic;

namespace BeyondTheWall.Core.Models;

/// <summary>
/// Represents a single keyboard key or mouse button binding serialized to <c>keybindings.json</c>.
/// </summary>
public sealed class KeybindingEntry
{
    /// <summary>
    /// Binding device kind: <c>"Key"</c> (Godot <c>Key</c> enum) or <c>"Mouse"</c> (Godot <c>MouseButton</c> enum).
    /// </summary>
    public string Kind { get; set; } = "Key";

    /// <summary>
    /// Raw Godot <see cref="Godot.Key"/> or <see cref="Godot.MouseButton"/> integer value.
    /// </summary>
    public long Code { get; set; }
}

/// <summary>
/// Persisted player keyboard/mouse keybindings stored globally in <c>keybindings.json</c>.
/// </summary>
public sealed class KeybindingConfig
{
    public const int CurrentVersion = 1;

    public int SchemaVersion { get; set; } = CurrentVersion;

    public DateTime LastSavedUtc { get; set; } = DateTime.UtcNow;

    public Dictionary<string, KeybindingEntry> Bindings { get; set; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Sanitizes loaded JSON data by ensuring dictionary initialization and stripping invalid entries.
    /// </summary>
    public void Normalize()
    {
        if (SchemaVersion < 1)
        {
            SchemaVersion = CurrentVersion;
        }

        if (Bindings is null)
        {
            Bindings = new Dictionary<string, KeybindingEntry>(StringComparer.Ordinal);
            return;
        }

        var cleaned = new Dictionary<string, KeybindingEntry>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, KeybindingEntry> kv in Bindings)
        {
            if (string.IsNullOrWhiteSpace(kv.Key) || kv.Value is null || kv.Value.Code <= 0)
            {
                continue;
            }

            string normalizedKind = string.Equals(kv.Value.Kind, "Mouse", StringComparison.OrdinalIgnoreCase)
                ? "Mouse"
                : string.Equals(kv.Value.Kind, "Key", StringComparison.OrdinalIgnoreCase)
                    ? "Key"
                    : string.Empty;
            if (string.IsNullOrEmpty(normalizedKind))
            {
                continue;
            }

            cleaned[kv.Key] = new KeybindingEntry
            {
                Kind = normalizedKind,
                Code = kv.Value.Code
            };
        }

        Bindings = cleaned;
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using BeyondTheWall.Core.Models;
using Godot;

namespace BeyondTheWall.Core.Save;

/// <summary>
/// Autoload singleton managing atomic character save persistence, backup recovery, and schema migration
/// strictly outside the game install directory.
/// </summary>
public partial class SaveManager : Node
{
    private const string SaveFilePrefix = "character_";
    private const string StashFilePrefix = "stash_";
    private const string LootFilterFileName = "loot_filter";
    private const string KeybindingsFileName = "keybindings";
    private const string UserSettingsFileName = "user_settings";
    private const string PrimaryExtension = ".json";
    private const string BackupExtension = ".bak";
    private const string TempExtension = ".tmp";
    private const string StartingZoneId = "lapland_frontier";
    private const int StartingPotionCount = 10;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _ioLock = new();
    private readonly string _defaultSaveDirectory = Path.Combine(
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
        "BeyondTheWall",
        "Saves");

    private string? _customSaveDirectory;

    /// <summary>
    /// Active singleton instance registered in <see cref="_EnterTree"/>.
    /// </summary>
    public static SaveManager? Instance { get; private set; }

    /// <summary>
    /// Registers the singleton instance when entering the scene tree.
    /// </summary>
    public override void _EnterTree()
    {
        if (Instance is not null && Instance != this)
        {
            GD.PushWarning("[SaveManager] Duplicate SaveManager instance detected; keeping existing Instance.");
            return;
        }

        Instance = this;
    }

    /// <summary>
    /// Clears the singleton reference when exiting the scene tree.
    /// </summary>
    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Returns the active root directory used for character save files.
    /// </summary>
    public string GetSaveDirectoryPath()
    {
        return _customSaveDirectory ?? _defaultSaveDirectory;
    }

    /// <summary>
    /// Overrides the save directory path for automated tests (such as <c>--self-test</c>)
    /// so real player saves are never touched.
    /// </summary>
    /// <param name="customPath">Absolute or relative directory path to use for saves.</param>
    public void SetCustomSaveDirectoryForTesting(string customPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customPath);
        _customSaveDirectory = Path.GetFullPath(customPath);
    }

    /// <summary>
    /// Atomically persists a character save using a <c>.tmp</c> -&gt; <c>.bak</c> -&gt; <c>.json</c> write sequence.
    /// </summary>
    /// <param name="data">Character save data to serialize and persist.</param>
    public void SaveCharacter(CharacterSaveData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.CharacterId == Guid.Empty)
        {
            throw new ArgumentException("CharacterId must not be Guid.Empty.", nameof(data));
        }

        MigrateIfNeeded(data);
        data.LastSavedUtc = DateTime.UtcNow;

        string json = JsonSerializer.Serialize(data, SerializerOptions);

        lock (_ioLock)
        {
            string directory = GetSaveDirectoryPath();
            Directory.CreateDirectory(directory);

            string jsonPath = BuildSaveFilePath(directory, data.CharacterId, PrimaryExtension);
            string backupPath = BuildSaveFilePath(directory, data.CharacterId, BackupExtension);
            string tempPath = BuildSaveFilePath(directory, data.CharacterId, TempExtension);

            try
            {
                using (var stream = new FileStream(tempPath, FileMode.Create, System.IO.FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(json);
                    writer.Flush();
                    stream.Flush(flushToDisk: true);
                }

                if (File.Exists(jsonPath))
                {
                    File.Move(jsonPath, backupPath, overwrite: true);
                }

                File.Move(tempPath, jsonPath, overwrite: true);
            }
            catch
            {
                TryDeleteFile(tempPath);
                throw;
            }
        }
    }

    /// <summary>
    /// Loads a character save by ID, automatically recovering from the <c>.bak</c> file if the primary
    /// <c>.json</c> file is missing or corrupted, and applies any needed schema migrations.
    /// </summary>
    /// <param name="id">Unique identifier of the character to load.</param>
    /// <returns>The loaded and migrated save data, or <see langword="null"/> if no valid save exists.</returns>
    public CharacterSaveData? LoadCharacter(Guid id)
    {
        if (id == Guid.Empty)
        {
            return null;
        }

        lock (_ioLock)
        {
            string directory = GetSaveDirectoryPath();
            string jsonPath = BuildSaveFilePath(directory, id, PrimaryExtension);
            string backupPath = BuildSaveFilePath(directory, id, BackupExtension);

            if (TryReadSaveFile(jsonPath, out CharacterSaveData? primaryData) && primaryData is not null)
            {
                return MigrateIfNeeded(primaryData);
            }

            if (File.Exists(jsonPath))
            {
                GD.PushWarning($"[SaveManager] Primary save '{jsonPath}' is corrupted or unreadable; attempting backup recovery.");
            }

            if (TryReadSaveFile(backupPath, out CharacterSaveData? backupData) && backupData is not null)
            {
                MigrateIfNeeded(backupData);
                TryRestoreBackupToPrimary(directory, id, backupPath, jsonPath);
                GD.Print($"[SaveManager] Recovered character '{id}' from backup '{backupPath}'.");
                return backupData;
            }

            return null;
        }
    }

    /// <summary>
    /// Lists all valid character saves in the active save directory, ordered by most recently saved first.
    /// </summary>
    /// <returns>A list of loaded and migrated <see cref="CharacterSaveData"/> entries.</returns>
    public List<CharacterSaveData> ListCharacters()
    {
        lock (_ioLock)
        {
            string directory = GetSaveDirectoryPath();
            if (!Directory.Exists(directory))
            {
                return new List<CharacterSaveData>();
            }

            var discoveredIds = new HashSet<Guid>();
            CollectIdsFromPattern(directory, $"{SaveFilePrefix}*{PrimaryExtension}", discoveredIds);
            CollectIdsFromPattern(directory, $"{SaveFilePrefix}*{BackupExtension}", discoveredIds);

            var results = new List<CharacterSaveData>();
            foreach (Guid id in discoveredIds)
            {
                CharacterSaveData? loaded = LoadCharacter(id);
                if (loaded is not null)
                {
                    results.Add(loaded);
                }
            }

            return results
                .OrderByDescending(static c => c.LastSavedUtc)
                .ToList();
        }
    }

    /// <summary>
    /// Deletes all save artifacts (<c>.json</c>, <c>.bak</c>, <c>.tmp</c>) for the specified character.
    /// </summary>
    /// <param name="id">Unique identifier of the character to delete.</param>
    /// <returns><see langword="true"/> if at least one save file existed and was deleted; otherwise <see langword="false"/>.</returns>
    public bool DeleteCharacter(Guid id)
    {
        if (id == Guid.Empty)
        {
            return false;
        }

        lock (_ioLock)
        {
            string directory = GetSaveDirectoryPath();
            string jsonPath = BuildSaveFilePath(directory, id, PrimaryExtension);
            string backupPath = BuildSaveFilePath(directory, id, BackupExtension);
            string tempPath = BuildSaveFilePath(directory, id, TempExtension);

            bool deletedAny = false;
            deletedAny |= TryDeleteFile(jsonPath);
            deletedAny |= TryDeleteFile(backupPath);
            deletedAny |= TryDeleteFile(tempPath);
            return deletedAny;
        }
    }

    /// <summary>
    /// Loads the class-shared Rovakylä Town Storage Strongbox (<c>stash_warrior.json</c> or <c>stash_sorcerer.json</c>),
    /// creating a normalized default 10-tab strongbox (with Tab 1 unlocked) if none exists on disk yet.
    /// </summary>
    public TownStashSaveData LoadTownStash(CharacterClassType classType)
    {
        lock (_ioLock)
        {
            string directory = GetSaveDirectoryPath();
            string jsonPath = BuildStashFilePath(directory, classType, PrimaryExtension);
            string backupPath = BuildStashFilePath(directory, classType, BackupExtension);

            if (TryReadStashFile(jsonPath, out TownStashSaveData? primaryStash) && primaryStash is not null)
            {
                primaryStash.ClassType = classType;
                primaryStash.Normalize();
                return primaryStash;
            }

            if (TryReadStashFile(backupPath, out TownStashSaveData? backupStash) && backupStash is not null)
            {
                backupStash.ClassType = classType;
                backupStash.Normalize();
                return backupStash;
            }

            var fresh = new TownStashSaveData
            {
                ClassType = classType,
                UnlockedTabCount = 1
            };
            fresh.Normalize();
            return fresh;
        }
    }

    /// <summary>
    /// Atomically persists the class-shared Rovakylä Town Storage Strongbox using a <c>.tmp</c> -&gt; <c>.bak</c> -&gt; <c>.json</c> swap.
    /// </summary>
    public void SaveTownStash(TownStashSaveData stash)
    {
        ArgumentNullException.ThrowIfNull(stash);
        stash.Normalize();
        stash.LastSavedUtc = DateTime.UtcNow;

        string json = JsonSerializer.Serialize(stash, SerializerOptions);

        lock (_ioLock)
        {
            string directory = GetSaveDirectoryPath();
            Directory.CreateDirectory(directory);

            string jsonPath = BuildStashFilePath(directory, stash.ClassType, PrimaryExtension);
            string backupPath = BuildStashFilePath(directory, stash.ClassType, BackupExtension);
            string tempPath = BuildStashFilePath(directory, stash.ClassType, TempExtension);

            WriteAtomicJsonFile(jsonPath, backupPath, tempPath, json);
        }
    }

    /// <summary>
    /// Loads the global player-configured Loot Filter rules (falling back to backup or an empty disabled config).
    /// </summary>
    public LootFilterConfig LoadLootFilter()
    {
        lock (_ioLock)
        {
            string directory = GetSaveDirectoryPath();
            string jsonPath = BuildLootFilterFilePath(directory, PrimaryExtension);
            string backupPath = BuildLootFilterFilePath(directory, BackupExtension);

            if (TryReadJsonFile(jsonPath, out LootFilterConfig? primary) && primary is not null)
            {
                primary.Normalize();
                return primary;
            }

            if (TryReadJsonFile(backupPath, out LootFilterConfig? backup) && backup is not null)
            {
                backup.Normalize();
                return backup;
            }

            var fresh = new LootFilterConfig();
            fresh.Normalize();
            return fresh;
        }
    }

    /// <summary>
    /// Atomically persists the global player-configured Loot Filter rules.
    /// </summary>
    public void SaveLootFilter(LootFilterConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Normalize();
        config.LastSavedUtc = DateTime.UtcNow;

        string json = JsonSerializer.Serialize(config, SerializerOptions);

        lock (_ioLock)
        {
            string directory = GetSaveDirectoryPath();
            Directory.CreateDirectory(directory);

            string jsonPath = BuildLootFilterFilePath(directory, PrimaryExtension);
            string backupPath = BuildLootFilterFilePath(directory, BackupExtension);
            string tempPath = BuildLootFilterFilePath(directory, TempExtension);

            WriteAtomicJsonFile(jsonPath, backupPath, tempPath, json);
        }
    }

    /// <summary>
    /// Loads global player keyboard/mouse keybindings (or returns an empty default config if none exist yet).
    /// </summary>
    public KeybindingConfig LoadKeybindings()
    {
        lock (_ioLock)
        {
            string directory = GetSaveDirectoryPath();
            string jsonPath = BuildKeybindingsFilePath(directory, PrimaryExtension);
            string backupPath = BuildKeybindingsFilePath(directory, BackupExtension);

            if (TryReadJsonFile(jsonPath, out KeybindingConfig? primary) && primary is not null)
            {
                primary.Normalize();
                return primary;
            }

            if (TryReadJsonFile(backupPath, out KeybindingConfig? backup) && backup is not null)
            {
                backup.Normalize();
                return backup;
            }

            var fresh = new KeybindingConfig();
            fresh.Normalize();
            return fresh;
        }
    }

    /// <summary>
    /// Atomically persists global player keyboard/mouse keybindings.
    /// </summary>
    public void SaveKeybindings(KeybindingConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Normalize();
        config.LastSavedUtc = DateTime.UtcNow;

        string json = JsonSerializer.Serialize(config, SerializerOptions);

        lock (_ioLock)
        {
            string directory = GetSaveDirectoryPath();
            Directory.CreateDirectory(directory);

            string jsonPath = BuildKeybindingsFilePath(directory, PrimaryExtension);
            string backupPath = BuildKeybindingsFilePath(directory, BackupExtension);
            string tempPath = BuildKeybindingsFilePath(directory, TempExtension);

            WriteAtomicJsonFile(jsonPath, backupPath, tempPath, json);
        }
    }

    /// <summary>
    /// Loads global user graphics, camera, world, and audio preferences (or returns defaults if none exist yet).
    /// </summary>
    public UserSettingsConfig LoadUserSettings()
    {
        lock (_ioLock)
        {
            string directory = GetSaveDirectoryPath();
            string jsonPath = BuildUserSettingsFilePath(directory, PrimaryExtension);
            string backupPath = BuildUserSettingsFilePath(directory, BackupExtension);

            if (TryReadJsonFile(jsonPath, out UserSettingsConfig? primary) && primary is not null)
            {
                return primary;
            }

            if (TryReadJsonFile(backupPath, out UserSettingsConfig? backup) && backup is not null)
            {
                return backup;
            }

            return new UserSettingsConfig();
        }
    }

    /// <summary>
    /// Atomically persists global user graphics, camera, world, and audio preferences.
    /// </summary>
    public void SaveUserSettings(UserSettingsConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        string json = JsonSerializer.Serialize(config, SerializerOptions);

        lock (_ioLock)
        {
            string directory = GetSaveDirectoryPath();
            Directory.CreateDirectory(directory);

            string jsonPath = BuildUserSettingsFilePath(directory, PrimaryExtension);
            string backupPath = BuildUserSettingsFilePath(directory, BackupExtension);
            string tempPath = BuildUserSettingsFilePath(directory, TempExtension);

            WriteAtomicJsonFile(jsonPath, backupPath, tempPath, json);
        }
    }

    private static void WriteAtomicJsonFile(string jsonPath, string backupPath, string tempPath, string json)
    {
        try
        {
            using (var stream = new FileStream(tempPath, FileMode.Create, System.IO.FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(json);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(jsonPath))
            {
                File.Move(jsonPath, backupPath, overwrite: true);
            }

            File.Move(tempPath, jsonPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    /// <summary>
    /// Creates and persists a new Level 1 character with starter zone access, 3 potions,
    /// empty skill/material dictionaries, and a Common starter weapon equipped in <see cref="EquipmentSlot.MainHand"/>.
    /// </summary>
    /// <param name="name">Display name for the new character.</param>
    /// <param name="classType">Class archetype for the new character.</param>
    /// <returns>The newly initialized and persisted <see cref="CharacterSaveData"/>.</returns>
    public CharacterSaveData CreateNewCharacter(string name, CharacterClassType classType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        ItemData starterWeapon = CreateStarterWeapon(classType);

        var character = new CharacterSaveData
        {
            SchemaVersion = CharacterSaveData.CurrentVersion,
            CharacterId = Guid.NewGuid(),
            CharacterName = name.Trim(),
            ClassType = classType,
            Level = 1,
            Experience = 0,
            Gold = 0,
            PotionCount = StartingPotionCount,
            UnspentSkillPoints = 0,
            UnlockedZones = new List<string> { StartingZoneId },
            GateTrialCompleted = false,
            AllocatedSkillNodes = new Dictionary<string, int>(),
            CraftingMaterials = new Dictionary<string, int>(),
            EquippedItems = new Dictionary<EquipmentSlot, ItemData>
            {
                { EquipmentSlot.MainHand, starterWeapon }
            },
            InventoryItems = new List<ItemData>(),
            LastSavedUtc = DateTime.UtcNow
        };

        SaveCharacter(character);
        return character;
    }

    /// <summary>
    /// Upgrades older save schemas to <see cref="CharacterSaveData.CurrentVersion"/> and normalizes
    /// any missing collections or out-of-range fields so updates never break existing saves.
    /// </summary>
    /// <param name="data">Character save data to inspect and migrate in place.</param>
    /// <returns>The migrated <see cref="CharacterSaveData"/> instance.</returns>
    public CharacterSaveData MigrateIfNeeded(CharacterSaveData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        data.CharacterName ??= string.Empty;
        data.UnlockedZones ??= new List<string>();
        data.AllocatedSkillNodes ??= new Dictionary<string, int>();
        data.CraftingMaterials ??= new Dictionary<string, int>();
        data.EquippedItems ??= new Dictionary<EquipmentSlot, ItemData>();
        data.InventoryItems ??= new List<ItemData>();
        data.UnlockedCraftingRecipeIds ??= new List<string>();
        data.DiscoveredSignpostIds ??= new List<string>();

        if (data.SchemaVersion < 1)
        {
            if (data.UnlockedZones.Count == 0)
            {
                data.UnlockedZones.Add(StartingZoneId);
            }

            data.SchemaVersion = 1;
        }

        // Future schema migrations (v1 -> v2, etc.) should be chained sequentially here.

        data.Level = Math.Clamp(data.Level, 1, 60);
        if (!data.UnlockedZones.Contains(StartingZoneId))
        {
            data.UnlockedZones.Insert(0, StartingZoneId);
        }

        foreach (ItemData item in data.EquippedItems.Values)
        {
            item.Affixes ??= new List<ItemAffix>();
        }

        foreach (ItemData item in data.InventoryItems)
        {
            item.Affixes ??= new List<ItemAffix>();
        }

        data.SchemaVersion = CharacterSaveData.CurrentVersion;
        return data;
    }

    private static ItemData CreateStarterWeapon(CharacterClassType classType)
    {
        return classType switch
        {
            CharacterClassType.Warrior => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "wpn_iron_hatchet_starter",
                DisplayName = "Weathered Lapland Hatchet",
                Rarity = ItemRarity.Common,
                RequiredLevel = 1,
                Slot = EquipmentSlot.MainHand,
                ItemPower = 10,
                BaseStatValue = 12.0f,
                Affixes = new List<ItemAffix>(),
                MythicLoreText = null
            },
            CharacterClassType.Sorcerer => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "wpn_birch_staff_starter",
                DisplayName = "Frost-Carved Birch Staff",
                Rarity = ItemRarity.Common,
                RequiredLevel = 1,
                Slot = EquipmentSlot.MainHand,
                ItemPower = 10,
                BaseStatValue = 12.0f,
                Affixes = new List<ItemAffix>(),
                MythicLoreText = null
            },
            _ => throw new ArgumentOutOfRangeException(nameof(classType), classType, "Unsupported character class.")
        };
    }

    private static string BuildSaveFilePath(string directory, Guid id, string extension)
    {
        return Path.Combine(directory, $"{SaveFilePrefix}{id}{extension}");
    }

    private static string BuildStashFilePath(string directory, CharacterClassType classType, string extension)
    {
        string key = classType == CharacterClassType.Warrior ? "warrior" : "sorcerer";
        return Path.Combine(directory, $"{StashFilePrefix}{key}{extension}");
    }

    private static string BuildLootFilterFilePath(string directory, string extension)
    {
        return Path.Combine(directory, $"{LootFilterFileName}{extension}");
    }

    private static string BuildKeybindingsFilePath(string directory, string extension)
    {
        return Path.Combine(directory, $"{KeybindingsFileName}{extension}");
    }

    private static string BuildUserSettingsFilePath(string directory, string extension)
    {
        return Path.Combine(directory, $"{UserSettingsFileName}{extension}");
    }

    private static bool TryReadJsonFile<T>(string path, out T? parsedOut) where T : class
    {
        parsedOut = null;
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            parsedOut = JsonSerializer.Deserialize<T>(json, SerializerOptions);
            return parsedOut is not null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[SaveManager] Failed to read JSON file '{path}': {ex.Message}");
            return false;
        }
    }

    private static bool TryReadStashFile(string path, out TownStashSaveData? stash)
    {
        stash = null;
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            TownStashSaveData? parsed = JsonSerializer.Deserialize<TownStashSaveData>(json, SerializerOptions);
            if (parsed is null)
            {
                return false;
            }

            stash = parsed;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[SaveManager] Failed to read stash file '{path}': {ex.Message}");
            return false;
        }
    }

    private static void CollectIdsFromPattern(string directory, string searchPattern, HashSet<Guid> target)
    {
        foreach (string filePath in Directory.EnumerateFiles(directory, searchPattern))
        {
            string stem = Path.GetFileNameWithoutExtension(filePath);
            if (!stem.StartsWith(SaveFilePrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            ReadOnlySpan<char> idSpan = stem.AsSpan(SaveFilePrefix.Length);
            if (Guid.TryParse(idSpan, out Guid parsedId) && parsedId != Guid.Empty)
            {
                target.Add(parsedId);
            }
        }
    }

    private static bool TryReadSaveFile(string path, out CharacterSaveData? data)
    {
        data = null;
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            CharacterSaveData? parsed = JsonSerializer.Deserialize<CharacterSaveData>(json, SerializerOptions);
            if (parsed is null || parsed.CharacterId == Guid.Empty)
            {
                return false;
            }

            data = parsed;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[SaveManager] Failed to read save file '{path}': {ex.Message}");
            return false;
        }
    }

    private static void TryRestoreBackupToPrimary(string directory, Guid id, string backupPath, string jsonPath)
    {
        string tempPath = BuildSaveFilePath(directory, id, TempExtension);
        try
        {
            File.Copy(backupPath, tempPath, overwrite: true);
            File.Move(tempPath, jsonPath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[SaveManager] Could not restore backup '{backupPath}' to '{jsonPath}': {ex.Message}");
            TryDeleteFile(tempPath);
        }
    }

    private static bool TryDeleteFile(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[SaveManager] Failed to delete file '{path}': {ex.Message}");
            return false;
        }
    }
}

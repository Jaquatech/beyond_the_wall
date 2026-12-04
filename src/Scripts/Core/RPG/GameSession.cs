using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Contracts;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.Save;
using Godot;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Autoload singleton managing active character progression, vitals, inventory/equipment swaps,
/// skill point allocation, boss HUD tracking, and save synchronization.
/// </summary>
public partial class GameSession : Node
{
    private const int MaxCharacterLevel = 60;
    private const int MaxInventoryCapacity = 48;
    private const float WarriorStartingFury = 25f;
    private const float PotionHealFraction = 0.45f;

    /// <summary>
    /// Active singleton instance registered in <see cref="_EnterTree"/>.
    /// </summary>
    public static GameSession? Instance { get; private set; }

    /// <summary>
    /// Currently loaded character save payload, or <see langword="null"/> before session start.
    /// </summary>
    public CharacterSaveData? ActiveCharacter { get; private set; }

    /// <summary>
    /// Latest computed stat snapshot for <see cref="ActiveCharacter"/>.
    /// </summary>
    public ComputedCharacterStats Stats { get; private set; } = new();

    /// <summary>
    /// Current runtime health points of the player.
    /// </summary>
    public float CurrentHealth { get; private set; }

    /// <summary>
    /// Current runtime resource points (Fury or Mana) of the player.
    /// </summary>
    public float CurrentResource { get; private set; }

    /// <summary>
    /// True while a modal UI overlay (Title, Inventory, Skill Tree, or Forge) is open,
    /// pausing camera mouse capture and combat clicks.
    /// </summary>
    public bool IsUiModalOpen { get; set; }

    /// <summary>
    /// Display name of the currently engaged boss for the top HUD health bar, or empty when none.
    /// </summary>
    public string CurrentBossName { get; private set; } = "";

    /// <summary>
    /// Normalized remaining health ratio (0..1) of the active boss HUD target.
    /// </summary>
    public float CurrentBossHealthRatio { get; private set; }

    /// <summary>
    /// Raised when a character session is initialized via <see cref="StartWithCharacter"/>.
    /// </summary>
    public event Action? SessionStarted;

    /// <summary>
    /// Raised whenever computed stats, vitals, XP, gold, potions, or boss HUD state change.
    /// </summary>
    public event Action? StatsOrVitalsChanged;

    /// <summary>
    /// Raised whenever equipped gear or backpack inventory contents change.
    /// </summary>
    public event Action? InventoryOrEquipmentChanged;

    /// <summary>
    /// Raised whenever skill tree node allocations change.
    /// </summary>
    public event Action? SkillTreeChanged;

    /// <summary>
    /// Raised when a gameplay toast notification should be displayed to the player.
    /// </summary>
    public event Action<string>? NotificationPosted;

    /// <inheritdoc />
    public override void _EnterTree()
    {
        if (Instance is not null && Instance != this)
        {
            GD.PushWarning("[GameSession] Duplicate GameSession instance detected; keeping existing Instance.");
            return;
        }

        Instance = this;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (ActiveCharacter is null)
        {
            return;
        }

        if (Stats.ResourceRegenPerSec > 0f && CurrentResource < Stats.MaxResource)
        {
            float nextResource = Math.Min(Stats.MaxResource, CurrentResource + Stats.ResourceRegenPerSec * (float)delta);
            if (!Mathf.IsEqualApprox(nextResource, CurrentResource))
            {
                CurrentResource = nextResource;
                StatsOrVitalsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Initializes or switches the active gameplay session to <paramref name="character"/>,
    /// granting starter Basic and Core skill ranks if none are allocated yet.
    /// </summary>
    public void StartWithCharacter(CharacterSaveData character)
    {
        ArgumentNullException.ThrowIfNull(character);

        character.AllocatedSkillNodes ??= new Dictionary<string, int>();
        character.CraftingMaterials ??= new Dictionary<string, int>();
        character.EquippedItems ??= new Dictionary<EquipmentSlot, ItemData>();
        character.InventoryItems ??= new List<ItemData>();

        if (character.AllocatedSkillNodes.Count == 0)
        {
            if (character.ClassType == CharacterClassType.Warrior)
            {
                character.AllocatedSkillNodes["war_iron_bash"] = 1;
                character.AllocatedSkillNodes["war_hammer_ancients"] = 1;
            }
            else
            {
                character.AllocatedSkillNodes["sorc_spark_bolt"] = 1;
                character.AllocatedSkillNodes["sorc_chain_lightning"] = 1;
            }
        }

        ActiveCharacter = character;
        Stats = StatCalculator.Recalculate(character);
        CurrentHealth = Stats.MaxHealth;
        CurrentResource = character.ClassType == CharacterClassType.Warrior
            ? Math.Min(Stats.MaxResource, WarriorStartingFury)
            : Stats.MaxResource;

        CurrentBossName = "";
        CurrentBossHealthRatio = 0f;

        SessionStarted?.Invoke();
        StatsOrVitalsChanged?.Invoke();
    }

    /// <summary>
    /// Returns the total experience required to advance from <paramref name="currentLevel"/> to the next level.
    /// Returns <c>0</c> at the level cap (60).
    /// </summary>
    public long GetExperienceForNextLevel(int currentLevel)
    {
        if (currentLevel >= MaxCharacterLevel)
        {
            return 0L;
        }

        int lvl = Math.Max(1, currentLevel);
        return 380L * lvl + 110L * lvl * lvl;
    }

    /// <summary>
    /// Adds experience points to the active character, processing multi-level-ups up to Level 60,
    /// granting +1 skill point per level, restoring vitals, and auto-saving on level-up.
    /// </summary>
    public void GrantExperience(long amount)
    {
        if (ActiveCharacter is null || amount <= 0 || ActiveCharacter.Level >= MaxCharacterLevel)
        {
            return;
        }

        ActiveCharacter.Experience += amount;
        bool leveledUp = false;

        while (ActiveCharacter.Level < MaxCharacterLevel)
        {
            long needed = GetExperienceForNextLevel(ActiveCharacter.Level);
            if (needed <= 0 || ActiveCharacter.Experience < needed)
            {
                break;
            }

            ActiveCharacter.Experience -= needed;
            ActiveCharacter.Level++;
            ActiveCharacter.UnspentSkillPoints++;
            leveledUp = true;
        }

        if (ActiveCharacter.Level >= MaxCharacterLevel)
        {
            ActiveCharacter.Experience = 0;
        }

        if (leveledUp)
        {
            Stats = StatCalculator.Recalculate(ActiveCharacter);
            CurrentHealth = Stats.MaxHealth;
            if (ActiveCharacter.ClassType == CharacterClassType.Sorcerer)
            {
                CurrentResource = Stats.MaxResource;
            }

            PostNotification($"Level Up! Reached Level {ActiveCharacter.Level} (+1 Skill Point).");
            SaveActiveCharacter();
        }

        StatsOrVitalsChanged?.Invoke();
    }

    /// <summary>
    /// Adds gold currency to the active character.
    /// </summary>
    public void AddGold(long amount)
    {
        if (ActiveCharacter is null || amount <= 0)
        {
            return;
        }

        ActiveCharacter.Gold += amount;
        StatsOrVitalsChanged?.Invoke();
    }

    /// <summary>
    /// Adds healing potions to the active character's belt.
    /// </summary>
    public void AddPotions(int count)
    {
        if (ActiveCharacter is null || count <= 0)
        {
            return;
        }

        ActiveCharacter.PotionCount += count;
        StatsOrVitalsChanged?.Invoke();
    }

    /// <summary>
    /// Consumes one healing potion to restore 45% of maximum health if injured.
    /// </summary>
    public bool TryUsePotion()
    {
        if (ActiveCharacter is null || ActiveCharacter.PotionCount <= 0 || CurrentHealth >= Stats.MaxHealth)
        {
            return false;
        }

        ActiveCharacter.PotionCount--;
        float healAmount = Stats.MaxHealth * PotionHealFraction;
        CurrentHealth = Math.Min(Stats.MaxHealth, CurrentHealth + healAmount);

        StatsOrVitalsChanged?.Invoke();
        PostNotification("Used Healing Potion.");
        return true;
    }

    /// <summary>
    /// Attempts to spend <paramref name="amount"/> of the active resource (Fury or Mana).
    /// </summary>
    public bool TrySpendResource(float amount)
    {
        if (ActiveCharacter is null || amount < 0f || CurrentResource < amount)
        {
            return false;
        }

        CurrentResource -= amount;
        StatsOrVitalsChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Restores up to <paramref name="amount"/> of the active resource, clamped to <see cref="ComputedCharacterStats.MaxResource"/>.
    /// </summary>
    public void RestoreResource(float amount)
    {
        if (ActiveCharacter is null || amount <= 0f)
        {
            return;
        }

        CurrentResource = Math.Min(Stats.MaxResource, CurrentResource + amount);
        StatsOrVitalsChanged?.Invoke();
    }

    /// <summary>
    /// Restores up to <paramref name="amount"/> health, clamped to <see cref="ComputedCharacterStats.MaxHealth"/>.
    /// </summary>
    public void Heal(float amount)
    {
        if (ActiveCharacter is null || amount <= 0f)
        {
            return;
        }

        CurrentHealth = Math.Min(Stats.MaxHealth, CurrentHealth + amount);
        StatsOrVitalsChanged?.Invoke();
    }

    /// <summary>
    /// Applies armor and elemental resistance mitigation to <paramref name="damage"/>,
    /// subtracts the resulting damage from <see cref="CurrentHealth"/>, and returns the final damage taken.
    /// </summary>
    public float TakePlayerDamage(DamageInfo damage)
    {
        if (ActiveCharacter is null || damage.RawDamage <= 0f)
        {
            return 0f;
        }

        float mitigation = damage.Element switch
        {
            DamageElement.Physical => Math.Min(
                0.75f,
                Stats.Armor / Math.Max(1f, Stats.Armor + 100f + ActiveCharacter.Level * 10f)),
            DamageElement.Cold => Stats.ColdResistance,
            DamageElement.Lightning => Stats.LightningResistance,
            _ => (Stats.ColdResistance + Stats.LightningResistance) * 0.15f
        };

        float finalDamage = Math.Max(1f, damage.RawDamage * (1f - Math.Clamp(mitigation, 0f, 0.85f)));
        CurrentHealth = Math.Max(0f, CurrentHealth - finalDamage);
        StatsOrVitalsChanged?.Invoke();
        return finalDamage;
    }

    /// <summary>
    /// Places a looted item into the active character's backpack inventory.
    /// </summary>
    public bool TryPickupItem(ItemData item)
    {
        if (ActiveCharacter is null || item is null)
        {
            return false;
        }

        if (ActiveCharacter.InventoryItems.Count >= MaxInventoryCapacity)
        {
            PostNotification("Inventory is full!");
            return false;
        }

        ActiveCharacter.InventoryItems.Add(item);
        InventoryOrEquipmentChanged?.Invoke();
        PostNotification($"Picked up {item.DisplayName}");
        return true;
    }

    /// <summary>
    /// Equips an item from the backpack inventory into its matching <see cref="EquipmentSlot"/>,
    /// swapping any previously equipped item back into the backpack and persisting the change.
    /// </summary>
    public bool TryEquipInventoryItem(Guid instanceId)
    {
        if (ActiveCharacter is null || instanceId == Guid.Empty)
        {
            return false;
        }

        int index = ActiveCharacter.InventoryItems.FindIndex(item => item.InstanceId == instanceId);
        if (index < 0)
        {
            return false;
        }

        ItemData itemToEquip = ActiveCharacter.InventoryItems[index];
        if (itemToEquip.RequiredLevel > ActiveCharacter.Level)
        {
            PostNotification($"Requires Level {itemToEquip.RequiredLevel} to equip {itemToEquip.DisplayName}.");
            return false;
        }

        ActiveCharacter.InventoryItems.RemoveAt(index);

        if (ActiveCharacter.EquippedItems.TryGetValue(itemToEquip.Slot, out ItemData? previousItem) &&
            previousItem is not null)
        {
            ActiveCharacter.InventoryItems.Add(previousItem);
        }

        ActiveCharacter.EquippedItems[itemToEquip.Slot] = itemToEquip;
        RecalculateAndClampVitals();

        InventoryOrEquipmentChanged?.Invoke();
        StatsOrVitalsChanged?.Invoke();
        SaveActiveCharacter();
        return true;
    }

    /// <summary>
    /// Moves the currently equipped item in <paramref name="slot"/> back into the backpack inventory.
    /// </summary>
    public bool TryUnequipSlot(EquipmentSlot slot)
    {
        if (ActiveCharacter is null)
        {
            return false;
        }

        if (!ActiveCharacter.EquippedItems.TryGetValue(slot, out ItemData? equippedItem) || equippedItem is null)
        {
            return false;
        }

        if (ActiveCharacter.InventoryItems.Count >= MaxInventoryCapacity)
        {
            PostNotification("Inventory is full!");
            return false;
        }

        ActiveCharacter.EquippedItems.Remove(slot);
        ActiveCharacter.InventoryItems.Add(equippedItem);
        RecalculateAndClampVitals();

        InventoryOrEquipmentChanged?.Invoke();
        StatsOrVitalsChanged?.Invoke();
        SaveActiveCharacter();
        return true;
    }

    /// <summary>
    /// Spends 1 unspent skill point to raise <paramref name="nodeId"/> by 1 rank if all tree prerequisites pass.
    /// </summary>
    public bool TryAllocateSkillNode(string nodeId)
    {
        if (ActiveCharacter is null)
        {
            return false;
        }

        if (!SkillTreeCatalog.CanAllocateNode(ActiveCharacter, nodeId, out string reason))
        {
            PostNotification(reason);
            return false;
        }

        ActiveCharacter.UnspentSkillPoints--;
        int currentRank = ActiveCharacter.AllocatedSkillNodes.GetValueOrDefault(nodeId, 0);
        ActiveCharacter.AllocatedSkillNodes[nodeId] = currentRank + 1;

        RecalculateAndClampVitals();

        SkillTreeChanged?.Invoke();
        StatsOrVitalsChanged?.Invoke();
        SaveActiveCharacter();
        return true;
    }

    /// <summary>
    /// Returns the currently allocated rank for <paramref name="nodeId"/>, or <c>0</c> if unallocated.
    /// </summary>
    public int GetSkillRank(string nodeId)
    {
        if (ActiveCharacter is null || string.IsNullOrWhiteSpace(nodeId))
        {
            return 0;
        }

        return ActiveCharacter.AllocatedSkillNodes.GetValueOrDefault(nodeId, 0);
    }

    /// <summary>
    /// Sets the active boss target displayed on the top HUD bar.
    /// </summary>
    public void SetBossHudTarget(string bossName, float healthRatio)
    {
        CurrentBossName = bossName ?? string.Empty;
        CurrentBossHealthRatio = Math.Clamp(healthRatio, 0f, 1f);
        StatsOrVitalsChanged?.Invoke();
    }

    /// <summary>
    /// Clears the active boss HUD bar.
    /// </summary>
    public void ClearBossHudTarget()
    {
        if (string.IsNullOrEmpty(CurrentBossName) && CurrentBossHealthRatio <= 0f)
        {
            return;
        }

        CurrentBossName = "";
        CurrentBossHealthRatio = 0f;
        StatsOrVitalsChanged?.Invoke();
    }

    /// <summary>
    /// Emits a toast notification message to HUD listeners.
    /// </summary>
    public void PostNotification(string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            NotificationPosted?.Invoke(text);
        }
    }

    /// <summary>
    /// Persists the currently active character via <see cref="SaveManager.Instance"/>.
    /// </summary>
    public void SaveActiveCharacter()
    {
        if (ActiveCharacter is null)
        {
            return;
        }

        SaveManager.Instance?.SaveCharacter(ActiveCharacter);
    }

    private void RecalculateAndClampVitals()
    {
        if (ActiveCharacter is null)
        {
            return;
        }

        Stats = StatCalculator.Recalculate(ActiveCharacter);
        CurrentHealth = Math.Min(CurrentHealth, Stats.MaxHealth);
        CurrentResource = Math.Min(CurrentResource, Stats.MaxResource);
    }
}

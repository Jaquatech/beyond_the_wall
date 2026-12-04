using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Audio;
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
    private const int MaxDamageLogEntries = 5;
    private const float WarriorStartingFury = 25f;
    private const float PotionHealFraction = 0.45f;
    private const float SisuLastStandCooldownSeconds = 18f;

    private readonly List<DamageLogEntry> _recentHits = new();
    private float _sisuCooldownTimer;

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
    /// True after the player falls in battle until <see cref="RespawnPlayerInTown"/> is triggered.
    /// </summary>
    public bool IsPlayerDead { get; private set; }

    /// <summary>
    /// Enables Sisu Last Stand anti-one-shot health gating when taking a sudden lethal hit from healthy HP.
    /// </summary>
    public bool AllowSisuProtection { get; set; } = true;

    /// <summary>
    /// Details of the most recent player death while awaiting town respawn.
    /// </summary>
    public PlayerDeathReport? LastDeathReport { get; private set; }

    /// <summary>
    /// Raised when the player falls in battle with a full <see cref="PlayerDeathReport"/>.
    /// </summary>
    public event Action<PlayerDeathReport>? PlayerDied;

    /// <summary>
    /// Raised when the player clicks Respawn in Rovakylä Town on the Death Recap screen.
    /// </summary>
    public event Action? PlayerRespawned;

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

        if (_sisuCooldownTimer > 0f)
        {
            _sisuCooldownTimer = Math.Max(0f, _sisuCooldownTimer - (float)delta);
        }

        if (IsPlayerDead)
        {
            return;
        }

        bool vitalsDisplayChanged = false;
        float dt = (float)delta;

        if (Stats.HealthRegenPerSec > 0f && CurrentHealth > 0f && CurrentHealth < Stats.MaxHealth)
        {
            int prevHpInt = Mathf.CeilToInt(CurrentHealth);
            float nextHealth = Math.Min(Stats.MaxHealth, CurrentHealth + Stats.HealthRegenPerSec * dt);
            CurrentHealth = nextHealth;
            if (Mathf.CeilToInt(nextHealth) != prevHpInt || Mathf.IsEqualApprox(nextHealth, Stats.MaxHealth))
            {
                vitalsDisplayChanged = true;
            }
        }

        if (Stats.ResourceRegenPerSec > 0f && CurrentResource < Stats.MaxResource)
        {
            int prevResInt = Mathf.FloorToInt(CurrentResource);
            float nextResource = Math.Min(Stats.MaxResource, CurrentResource + Stats.ResourceRegenPerSec * dt);
            CurrentResource = nextResource;
            if (Mathf.FloorToInt(nextResource) != prevResInt || Mathf.IsEqualApprox(nextResource, Stats.MaxResource))
            {
                vitalsDisplayChanged = true;
            }
        }

        if (vitalsDisplayChanged)
        {
            StatsOrVitalsChanged?.Invoke();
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
            }
            else
            {
                character.AllocatedSkillNodes["sorc_spark_bolt"] = 1;
            }
        }

        ActiveCharacter = character;
        bool repairedItems = LootGenerator.RepairZeroStatItems(character);
        QuestService.EnsureInitialized(character);
        if (repairedItems)
        {
            SaveActiveCharacter();
        }
        Stats = StatCalculator.Recalculate(character);
        CurrentHealth = Stats.MaxHealth;
        CurrentResource = character.ClassType == CharacterClassType.Warrior
            ? Math.Min(Stats.MaxResource, WarriorStartingFury)
            : Stats.MaxResource;

        CurrentBossName = "";
        CurrentBossHealthRatio = 0f;
        IsPlayerDead = false;
        LastDeathReport = null;
        _sisuCooldownTimer = 0f;
        _recentHits.Clear();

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

            NordicAudioService.Play(NordicSfxKind.LevelUpHorn);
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
        if (ActiveCharacter is null || IsPlayerDead || damage.RawDamage <= 0f)
        {
            return 0f;
        }

        int attackerLevel = Math.Max(1, damage.AttackerLevel);
        int levelDisadvantage = Math.Max(0, attackerLevel - ActiveCharacter.Level);
        float resistPierce = levelDisadvantage >= 3
            ? Math.Min(0.45f, (levelDisadvantage - 2) * 0.10f)
            : 0f;

        float mitigation = damage.Element switch
        {
            DamageElement.Physical => Math.Min(
                0.75f,
                Stats.Armor / Math.Max(1f, Stats.Armor + 95f + (attackerLevel * 28f) + (levelDisadvantage * 38f))),
            DamageElement.Cold => Math.Max(0f, Stats.ColdResistance - resistPierce),
            DamageElement.Lightning => Math.Max(0f, Stats.LightningResistance - resistPierce),
            _ => Math.Max(0f, ((Stats.ColdResistance + Stats.LightningResistance) * 0.15f) - resistPierce)
        };

        float clampedMitigation = Math.Clamp(mitigation, 0f, 0.85f);
        float finalDamage = Math.Max(1f, damage.RawDamage * (1f - clampedMitigation));

        // Sisu Last Stand anti-one-shot protection when healthy (>= 60% MaxHealth)
        if (AllowSisuProtection
            && _sisuCooldownTimer <= 0f
            && CurrentHealth >= Stats.MaxHealth * 0.60f
            && finalDamage >= CurrentHealth)
        {
            float floorHp = Math.Max(1f, Stats.MaxHealth * 0.12f);
            finalDamage = Math.Max(1f, CurrentHealth - floorHp);
            _sisuCooldownTimer = SisuLastStandCooldownSeconds;
            PostNotification("⚡ SISU LAST STAND! Survived a lethal blow with 12% Life!");
        }

        string attackerName = (damage.Attacker as IDamageable)?.DisplayName
            ?? damage.Attacker?.Name.ToString()
            ?? "Frontier Hazard";
        string attackName = string.IsNullOrWhiteSpace(damage.AttackName)
            ? $"{damage.Element} Strike"
            : damage.AttackName;

        _recentHits.Add(new DamageLogEntry(
            attackerName,
            attackerLevel,
            attackName,
            damage.Element,
            damage.RawDamage,
            finalDamage,
            clampedMitigation * 100f));
        while (_recentHits.Count > MaxDamageLogEntries)
        {
            _recentHits.RemoveAt(0);
        }

        CurrentHealth = Math.Max(0f, CurrentHealth - finalDamage);
        StatsOrVitalsChanged?.Invoke();

        if (CurrentHealth <= 0f)
        {
            IsPlayerDead = true;
            Vector3 deathPos = BeyondTheWall.Gameplay.Player.PlayerController3D.Instance?.GlobalPosition ?? Vector3.Zero;
            string subZone = BeyondTheWall.Gameplay.World.LaplandWorldBuilder.Instance?.GetSubZoneLabelAt(deathPos) ?? "Lapland Frontier";
            PlayerDeathReport report = BuildDeathReport(
                ActiveCharacter,
                Stats,
                attackerName,
                attackerLevel,
                attackName,
                damage.Element,
                damage.RawDamage,
                finalDamage,
                clampedMitigation * 100f,
                deathPos,
                subZone);
            LastDeathReport = report;
            PlayerDied?.Invoke(report);
        }

        return finalDamage;
    }

    /// <summary>
    /// Revives a fallen hero at full Life in Rovakylä Town after inspecting the Death Recap screen.
    /// </summary>
    public void RespawnPlayerInTown()
    {
        if (ActiveCharacter is null)
        {
            return;
        }

        IsPlayerDead = false;
        LastDeathReport = null;
        _sisuCooldownTimer = 0f;
        _recentHits.Clear();

        CurrentHealth = Stats.MaxHealth;
        CurrentResource = ActiveCharacter.ClassType == CharacterClassType.Warrior
            ? Math.Max(CurrentResource, WarriorStartingFury)
            : Stats.MaxResource;
        ClearBossHudTarget();

        PlayerRespawned?.Invoke();
        StatsOrVitalsChanged?.Invoke();
        SaveActiveCharacter();
    }

    private PlayerDeathReport BuildDeathReport(
        CharacterSaveData character,
        ComputedCharacterStats stats,
        string killerName,
        int killerLevel,
        string attackName,
        DamageElement element,
        float rawDamage,
        float finalDamage,
        float mitigationPercent,
        Vector3 deathPos,
        string subZone)
    {
        int levelDiff = killerLevel - character.Level;
        string cause;
        if (levelDiff >= 4)
        {
            cause = $"{killerName} was {levelDiff} levels above you — Deadly red-con foes deal heavier blows and resist lower-level strikes.";
        }
        else if (element == DamageElement.Cold && stats.ColdResistance < 0.22f)
        {
            cause = $"Piercing Pakkanen (Cold) damage overwhelmed your low Cold Resistance ({stats.ColdResistance * 100f:0}%).";
        }
        else if (element == DamageElement.Physical && mitigationPercent < 22f)
        {
            cause = $"Heavy physical blows broke through light Armor ({mitigationPercent:0}% Physical mitigation).";
        }
        else
        {
            cause = $"Sustained combat pressure from {killerName}'s {attackName} depleted your remaining Life.";
        }

        var tips = new List<string>();
        if (levelDiff >= 3)
        {
            tips.Add($"Hunt even-level foes in earlier Lapland clearings before pushing into Lv {killerLevel} territory");
        }
        if (character.UnspentSkillPoints > 0)
        {
            tips.Add($"spend your {character.UnspentSkillPoints} unspent Skill Point(s) in [K] Skills");
        }
        if (character.EquippedItems.Count < 6)
        {
            tips.Add("equip empty gear slots in [C] Character");
        }
        if (element == DamageElement.Cold && stats.ColdResistance < 0.30f)
        {
            tips.Add("craft Cold Resistance at Rovakylä Forge [F]");
        }
        else
        {
            tips.Add("temper +Max Life or +Armor at Rovakylä Forge [F] and use [R] Potions early");
        }

        string advice = string.Join("; ", tips) + ".";
        if (advice.Length > 1)
        {
            advice = char.ToUpperInvariant(advice[0]) + advice[1..];
        }

        return new PlayerDeathReport
        {
            KillerName = killerName,
            KillerLevel = killerLevel,
            PlayerLevelAtDeath = character.Level,
            KillingAttackName = attackName,
            KillingElement = element,
            KillingRawDamage = rawDamage,
            KillingFinalDamage = finalDamage,
            MitigationPercent = mitigationPercent,
            PlayerMaxHealth = stats.MaxHealth,
            DeathWorldPosition = deathPos,
            DeathSubZoneName = subZone,
            PrimaryCauseSummary = cause,
            SurvivalAdvice = advice,
            RecentHits = new List<DamageLogEntry>(_recentHits)
        };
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
    /// Equips an item from the backpack inventory into its matching <see cref="EquipmentSlot"/>
    /// (allowing any Ring to equip into either <see cref="EquipmentSlot.Ring1"/> or <see cref="EquipmentSlot.Ring2"/>),
    /// swapping any previously equipped item back into the backpack and persisting the change.
    /// </summary>
    public bool TryEquipInventoryItem(Guid instanceId, EquipmentSlot? preferredTargetSlot = null)
    {
        return TryEquipInventoryItem(instanceId, out _, preferredTargetSlot);
    }

    /// <summary>
    /// Equips an item from the backpack inventory and outputs the actual <paramref name="equippedToSlot"/> used.
    /// </summary>
    public bool TryEquipInventoryItem(Guid instanceId, out EquipmentSlot equippedToSlot, EquipmentSlot? preferredTargetSlot = null)
    {
        equippedToSlot = EquipmentSlot.MainHand;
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

        EquipmentSlot targetSlot = ResolveTargetEquipSlot(ActiveCharacter, itemToEquip, preferredTargetSlot);
        itemToEquip.Slot = targetSlot;
        equippedToSlot = targetSlot;

        ActiveCharacter.InventoryItems.RemoveAt(index);

        if (ActiveCharacter.EquippedItems.TryGetValue(targetSlot, out ItemData? previousItem) &&
            previousItem is not null)
        {
            ActiveCharacter.InventoryItems.Add(previousItem);
        }

        ActiveCharacter.EquippedItems[targetSlot] = itemToEquip;
        RecalculateAndClampVitals();

        InventoryOrEquipmentChanged?.Invoke();
        StatsOrVitalsChanged?.Invoke();
        SaveActiveCharacter();
        return true;
    }

    private static EquipmentSlot ResolveTargetEquipSlot(
        CharacterSaveData character,
        ItemData item,
        EquipmentSlot? preferredTargetSlot)
    {
        if (item.Slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2)
        {
            if (preferredTargetSlot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2)
            {
                return preferredTargetSlot.Value;
            }

            bool hasRing1 = character.EquippedItems.TryGetValue(EquipmentSlot.Ring1, out ItemData? r1) && r1 is not null;
            bool hasRing2 = character.EquippedItems.TryGetValue(EquipmentSlot.Ring2, out ItemData? r2) && r2 is not null;

            if (!hasRing1)
            {
                return EquipmentSlot.Ring1;
            }
            if (!hasRing2)
            {
                return EquipmentSlot.Ring2;
            }

            return r2!.ItemPower < r1!.ItemPower ? EquipmentSlot.Ring2 : EquipmentSlot.Ring1;
        }

        return item.Slot;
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

    /// <summary>
    /// Recalculates <see cref="Stats"/> after an equipped item is tempered or upgraded at the Blacksmith Forge.
    /// </summary>
    public void RecalculateStats()
    {
        RecalculateAndClampVitals();
        InventoryOrEquipmentChanged?.Invoke();
        StatsOrVitalsChanged?.Invoke();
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

using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using Godot;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Overhead marker state displayed above a <see cref="NpcDefinition"/> on 3D NPCs, the Minimap, and the World Map.
/// </summary>
public enum NpcQuestMarkerKind
{
    None = 0,
    AvailableQuest = 1,
    InProgress = 2,
    ReadyToTurnIn = 3
}

/// <summary>
/// Runtime quest progression engine operating on <see cref="GameSession.ActiveCharacter"/>:
/// evaluates quest availability, tracks enemy kills and location scouting, awards bespoke items/XP/gold/materials/skill-points,
/// and broadcasts <see cref="QuestsUpdated"/> for HUD, Journal, NPC markers, and Maps.
/// </summary>
public static class QuestService
{
    public static event Action? QuestsUpdated;

    public static void EnsureInitialized(CharacterSaveData character)
    {
        character.ActiveQuestIds ??= new List<string>();
        character.CompletedQuestIds ??= new List<string>();
        character.QuestObjectiveProgress ??= new Dictionary<string, int>();

        // Always start heroes with the overarching Act I Saga quest active!
        if (!character.ActiveQuestIds.Contains("q_trial_of_routamuuri") &&
            !character.CompletedQuestIds.Contains("q_trial_of_routamuuri"))
        {
            character.ActiveQuestIds.Add("q_trial_of_routamuuri");
        }

        // Sync retroactive completion if the character already defeated Vorna earlier
        if (character.GateTrialCompleted && character.ActiveQuestIds.Contains("q_trial_of_routamuuri"))
        {
            SetObjectiveCount(character, "q_trial_of_routamuuri", 1, 1);
        }

        RefreshCompletedSideQuestObjectives(character);

        if (string.IsNullOrWhiteSpace(character.TrackedQuestId) ||
            !character.ActiveQuestIds.Contains(character.TrackedQuestId))
        {
            character.TrackedQuestId = PickDefaultTrackedQuest(character);
        }
    }

    public static bool IsQuestActive(CharacterSaveData character, string questId)
        => character.ActiveQuestIds.Contains(questId);

    public static bool IsQuestCompleted(CharacterSaveData character, string questId)
        => character.CompletedQuestIds.Contains(questId);

    public static bool IsQuestAvailableToAccept(CharacterSaveData character, QuestDefinition quest)
    {
        if (IsQuestActive(character, quest.QuestId) || IsQuestCompleted(character, quest.QuestId))
        {
            return false;
        }

        if (character.Level < quest.MinimumAcceptLevel)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(quest.PrerequisiteQuestId) &&
            !IsQuestCompleted(character, quest.PrerequisiteQuestId))
        {
            return false;
        }

        return true;
    }

    public static bool AreAllObjectivesComplete(CharacterSaveData character, QuestDefinition quest)
    {
        for (int i = 0; i < quest.Objectives.Count; i++)
        {
            if (GetObjectiveProgress(character, quest.QuestId, i) < quest.Objectives[i].RequiredCount)
            {
                return false;
            }
        }
        return true;
    }

    public static int GetObjectiveProgress(CharacterSaveData character, string questId, int objectiveIndex)
    {
        QuestDefinition? q = QuestCatalog.GetQuest(questId);
        if (q is not null && objectiveIndex >= 0 && objectiveIndex < q.Objectives.Count &&
            q.Objectives[objectiveIndex].Kind == QuestObjectiveKind.CompleteAnyQuestsCount)
        {
            int sideDone = CountCompletedSideQuests(character);
            return Math.Min(q.Objectives[objectiveIndex].RequiredCount, sideDone);
        }

        string key = BuildProgressKey(questId, objectiveIndex);
        return character.QuestObjectiveProgress.GetValueOrDefault(key, 0);
    }

    public static bool AcceptQuest(string questId)
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        QuestDefinition? quest = QuestCatalog.GetQuest(questId);
        if (session is null || character is null || quest is null)
        {
            return false;
        }

        if (!IsQuestAvailableToAccept(character, quest))
        {
            return false;
        }

        character.ActiveQuestIds.Add(questId);
        character.TrackedQuestId = questId;
        session.PostNotification($"📜 Quest Accepted: {quest.Title}");
        session.SaveActiveCharacter();
        QuestsUpdated?.Invoke();
        return true;
    }

    public static void SetTrackedQuest(string? questId)
    {
        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        if (character is null)
        {
            return;
        }

        character.TrackedQuestId = questId;
        GameSession.Instance?.SaveActiveCharacter();
        QuestsUpdated?.Invoke();
    }

    public static bool TryTurnInQuest(string questId, out ItemData? awardedItem)
    {
        awardedItem = null;
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        QuestDefinition? quest = QuestCatalog.GetQuest(questId);
        if (session is null || character is null || quest is null)
        {
            return false;
        }

        if (!IsQuestActive(character, questId) || !AreAllObjectivesComplete(character, quest))
        {
            return false;
        }

        character.ActiveQuestIds.Remove(questId);
        if (!character.CompletedQuestIds.Contains(questId))
        {
            character.CompletedQuestIds.Add(questId);
        }

        if (quest.RewardGold > 0)
        {
            session.AddGold(quest.RewardGold);
        }

        if (quest.RewardPotions > 0)
        {
            session.AddPotions(quest.RewardPotions);
        }

        if (quest.RewardSkillPoints > 0)
        {
            character.UnspentSkillPoints += quest.RewardSkillPoints;
        }

        foreach (var mat in quest.RewardMaterials)
        {
            character.CraftingMaterials[mat.Key] = character.CraftingMaterials.GetValueOrDefault(mat.Key, 0) + mat.Value;
        }

        awardedItem = CreateBespokeQuestRewardItem(quest.QuestId, character.ClassType, Math.Max(character.Level, quest.RecommendedLevel));
        if (awardedItem is not null)
        {
            session.TryPickupItem(awardedItem);
        }

        if (quest.RewardXp > 0)
        {
            session.GrantExperience(quest.RewardXp);
        }

        RefreshCompletedSideQuestObjectives(character);

        if (character.TrackedQuestId == questId)
        {
            character.TrackedQuestId = PickDefaultTrackedQuest(character);
        }

        session.PostNotification($"★ Quest Completed: {quest.Title}! (+{quest.RewardXp:N0} XP, +{quest.RewardGold:N0} Gold)");
        session.SaveActiveCharacter();
        QuestsUpdated?.Invoke();
        return true;
    }

    public static void NotifyEnemyKilled(string archetypeName)
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is null || character is null || character.ActiveQuestIds.Count == 0)
        {
            return;
        }

        bool changed = false;
        foreach (string questId in character.ActiveQuestIds.ToArray())
        {
            QuestDefinition? quest = QuestCatalog.GetQuest(questId);
            if (quest is null)
            {
                continue;
            }

            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                QuestObjectiveDefinition obj = quest.Objectives[i];
                if (obj.Kind != QuestObjectiveKind.KillEnemyTarget)
                {
                    continue;
                }

                if (!MatchesEnemyTag(obj.TargetTag, archetypeName))
                {
                    continue;
                }

                int current = GetObjectiveProgress(character, questId, i);
                if (current < obj.RequiredCount)
                {
                    int next = current + 1;
                    SetObjectiveCount(character, questId, i, next);
                    changed = true;

                    if (next == obj.RequiredCount)
                    {
                        if (AreAllObjectivesComplete(character, quest))
                        {
                            NpcDefinition? turnInNpc = QuestCatalog.GetNpc(quest.TurnInNpcId);
                            session.PostNotification($"★ {quest.Title}: Return to {turnInNpc?.DisplayName ?? "Quest Giver"} for your reward!");
                        }
                        else
                        {
                            session.PostNotification($"✓ Objective Complete: {obj.Description}");
                        }
                    }
                }
            }
        }

        if (changed)
        {
            QuestsUpdated?.Invoke();
        }
    }

    public static void CheckPlayerLocationObjectives(Vector3 playerWorldPos)
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is null || character is null || character.ActiveQuestIds.Count == 0)
        {
            return;
        }

        Vector2 playerXZ = new(playerWorldPos.X, playerWorldPos.Z);
        bool changed = false;

        foreach (string questId in character.ActiveQuestIds.ToArray())
        {
            QuestDefinition? quest = QuestCatalog.GetQuest(questId);
            if (quest is null)
            {
                continue;
            }

            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                QuestObjectiveDefinition obj = quest.Objectives[i];
                if (obj.Kind != QuestObjectiveKind.ReachLocation)
                {
                    continue;
                }

                int current = GetObjectiveProgress(character, questId, i);
                if (current >= obj.RequiredCount)
                {
                    continue;
                }

                if (playerXZ.DistanceTo(obj.TargetWorldXZ) <= obj.ReachRadiusMeters)
                {
                    SetObjectiveCount(character, questId, i, obj.RequiredCount);
                    changed = true;
                    if (AreAllObjectivesComplete(character, quest))
                    {
                        NpcDefinition? turnInNpc = QuestCatalog.GetNpc(quest.TurnInNpcId);
                        session.PostNotification($"★ {quest.Title}: Return to {turnInNpc?.DisplayName ?? "Quest Giver"} for your reward!");
                    }
                    else
                    {
                        session.PostNotification($"✓ Discovered: {obj.Description}");
                    }
                }
            }
        }

        if (changed)
        {
            QuestsUpdated?.Invoke();
        }
    }

    public static NpcQuestMarkerKind GetNpcMarkerState(CharacterSaveData? character, string npcId)
    {
        if (character is null)
        {
            return NpcQuestMarkerKind.None;
        }

        bool hasInProgress = false;
        foreach (QuestDefinition q in QuestCatalog.Quests)
        {
            if (q.TurnInNpcId == npcId && IsQuestActive(character, q.QuestId))
            {
                if (AreAllObjectivesComplete(character, q))
                {
                    return NpcQuestMarkerKind.ReadyToTurnIn;
                }
                hasInProgress = true;
            }
        }

        foreach (QuestDefinition q in QuestCatalog.Quests)
        {
            if (q.GiverNpcId == npcId && IsQuestAvailableToAccept(character, q))
            {
                return NpcQuestMarkerKind.AvailableQuest;
            }
        }

        return hasInProgress ? NpcQuestMarkerKind.InProgress : NpcQuestMarkerKind.None;
    }

    /// <summary>
    /// Returns the world <c>(X, Z)</c> guidance target for the currently tracked quest
    /// (pointing to the first incomplete objective, or to the Turn-In NPC once all objectives are complete!).
    /// </summary>
    public static Vector2? GetTrackedQuestGuidanceXZ(CharacterSaveData? character)
    {
        if (character is null || string.IsNullOrWhiteSpace(character.TrackedQuestId))
        {
            return null;
        }

        QuestDefinition? quest = QuestCatalog.GetQuest(character.TrackedQuestId);
        if (quest is null || !IsQuestActive(character, quest.QuestId))
        {
            return null;
        }

        if (AreAllObjectivesComplete(character, quest))
        {
            return QuestCatalog.GetNpc(quest.TurnInNpcId)?.WorldXZ;
        }

        for (int i = 0; i < quest.Objectives.Count; i++)
        {
            if (GetObjectiveProgress(character, quest.QuestId, i) < quest.Objectives[i].RequiredCount)
            {
                return quest.Objectives[i].TargetWorldXZ;
            }
        }

        return QuestCatalog.GetNpc(quest.TurnInNpcId)?.WorldXZ;
    }

    private static bool MatchesEnemyTag(string targetTag, string archetypeName)
    {
        if (string.Equals(targetTag, archetypeName, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(targetTag, "FrontierScavenger", StringComparison.OrdinalIgnoreCase))
        {
            return archetypeName is "RabidTimberWolf" or "OutlawHighwayman";
        }

        return false;
    }

    private static int CountCompletedSideQuests(CharacterSaveData character)
    {
        int count = 0;
        foreach (string id in character.CompletedQuestIds)
        {
            QuestDefinition? q = QuestCatalog.GetQuest(id);
            if (q is not null && !q.IsMainSaga)
            {
                count++;
            }
        }
        return count;
    }

    private static void RefreshCompletedSideQuestObjectives(CharacterSaveData character)
    {
        int sideCount = CountCompletedSideQuests(character);
        if (character.ActiveQuestIds.Contains("q_trial_of_routamuuri"))
        {
            SetObjectiveCount(character, "q_trial_of_routamuuri", 0, Math.Min(2, sideCount));
        }
    }

    private static string? PickDefaultTrackedQuest(CharacterSaveData character)
    {
        // Prefer an active side quest first so new players have an immediate Lv 2 goal, falling back to Main Saga.
        foreach (string id in character.ActiveQuestIds)
        {
            QuestDefinition? q = QuestCatalog.GetQuest(id);
            if (q is not null && !q.IsMainSaga)
            {
                return id;
            }
        }

        return character.ActiveQuestIds.Count > 0 ? character.ActiveQuestIds[0] : null;
    }

    private static string BuildProgressKey(string questId, int index) => $"{questId}:{index}";

    private static void SetObjectiveCount(CharacterSaveData character, string questId, int index, int value)
    {
        character.QuestObjectiveProgress[BuildProgressKey(questId, index)] = value;
    }

    private static ItemData? CreateBespokeQuestRewardItem(string questId, CharacterClassType classType, int level)
    {
        bool isWarrior = classType == CharacterClassType.Warrior;
        int reqLvl = Math.Max(1, Math.Min(level, 20));

        return questId switch
        {
            "q_wolves_of_ruska" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "quest_ilmari_weapon",
                DisplayName = isWarrior ? "Ilmari's Wolf-Bane Maul" : "Ilmari's Rune-Ash Staff",
                Rarity = ItemRarity.Magic,
                RequiredLevel = 1,
                Slot = EquipmentSlot.MainHand,
                ItemPower = 54,
                BaseStatValue = 28f,
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = isWarrior ? "strength" : "intelligence", Value = 8f, Tier = 2 },
                    new() { StatId = "max_health", Value = 32f, Tier = 2 }
                },
                MythicLoreText = "Forged in Rovakylä's hearth-coal for the hero who culled the Ruska wolf-pack."
            },
            "q_frozen_tarn" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "quest_aino_ring",
                DisplayName = "Aino's Frost-Silver Band",
                Rarity = ItemRarity.Magic,
                RequiredLevel = Math.Min(reqLvl, 2),
                Slot = EquipmentSlot.Ring1,
                ItemPower = 64,
                BaseStatValue = 7f,
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "cold_resist", Value = 0.12f, Tier = 2 },
                    new() { StatId = "max_health", Value = 36f, Tier = 2 }
                },
                MythicLoreText = "Heirloom birch-silver ring blessed by Inarinlampi's fisherfolk against unnatural winter."
            },
            "q_bandit_iron" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "quest_kainuu_chest",
                DisplayName = isWarrior ? "Kainuu Bog-Iron Cuirass" : "Kainuu Ward-Woven Robes",
                Rarity = ItemRarity.Legendary,
                RequiredLevel = Math.Min(reqLvl, 5),
                Slot = EquipmentSlot.Chest,
                ItemPower = 115,
                BaseStatValue = 58f,
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "armor", Value = 34f, Tier = 3 },
                    new() { StatId = "max_health", Value = 55f, Tier = 3 },
                    new() { StatId = isWarrior ? "strength" : "intelligence", Value = 12f, Tier = 3 }
                },
                MythicLoreText = "Riveted from reclaimed Kainuu garrison ore meant for the defenders of the Wall."
            },
            "q_kontio_wrath" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "quest_kontio_gloves",
                DisplayName = isWarrior ? "Kontio Star-Claw Gauntlets" : "Kontio Spirit-Fur Wraps",
                Rarity = ItemRarity.Legendary,
                RequiredLevel = Math.Min(reqLvl, 7),
                Slot = EquipmentSlot.Gloves,
                ItemPower = 142,
                BaseStatValue = 44f,
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "crit_chance", Value = 0.06f, Tier = 3 },
                    new() { StatId = "core_skill_damage", Value = 0.14f, Tier = 3 },
                    new() { StatId = "willpower", Value = 12f, Tier = 3 }
                },
                MythicLoreText = "Woven with respect for the Great Bear of Otava's seven stars."
            },
            "q_whispering_seita" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "quest_seita_amulet",
                DisplayName = "Väinämö's Seita Ward",
                Rarity = ItemRarity.Unique,
                RequiredLevel = Math.Min(reqLvl, 10),
                Slot = EquipmentSlot.Amulet,
                ItemPower = 195,
                BaseStatValue = 18f,
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "cold_resist", Value = 0.20f, Tier = 3 },
                    new() { StatId = "lightning_resist", Value = 0.18f, Tier = 3 },
                    new() { StatId = "core_skill_damage", Value = 0.18f, Tier = 3 },
                    new() { StatId = "max_health", Value = 85f, Tier = 3 }
                },
                MythicLoreText = "Seven whispers of stone bound on a silver cord—no curse of Louhi may freeze its bearer's heart."
            },
            "q_trial_of_routamuuri" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "quest_watch_relic",
                DisplayName = "Seal of the Routamuuri Watch",
                Rarity = ItemRarity.Unique,
                RequiredLevel = Math.Min(reqLvl, 15),
                Slot = EquipmentSlot.Relic,
                ItemPower = 260,
                BaseStatValue = 130f,
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "attack_power", Value = 28f, Tier = 3 },
                    new() { StatId = "crit_chance", Value = 0.08f, Tier = 3 },
                    new() { StatId = "crit_damage", Value = 0.28f, Tier = 3 },
                    new() { StatId = "cold_resist", Value = 0.22f, Tier = 3 }
                },
                MythicLoreText = "Stamped in black meteor-iron: 'Proven before Vorna. Permitted to walk Beyond the Wall.'"
            },
            _ => null
        };
    }
}

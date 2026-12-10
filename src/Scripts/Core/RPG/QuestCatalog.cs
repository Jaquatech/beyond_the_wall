using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using Godot;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Supported quest objective mechanics in Act I: The Lapland Frontier.
/// </summary>
public enum QuestObjectiveKind
{
    KillEnemyTarget = 0,
    ReachLocation = 1,
    CompleteAnyQuestsCount = 2
}

/// <summary>
/// Visual costume/role archetype for 3D Frontier Quest NPCs.
/// </summary>
public enum NpcVisualStyle
{
    Blacksmith = 0,
    VillagerFisher = 1,
    BearHunter = 2,
    RunicSeer = 3,
    GateCommander = 4,
    YuleFather = 5
}

/// <summary>
/// Metadata for a 3D quest-giving villager or frontier warden in Lapland.
/// </summary>
public sealed record NpcDefinition(
    string NpcId,
    string DisplayName,
    string RoleTitle,
    string GreetingDialogue,
    Vector2 WorldXZ,
    NpcVisualStyle Style);

/// <summary>
/// Single measurable step within a <see cref="QuestDefinition"/>.
/// </summary>
public sealed record QuestObjectiveDefinition(
    QuestObjectiveKind Kind,
    string Description,
    int RequiredCount,
    string TargetTag,
    Vector2 TargetWorldXZ,
    float ReachRadiusMeters = 28f);

/// <summary>
/// Complete definition of a main or side quest, including dialogue, objectives, and tangible RPG rewards.
/// </summary>
public sealed class QuestDefinition
{
    public required string QuestId { get; init; }
    public required string Title { get; init; }
    public required bool IsMainSaga { get; init; }
    public required int RecommendedLevel { get; init; }
    public required int MinimumAcceptLevel { get; init; }
    public required string GiverNpcId { get; init; }
    public required string TurnInNpcId { get; init; }
    public string? PrerequisiteQuestId { get; init; }

    public required string OfferStoryText { get; init; }
    public required string InProgressReminderText { get; init; }
    public required string TurnInCompletionText { get; init; }

    public required IReadOnlyList<QuestObjectiveDefinition> Objectives { get; init; }

    // Rewards
    public long RewardXp { get; init; }
    public long RewardGold { get; init; }
    public int RewardPotions { get; init; }
    public int RewardSkillPoints { get; init; }
    public IReadOnlyDictionary<string, int> RewardMaterials { get; init; } = new Dictionary<string, int>();
    public string? RewardItemSummary { get; init; }
}

/// <summary>
/// Static catalog of all Frontier NPCs and Act I quests in Lapland (Levels 1–20).
/// </summary>
public static class QuestCatalog
{
    public static IReadOnlyList<NpcDefinition> Npcs { get; } = new List<NpcDefinition>
    {
        new(
            "npc_ilmari",
            "Seppä Ilmari",
            "Master Blacksmith of Rovakylä",
            "My anvil hasn't cooled in three nights, traveler. Between starving wolves in the birch groves and deserters raiding our bog-iron sleds, Rovakylä barely holds together.",
            new Vector2(11.2f, -3.4f),
            NpcVisualStyle.Blacksmith),
        new(
            "npc_aino",
            "Kalastaja Aino",
            "Refugee Fisherwoman of Inarinlampi",
            "Have you seen the western tarn? Black winter froze my nets in a single night, and armed poachers drove me from my lakeside cabin!",
            new Vector2(-15.2f, 8.8f),
            NpcVisualStyle.VillagerFisher),
        new(
            "npc_joulupukki",
            "Ukko Joulupukki",
            "Fell-Trapper of Korvatunturi",
            "Don't give me that look, southerner—I don't make wooden toys. Somebody has to keep the horned things on Korvatunturi locked in iron cages, and last night wolves wrecked my trap-sleigh and ran off with my warning-bells.",
            new Vector2(23.5f, -18.5f),
            NpcVisualStyle.YuleFather),
        new(
            "npc_kauko",
            "Metsästäjä Kauko",
            "Veteran Kontio-Hunter",
            "Tread softly past the ridge, friend. Something leaking south through the Routamuuri has driven the great Kontio bears into a blind blood-rage.",
            new Vector2(-34f, -168f),
            NpcVisualStyle.BearHunter),
        new(
            "npc_vainamo",
            "Tietäjä Väinämö",
            "Keeper of the Old Runes",
            "Even with sightless eyes I see the blue rot creeping across Mustaneva. Louhi's zealots defile the seven Seita stones to weaken the Great Wall's wards!",
            new Vector2(32f, -352f),
            NpcVisualStyle.RunicSeer),
        new(
            "npc_tapio",
            "Portinvartija Tapio",
            "Commander of the Routamuuri Watch",
            "Beyond these iron doors lies cursed Pohjola, where every weakling who falls rises again in Kalma's host. Prove your Sisu against Vorna in the Crucible, and I will unseal the North.",
            new Vector2(14f, -628f),
            NpcVisualStyle.GateCommander),
        new(
            "npc_elder_otso",
            "Kylänvanhin Otso",
            "Rovakylä Town Elder & Rift Lore-Master",
            "Sit by the hearth-embers, Wanderer. Every night the aurora whispers of hidden Lapland hollows—give me 1,000 gold in rune-salt and I will tear open a Challenge Rift tailored to your chosen level.",
            new Vector2(-16.2f, -13.0f),
            NpcVisualStyle.RunicSeer),
        new(
            "npc_kultakaivaja_heikki",
            "Kultakaivaja Heikki",
            "Gold-Prospector of Kultajoki River",
            "Freeze my sluice-boots—every time a man finds honest gold up here, armed claim-jumpers march across the bridge with axes! Help me run Esko's bandits out of the Kultajoki dig and every crate of ore and gems is yours.",
            new Vector2(19.5f, 3.5f),
            NpcVisualStyle.BearHunter)
    };

    public static IReadOnlyList<QuestDefinition> Quests { get; } = new List<QuestDefinition>
    {
        new()
        {
            QuestId = "q_trial_of_routamuuri",
            Title = "The Trial of the Permafrost Gate",
            IsMainSaga = true,
            RecommendedLevel = 20,
            MinimumAcceptLevel = 1,
            GiverNpcId = "npc_tapio",
            TurnInNpcId = "npc_tapio",
            OfferStoryText = "The ancient oath of the Routamuuri forbids opening the Northern Gate until a champion aids the frontier folk and defeats Vorna, the Iron-Antlered Warden in the Gate Crucible.",
            InProgressReminderText = "Help the frontier folk to forge your strength, reach the northern snowfields, and defeat Vorna inside the Gate Crucible.",
            TurnInCompletionText = "By Ukko's thunder—Vorna lies shattered and the runes of the Routamuuri burn gold! Take the Seal of the Watch, champion. Whenever you are ready, the cursed North Beyond the Wall awaits.",
            Objectives = new List<QuestObjectiveDefinition>
            {
                new(QuestObjectiveKind.CompleteAnyQuestsCount, "Help the Frontier Folk (Complete Side Quests)", 2, "any_side_quest", new Vector2(0f, 0f), 30f),
                new(QuestObjectiveKind.KillEnemyTarget, "Defeat Vorna, the Iron-Antlered Warden", 1, "VornaGateWarden", new Vector2(0f, -685f), 35f)
            },
            RewardXp = 6500,
            RewardGold = 2500,
            RewardPotions = 5,
            RewardSkillPoints = 2,
            RewardMaterials = new Dictionary<string, int> { ["heart_of_pohjola"] = 1, ["sampo_shard"] = 2, ["thunder_flint"] = 3 },
            RewardItemSummary = "Unique Relic: Seal of the Routamuuri Watch + ❖ Diagram: Pohjola Sampo-Forged Weapon"
        },
        new()
        {
            QuestId = "q_wolves_of_ruska",
            Title = "Fangs in the Ruska Birch",
            IsMainSaga = false,
            RecommendedLevel = 2,
            MinimumAcceptLevel = 1,
            GiverNpcId = "npc_ilmari",
            TurnInNpcId = "npc_ilmari",
            OfferStoryText = "A pack of rabid timber wolves came down from the eastern fells and tore through our reindeer pens. Follow the east trail into the golden Ruska Birch Grove, scout their den, and cull the pack—I'll forge you a proper weapon in return.",
            InProgressReminderText = "Head east from Rovakylä into the Ruska Birch Grove (+115, -95), scout the boulder den, and cull 6 Rabid Timber Wolves.",
            TurnInCompletionText = "Clean work! The eastern pastures can breathe again. Take these iron scraps from my forge and wield this freshly tempered weapon well.",
            Objectives = new List<QuestObjectiveDefinition>
            {
                new(QuestObjectiveKind.ReachLocation, "Scout the Ruska Birch Wolf Den", 1, "ruska_den", new Vector2(115f, -95f), 28f),
                new(QuestObjectiveKind.KillEnemyTarget, "Slay Rabid Timber Wolves", 6, "RabidTimberWolf", new Vector2(115f, -95f), 40f)
            },
            RewardXp = 360,
            RewardGold = 180,
            RewardPotions = 2,
            RewardMaterials = new Dictionary<string, int> { ["reindeer_hide"] = 5, ["iron_scraps"] = 4, ["rune_dust"] = 2 },
            RewardItemSummary = "Ilmari's Tempered Weapon + ❖ Diagram: Ruska Wolf-Pelt Gloves"
        },
        new()
        {
            QuestId = "q_pillagers_both_flanks",
            Title = "Pillagers on Both Flanks",
            IsMainSaga = false,
            RecommendedLevel = 3,
            MinimumAcceptLevel = 1,
            GiverNpcId = "npc_ilmari",
            TurnInNpcId = "npc_ilmari",
            OfferStoryText = "Bandit pillagers have built timber stockades on both sides of Rovakylä—Länsikallio to the southwest and Itäkorpi to the southeast. Scout both camps, break their outlaw gangs, and clear the southern roads before heading north.",
            InProgressReminderText = "Scout Länsikallio Bandit Stockade (-295, -95) and Itäkorpi Pillager Camp (+295, -85), and defeat 10 Outlaw Highwaymen.",
            TurnInCompletionText = "Both flanks are breathing easier already! With the southern pillagers scattered, our woodcutters can finally haul timber again.",
            Objectives = new List<QuestObjectiveDefinition>
            {
                new(QuestObjectiveKind.ReachLocation, "Scout Länsikallio Bandit Stockade (SW)", 1, "lansikallio_stockade", new Vector2(-295f, -95f), 34f),
                new(QuestObjectiveKind.ReachLocation, "Scout Itäkorpi Pillager Camp (SE)", 1, "itakorpi_camp", new Vector2(295f, -85f), 34f),
                new(QuestObjectiveKind.KillEnemyTarget, "Defeat Outlaw Pillagers", 10, "OutlawHighwayman", new Vector2(-295f, -95f), 45f)
            },
            RewardXp = 540,
            RewardGold = 280,
            RewardPotions = 3,
            RewardMaterials = new Dictionary<string, int> { ["iron_scraps"] = 6, ["reindeer_hide"] = 6, ["silver_gold_ore"] = 2 },
            RewardItemSummary = "280 Gold, 3 Healing Potions & Frontier Smithing Bundle"
        },
        new()
        {
            QuestId = "q_joulupukki_reindeer",
            Title = "The Lost Sleigh-Bells of Korvatunturi",
            IsMainSaga = false,
            RecommendedLevel = 2,
            MinimumAcceptLevel = 1,
            GiverNpcId = "npc_joulupukki",
            TurnInNpcId = "npc_joulupukki",
            OfferStoryText = "Up on Korvatunturi Fell, brass bells aren't for holiday cheer—we hang them on the pit-traps so you hear a ten-foot Pukki chewing through the chains before it reaches your porch. Starving wolves and highwaymen tipped my spare sleigh into a northwest drift. Fetch my bells and clear the scavengers, and you can have Valkko—the meanest white bull-reindeer in Lapland.",
            InProgressReminderText = "Search Joulupukki's Overturned Sleigh off the northwest trail (-44, -92) and drive off 4 Wolves or Outlaw Highwaymen.",
            TurnInCompletionText = "Still got all ten fingers? Impressive. Those brass bells go straight back on the Korvatunturi cages tonight. Take Valkko's reins—press [Z] whenever your boots get tired, hold [Shift] to gallop, and try not to annoy him.",
            Objectives = new List<QuestObjectiveDefinition>
            {
                new(QuestObjectiveKind.ReachLocation, "Recover Bells at Joulupukki's Overturned Sleigh", 1, "joulupukki_sleigh", new Vector2(-44f, -92f), 26f),
                new(QuestObjectiveKind.KillEnemyTarget, "Drive Off Wolves or Highwaymen Near the Trail", 4, "FrontierScavenger", new Vector2(-44f, -92f), 45f)
            },
            RewardXp = 440,
            RewardGold = 210,
            RewardPotions = 2,
            RewardMaterials = new Dictionary<string, int> { ["silver_gold_ore"] = 3, ["ukko_amber"] = 2, ["pakkanen_quartz"] = 1 },
            RewardItemSummary = "▶ Valkko Reindeer Mount ([Z]) + Sleigh-Bell Charm + ❖ Diagram: Storm-Amber Amulet"
        },
        new()
        {
            QuestId = "q_frozen_tarn",
            Title = "Shadows Over Inarinlampi",
            IsMainSaga = false,
            RecommendedLevel = 3,
            MinimumAcceptLevel = 1,
            GiverNpcId = "npc_aino",
            TurnInNpcId = "npc_aino",
            OfferStoryText = "Poachers and scavengers seized my cabin on the western shore of Inarinlampi right after unnatural frost locked the water in ice. Clear the raiders around the frozen tarn and inspect my pier—my grandmother's silver birch ring is yours if you help me.",
            InProgressReminderText = "Follow the western footpath to Inarinlampi Frozen Tarn (-125, -145) and drive off 5 frontier beasts or highwaymen.",
            TurnInCompletionText = "Bless your heart! With those cutthroats gone, I can salvage my nets before deeper winter sets in. Wear this Silver Birch Ring—it wards off the northern chill.",
            Objectives = new List<QuestObjectiveDefinition>
            {
                new(QuestObjectiveKind.ReachLocation, "Inspect Inarinlampi Frozen Tarn", 1, "frozen_tarn", new Vector2(-125f, -145f), 32f),
                new(QuestObjectiveKind.KillEnemyTarget, "Clear Wolves or Highwaymen in the Frontier", 5, "FrontierScavenger", new Vector2(-125f, -145f), 45f)
            },
            RewardXp = 580,
            RewardGold = 260,
            RewardPotions = 2,
            RewardMaterials = new Dictionary<string, int> { ["silver_gold_ore"] = 4, ["pakkanen_quartz"] = 2, ["curly_birch"] = 3 },
            RewardItemSummary = "Aino's Frost-Silver Band + ❖ Diagram: Inarinlampi Twin-Gem Ring"
        },
        new()
        {
            QuestId = "q_viking_drakkar",
            Title = "Tax Collectors from the Fjords",
            IsMainSaga = false,
            RecommendedLevel = 5,
            MinimumAcceptLevel = 3,
            GiverNpcId = "npc_aino",
            TurnInNpcId = "npc_aino",
            OfferStoryText = "As if local poachers weren't enough, a crew of horned Norse raiders got their dragon-prowed longship frozen solid into the western ice of Inarinlampi—and now they demand 'winter tribute' in dried pike and silver! Board their icebound Drakkar and drive those fjord-pirates and their Draugr berserker back across the border.",
            InProgressReminderText = "Reach the Frozen Viking Longship on Inarinlampi's western ice-bank (-148, -152) and defeat 6 Norse Fjord-Raiders or Draugr Berserkers.",
            TurnInCompletionText = "Ha! That taught those horned tax-collectors some Finnish manners! Look what Seppä Ilmari helped salvage from their sea-chest—wield this Nordic fjord-weapon well, friend.",
            Objectives = new List<QuestObjectiveDefinition>
            {
                new(QuestObjectiveKind.ReachLocation, "Board the Frozen Viking Longship at Inarinlampi", 1, "viking_drakkar", new Vector2(-148f, -152f), 26f),
                new(QuestObjectiveKind.KillEnemyTarget, "Defeat Norse Fjord-Raiders or Draugr Berserkers", 6, "VikingInvader", new Vector2(-148f, -152f), 48f)
            },
            RewardXp = 920,
            RewardGold = 380,
            RewardPotions = 2,
            RewardMaterials = new Dictionary<string, int> { ["iron_scraps"] = 6, ["silver_gold_ore"] = 3, ["reindeer_hide"] = 4, ["thunder_flint"] = 1 },
            RewardItemSummary = "Jarl Hrafn's Weapon + ❖ Diagram: Fjord-Jarl's Greaves"
        },
        new()
        {
            QuestId = "q_bandit_iron",
            Title = "Stolen Bog-Iron of Kainuu",
            IsMainSaga = false,
            RecommendedLevel = 6,
            MinimumAcceptLevel = 4,
            PrerequisiteQuestId = "q_wolves_of_ruska",
            GiverNpcId = "npc_ilmari",
            TurnInNpcId = "npc_ilmari",
            OfferStoryText = "Now that I know you can fight, hear this: outlaw deserters holding the ruined Kainuu Watchtower ambushed my bog-iron shipment bound for Commander Tapio. Storm the eastern watchtower hill and break their gang!",
            InProgressReminderText = "Climb to the Kainuu Watchtower Ruin (+125, -285) and defeat 7 Outlaw Highwaymen.",
            TurnInCompletionText = "My bog-iron crates are recovered! Let me rivet that salvaged steel straight into a Legendary armor piece worthy of a Wall-challenger.",
            Objectives = new List<QuestObjectiveDefinition>
            {
                new(QuestObjectiveKind.ReachLocation, "Reach Kainuu Watchtower Ruin", 1, "kainuu_tower", new Vector2(125f, -285f), 28f),
                new(QuestObjectiveKind.KillEnemyTarget, "Defeat Outlaw Highwaymen", 7, "OutlawHighwayman", new Vector2(125f, -285f), 45f)
            },
            RewardXp = 1450,
            RewardGold = 480,
            RewardPotions = 3,
            RewardMaterials = new Dictionary<string, int> { ["iron_scraps"] = 8, ["reindeer_hide"] = 4, ["thunder_flint"] = 2 },
            RewardItemSummary = "Kainuu Vanguard Harness + ❖ Diagram: Kainuu Warden's Brigandine"
        },
        new()
        {
            QuestId = "q_kultajoki_gold_rush",
            Title = "Fool's Gold & Honest Bandits",
            IsMainSaga = false,
            RecommendedLevel = 5,
            MinimumAcceptLevel = 1,
            GiverNpcId = "npc_kultakaivaja_heikki",
            TurnInNpcId = "npc_kultakaivaja_heikki",
            OfferStoryText = "Up along the northern bank of the Kultajoki River, my sluice crew uncovered a thick quartz-gold seam right past the eastern timber bridge. Then Kulu-Esko and his claim-jumping highwaymen chased us into the snowdrifts. Cross the Kultajoki Bridge, break the bandits holding the sluice camp, and you can haul away the entire mineral hoard!",
            InProgressReminderText = "Follow the eastern Ruska trail past the birch grove, cross the Kultajoki River Bridge to the Gold-Panning Dig (+228, -238), and clear 6 Bandit Claim-Jumpers.",
            TurnInCompletionText = "Hyvänen aika—my sluice troughs are still intact! As promised, take these crates of panned silver-gold ore, bog-iron, quartz, and storm-amber, plus my best nugget ring and smithing diagram!",
            Objectives = new List<QuestObjectiveDefinition>
            {
                new(QuestObjectiveKind.ReachLocation, "Cross Kultajoki Bridge to the Gold-Panning Dig", 1, "kultajoki_gold", new Vector2(228f, -238f), 32f),
                new(QuestObjectiveKind.KillEnemyTarget, "Clear Bandit Claim-Jumpers at Kultajoki", 6, "OutlawHighwayman", new Vector2(228f, -238f), 55f)
            },
            RewardXp = 1250,
            RewardGold = 650,
            RewardPotions = 3,
            RewardSkillPoints = 0,
            RewardMaterials = new Dictionary<string, int>
            {
                ["silver_gold_ore"] = 10,
                ["iron_scraps"] = 10,
                ["pakkanen_quartz"] = 4,
                ["ukko_amber"] = 4,
                ["thunder_flint"] = 3,
                ["rune_dust"] = 5
            },
            RewardItemSummary = "Prospector Material Hoard (10 Gold Ore, 10 Iron, 4 Quartz, 4 Amber, 3 Flint, 5 Dust) + Heikki's Nugget Band + ❖ Diagram: Kultajoki Medallion"
        },
        new()
        {
            QuestId = "q_kontio_wrath",
            Title = "The Maddened Forest-Kings",
            IsMainSaga = false,
            RecommendedLevel = 8,
            MinimumAcceptLevel = 5,
            GiverNpcId = "npc_kauko",
            TurnInNpcId = "npc_kauko",
            OfferStoryText = "In the old songs, Kontio the Bear is kin to the stars—never cruel without cause. Yet dark frost-spores drifting from Mustaneva have twisted the western bears into rabid killers. Enter the Western Bear Woods and grant four maddened Kontio a clean warrior's end.",
            InProgressReminderText = "Venture into the Western Kontio Bear Woods (-135, -295) and slay 4 Kontio Grizzly Bears.",
            TurnInCompletionText = "May their spirits return to Otava's stars in peace. You fight with true Sisu—learn this ancient hunter's technique (+1 Skill Point) and wear these bear-hide gauntlets.",
            Objectives = new List<QuestObjectiveDefinition>
            {
                new(QuestObjectiveKind.ReachLocation, "Enter Western Kontio Bear Woods", 1, "bear_woods", new Vector2(-135f, -295f), 32f),
                new(QuestObjectiveKind.KillEnemyTarget, "Put Maddened Kontio Bears to Rest", 4, "KontioBear", new Vector2(-135f, -295f), 45f)
            },
            RewardXp = 2200,
            RewardGold = 650,
            RewardSkillPoints = 1,
            RewardMaterials = new Dictionary<string, int> { ["reindeer_hide"] = 6, ["thunder_flint"] = 2, ["pakkanen_quartz"] = 2 },
            RewardItemSummary = "Kontio Gloves + 1 Skill Point + ❖ Diagram: Otava Greathelm"
        },
        new()
        {
            QuestId = "q_whispering_seita",
            Title = "Defilers of the Seven Seita",
            IsMainSaga = false,
            RecommendedLevel = 13,
            MinimumAcceptLevel = 9,
            GiverNpcId = "npc_vainamo",
            TurnInNpcId = "npc_vainamo",
            OfferStoryText = "Hark! Across the mire and eastern terrace stand seven ancient Seita stones that anchor the rune-locks of the Routamuuri. Louhi's frost-cultists and Ahma wolverines gather there under a Rime-Sworn General. Purge them before the binding-stones crack!",
            InProgressReminderText = "Purge the Ahma Wolverines, Louhi Cultists, and their Rime-Sworn General around Mustaneva and the Ancient Seita Stone Circle (+110, -475).",
            TurnInCompletionText = "The seven Seita hum cleanly once more! Take my consecrated Seita Ward amulet and +1 Skill Point—you are nearly ready to face Vorna at the Permafrost Gate.",
            Objectives = new List<QuestObjectiveDefinition>
            {
                new(QuestObjectiveKind.ReachLocation, "Reach the Ancient Seita Stone Circle", 1, "seita_circle", new Vector2(110f, -475f), 28f),
                new(QuestObjectiveKind.KillEnemyTarget, "Slay Ahma Frost-Wolverines", 4, "AhmaWolverine", new Vector2(-95f, -455f), 45f),
                new(QuestObjectiveKind.KillEnemyTarget, "Slay Louhi Frost-Cultists", 4, "LouhiCultist", new Vector2(110f, -475f), 45f),
                new(QuestObjectiveKind.KillEnemyTarget, "Defeat a Rime-Sworn General", 1, "RimeSwornGeneral", new Vector2(110f, -475f), 45f)
            },
            RewardXp = 4600,
            RewardGold = 1300,
            RewardSkillPoints = 1,
            RewardMaterials = new Dictionary<string, int> { ["sampo_shard"] = 2, ["curly_birch"] = 6, ["pakkanen_quartz"] = 2, ["ukko_amber"] = 2 },
            RewardItemSummary = "Unique Amulet: Väinämö's Seita Ward + 1 Skill Point + ❖ Diagram: Sampo Off-Hand"
        }
    };

    /// <summary>
    /// Returned blacksmiths &amp; merchants who resettle the 3 Frontier Outpost Camps once liberated from criminals/raiders.
    /// </summary>
    public static IReadOnlyList<NpcDefinition> LiberatedOutpostNpcs { get; } = new List<NpcDefinition>
    {
        new(
            "npc_kemijoki_smith",
            "Seppä-Kisälli Jussi",
            "Returned Blacksmith of Kemijoki Mill",
            "Rauta-Koura's deserters chained me to my own bellows before we escaped into the birch woods! Now that you've cleared the mill, my anvil is yours anytime—temper, upgrade, or dismantle whatever you haul out of the east!",
            new Vector2(355f + 5.6f, -195f + 1.8f),
            NpcVisualStyle.Blacksmith),
        new(
            "npc_kemijoki_merchant",
            "Kauppias Martta",
            "Returned Provisioner of Kemijoki Mill",
            "Bless your iron arm, traveler! Those highwaymen drank our cellars dry, but we hid our best healing tonics and salvaged curios beneath the floorboards. Browse whatever you need!",
            new Vector2(355f - 4.8f, -195f - 2.2f),
            NpcVisualStyle.VillagerFisher),
        new(
            "npc_tornio_smith",
            "Seppä-Mestari Alvar",
            "Returned Forge-Master of Tornio Wharf",
            "Jarl Skarde's fjord-pirates thought they owned this river-wharf for good. The forge hearth burns hot again, champion—bring your Norse blades to my anvil!",
            new Vector2(-360f + 5.6f, -345f + 1.8f),
            NpcVisualStyle.Blacksmith),
        new(
            "npc_tornio_merchant",
            "Turkiskauppias Helmi",
            "Returned Fur-Trader & Provisioner of Tornio",
            "When the longships rammed our pier, we fled into the bear woods with only the coats on our backs. Thanks to you, Tornio Wharf is home again—stock up on potions and frontier spoils!",
            new Vector2(-360f - 4.8f, -345f - 2.2f),
            NpcVisualStyle.BearHunter),
        new(
            "npc_pohjanmaa_smith",
            "Vuoriseppä Otso",
            "Returned Master-Smith of Pohjanmaa Mine",
            "Kalma-Vouti's zealots were smelting bog-iron for the frost-host! With the quarry freed, the deepest furnace south of the Routamuuri answers to you.",
            new Vector2(350f + 5.6f, -515f + 1.8f),
            NpcVisualStyle.Blacksmith),
        new(
            "npc_pohjanmaa_merchant",
            "Muonamestari Sylvi",
            "Returned Quartermaster of Pohjanmaa Mine",
            "Not many dare march six hundred meters northeast of Rovakylä, let alone wipe out thirty-eight cultists and their Dread Overseer! My quartermaster stores and mystery crates are open to you.",
            new Vector2(350f - 4.8f, -515f - 2.2f),
            NpcVisualStyle.GateCommander),
        new(
            "npc_kemitunturi_smith",
            "Tunturiseppä Jouko",
            "Returned Warfort Master-Smith of Kemi-Tunturi",
            "Sixty frost-zealots and a Frost Giant War-Chief held these walls—and you broke every last one! The northernmost anvil in Lapland is yours.",
            new Vector2(-340f + 5.6f, -565f + 1.8f),
            NpcVisualStyle.Blacksmith),
        new(
            "npc_kemitunturi_merchant",
            "Huoltomestari Kerttu",
            "Returned Quartermaster of Kemi-Tunturi Warfort",
            "Now that Pakkanen-Jarl's host is dust, our war-chests and frontier elixirs are open for your final march on the Routamuuri Gate.",
            new Vector2(-340f - 4.8f, -565f - 2.2f),
            NpcVisualStyle.GateCommander),
        new(
            "npc_lansikallio_smith",
            "Kyläseppä Mikko",
            "Returned Smith of Länsikallio Stockade",
            "Kettu-Kalle's pillagers drove us off the western crag before first snow. The bellows are roaring again—let me sharpen your steel!",
            new Vector2(-295f + 5.6f, -95f + 1.8f),
            NpcVisualStyle.Blacksmith),
        new(
            "npc_lansikallio_merchant",
            "Kauppias Sirkka",
            "Returned Provisioner of Länsikallio",
            "Thank the northern stars those highwaymen are gone! Stock up on tonics and trail rations before you head further west.",
            new Vector2(-295f - 4.8f, -95f - 2.2f),
            NpcVisualStyle.VillagerFisher),
        new(
            "npc_itakorpi_smith",
            "Seppä Eemeli",
            "Returned Smith of Itäkorpi Camp",
            "Rauta-Reijo's raiders stole our axes and burned half the woodpile. With them cleared out, my forge hearth is open to you!",
            new Vector2(295f + 5.6f, -85f + 1.8f),
            NpcVisualStyle.Blacksmith),
        new(
            "npc_itakorpi_merchant",
            "Emäntä Lempi",
            "Returned Trader of Itäkorpi",
            "The eastern woods are finally safe for travelers again. Browse my remedies and salvaged curios whenever you pass through!",
            new Vector2(295f - 4.8f, -85f - 2.2f),
            NpcVisualStyle.VillagerFisher)
    };

    public static NpcDefinition? GetNpc(string npcId)
    {
        foreach (NpcDefinition npc in Npcs)
        {
            if (npc.NpcId == npcId)
            {
                return npc;
            }
        }
        foreach (NpcDefinition npc in LiberatedOutpostNpcs)
        {
            if (npc.NpcId == npcId)
            {
                return npc;
            }
        }
        return null;
    }

    public static QuestDefinition? GetQuest(string questId)
    {
        foreach (QuestDefinition q in Quests)
        {
            if (q.QuestId == questId)
            {
                return q;
            }
        }
        return null;
    }
}

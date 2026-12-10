using System;
using System.Collections.Generic;
using System.Text;
using BeyondTheWall.Core.Models;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Level-gated Blacksmith Forge tempering recipe definition (1 permanent temper allowed per item).
/// </summary>
public sealed record CraftingRecipeOption(
    string StatId,
    string DisplayLabel,
    int RequiredCharacterLevel,
    int GoldCost,
    string MaterialId,
    int MaterialCost,
    float MinRoll,
    float MaxRoll,
    int Tier);

/// <summary>
/// Gold and crafting-material cost for upgrading an item's <see cref="ItemData.UpgradeRank"/> by <c>+1%</c> (<c>1..20</c>).
/// </summary>
public sealed record ItemUpgradeStepCost(
    int TargetRank,
    int GoldCost,
    IReadOnlyList<(string MaterialId, int Amount)> Materials);

/// <summary>
/// Analytical &amp; seeded Monte-Carlo Expected-Value analysis for applying a Blacksmith tempering recipe.
/// </summary>
public sealed record TemperExpectedValueResult(
    float MinRoll,
    float ExpectedRoll,
    float MaxRoll,
    float SimulatedMean,
    float SimulatedStdDev,
    int Trials,
    float ExpectedDpsDelta,
    float ExpectedEhpDelta);

/// <summary>
/// Witcher 3-inspired simplified Finnish &amp; Mythic Smithing Diagram (<em>Taontakaava</em>):
/// defines 1 primary component by item family (Iron, Reindeer Leather, Curly Birch, Silver/Gold, or Sampo Shard)
/// plus secondary materials or resistance gems (Frost-Quartz / Storm-Amber), unlocked at start or via Act I quests.
/// </summary>
public sealed class SmithingDiagramDefinition
{
    public required string DiagramId { get; init; }
    public required string WarriorItemName { get; init; }
    public required string SorcererItemName { get; init; }
    public required EquipmentSlot Slot { get; init; }
    public required ItemRarity Rarity { get; init; }
    public required int MinimumLevel { get; init; }
    public required int GoldCost { get; init; }

    /// <summary>
    /// Quest ID that awards this diagram upon completion, or <see langword="null"/> if known by Seppä Ilmari from Level 1.
    /// </summary>
    public string? SourceQuestId { get; init; }

    public required string SourceDescription { get; init; }
    public required string MainMaterialId { get; init; }
    public required int MainMaterialAmount { get; init; }
    public required IReadOnlyList<(string MaterialId, int Amount)> SecondaryMaterials { get; init; }

    /// <summary>
    /// Deterministic signature affixes guaranteed on the forged item (scaled cleanly with crafted item level).
    /// </summary>
    public required IReadOnlyList<(string StatId, float BaseAtLv1, float PerLevelGrowth)> SignatureAffixes { get; init; }

    public required string LoreText { get; init; }

    public string GetDisplayNameForClass(CharacterClassType classType) =>
        classType == CharacterClassType.Warrior ? WarriorItemName : SorcererItemName;
}

/// <summary>
/// Provides slot-meaningful Finnish dismantling (<em>Hajota</em>), quest-unlocked Smithing Diagrams (<em>Taontakaavat</em>),
/// single-slot deterministic mod tempering (<em>Taonta</em>), and 20-rank all-stat honing (<c>+1%</c> to <c>+20%</c>).
/// </summary>
public static class CraftingService
{
    public const int MaxUpgradeRank = 20;

    // Primary Finnish Smithing, Leatherworking & Timber Materials
    public const string MaterialIronScraps = "iron_scraps";
    public const string MaterialReindeerHide = "reindeer_hide";
    public const string MaterialCurlyBirch = "curly_birch";

    // Jewelry Precious Metals & Elemental Resistance Gems
    public const string MaterialSilverGold = "silver_gold_ore";
    public const string MaterialFrostQuartz = "pakkanen_quartz";
    public const string MaterialStormAmber = "ukko_amber";

    // Arcane & Mysterious Mythic Pohjola Components
    public const string MaterialRuneDust = "rune_dust";
    public const string MaterialThunderFlint = "thunder_flint";
    public const string MaterialSampoShard = "sampo_shard";
    public const string MaterialHeartOfPohjola = "heart_of_pohjola";

    public static IReadOnlyList<string> AllMaterialIds { get; } = new[]
    {
        MaterialIronScraps,
        MaterialReindeerHide,
        MaterialCurlyBirch,
        MaterialSilverGold,
        MaterialFrostQuartz,
        MaterialStormAmber,
        MaterialRuneDust,
        MaterialThunderFlint,
        MaterialSampoShard,
        MaterialHeartOfPohjola
    };

    private static readonly IReadOnlyList<CraftingRecipeOption> AllRecipes = new List<CraftingRecipeOption>
    {
        // Tier 1 (Act I — Level 1..6): Uses slot/element-appropriate Finnish materials & gems
        new("max_health", "Temper Maximum Life (+22 to +42)", 1, 25, MaterialIronScraps, 2, 22f, 42f, 1),
        new("armor", "Temper Bog-Iron Plating (+16 to +32 Armor)", 1, 25, MaterialIronScraps, 2, 16f, 32f, 1),
        new("attack_power", "Temper Edge / Focus (+6 to +14 Attack Power)", 1, 35, MaterialIronScraps, 3, 6f, 14f, 1),
        new("strength", "Etch Voima Strength Rune (+5 to +10)", 1, 30, MaterialRuneDust, 1, 5f, 10f, 1),
        new("intelligence", "Etch Viisaus Intelligence Rune (+5 to +10)", 1, 30, MaterialRuneDust, 1, 5f, 10f, 1),
        new("willpower", "Etch Sisu Willpower Rune (+5 to +10)", 1, 30, MaterialRuneDust, 1, 5f, 10f, 1),
        new("dexterity", "Etch Ketteryys Dexterity Rune (+5 to +10)", 1, 30, MaterialRuneDust, 1, 5f, 10f, 1),
        new("cold_resist", "Inlay Routakide Frost-Ward (+8% to +15% Cold Resist)", 1, 35, MaterialFrostQuartz, 1, 0.08f, 0.15f, 1),
        new("lightning_resist", "Inlay Ukonpihka Storm-Ward (+8% to +15% Lightning Resist)", 1, 35, MaterialStormAmber, 1, 0.08f, 0.15f, 1),
        new("move_speed", "Stitch Poronnahka Stride (+5% to +8% Move Speed)", 3, 40, MaterialReindeerHide, 2, 0.05f, 0.08f, 1),
        new("crit_chance", "Keen Silver-Edge Inlay (+2% to +5% Crit Chance)", 4, 55, MaterialSilverGold, 2, 0.02f, 0.05f, 1),

        // Tier 2 (Level 12+)
        new("cold_resist", "Cut Pakkanen Great-Quartz (+14% to +22% Cold Resist)", 12, 95, MaterialFrostQuartz, 2, 0.14f, 0.22f, 2),
        new("lightning_resist", "Cut Ukko Great-Amber (+14% to +22% Lightning Resist)", 12, 95, MaterialStormAmber, 2, 0.14f, 0.22f, 2),
        new("crit_chance", "Hone Critical Chance (+4% to +8%)", 14, 120, MaterialThunderFlint, 2, 0.04f, 0.08f, 2),
        new("crit_damage", "Hone Critical Damage (+12% to +24%)", 14, 120, MaterialThunderFlint, 2, 0.12f, 0.24f, 2),
        new("core_skill_damage", "Runic Core Mastery (+8% to +16%)", 15, 135, MaterialThunderFlint, 2, 0.08f, 0.16f, 2),
        new("max_health", "Reinforced Vitality (+55 to +95 Life)", 14, 110, MaterialThunderFlint, 2, 55f, 95f, 2),

        // Tier 3 (Level 18–20+: Mysterious Mythic Components)
        new("core_skill_damage", "Sampo Resonance (+14% to +24% Core Skill Damage)", 18, 260, MaterialSampoShard, 1, 0.14f, 0.24f, 3),
        new("attack_power", "Pohjola Mythic Edge (+24 to +42 Attack Power)", 20, 320, MaterialHeartOfPohjola, 1, 24f, 42f, 3)
    };

    private static readonly IReadOnlyList<SmithingDiagramDefinition> AllDiagrams = new List<SmithingDiagramDefinition>
    {
        // --- 3 Starter Rovakylä Diagrams (Unlocked from Level 1) ---
        new()
        {
            DiagramId = "diag_rovakyla_weapon",
            WarriorItemName = "Rovakylä Bog-Iron Broadaxe",
            SorcererItemName = "Rovakylä Curly-Birch Runestaff",
            Slot = EquipmentSlot.MainHand,
            Rarity = ItemRarity.Magic,
            MinimumLevel = 1,
            GoldCost = 45,
            SourceQuestId = null,
            SourceDescription = "Starter Rovakylä Smithy Diagram",
            MainMaterialId = MaterialIronScraps,
            MainMaterialAmount = 4,
            SecondaryMaterials = new[] { (MaterialCurlyBirch, 2), (MaterialRuneDust, 1) },
            SignatureAffixes = new[] { ("primary_stat", 6f, 0.9f), ("attack_power", 4f, 0.8f) },
            LoreText = "Hammered from Kemijoki bog-iron and seasoned curly birch at Seppä Ilmari's hearth."
        },
        new()
        {
            DiagramId = "diag_tunturi_leather_boots",
            WarriorItemName = "Tunturi Reindeer-Hide Marchers",
            SorcererItemName = "Tunturi Fur-Lined Fell-Boots",
            Slot = EquipmentSlot.Boots,
            Rarity = ItemRarity.Magic,
            MinimumLevel = 1,
            GoldCost = 40,
            SourceQuestId = null,
            SourceDescription = "Starter Rovakylä Tannery Diagram",
            MainMaterialId = MaterialReindeerHide,
            MainMaterialAmount = 4,
            SecondaryMaterials = new[] { (MaterialIronScraps, 1), (MaterialRuneDust, 1) },
            SignatureAffixes = new[] { ("move_speed", 0.06f, 0.002f), ("max_health", 22f, 3.2f) },
            LoreText = "Double-stitched Lapland reindeer leather greased with pine tar to keep frostbite from your toes."
        },
        new()
        {
            DiagramId = "diag_inari_frost_ring",
            WarriorItemName = "Inari Silver Routakide Signet",
            SorcererItemName = "Inari Silver Routakide Ring",
            Slot = EquipmentSlot.Ring1,
            Rarity = ItemRarity.Magic,
            MinimumLevel = 1,
            GoldCost = 50,
            SourceQuestId = null,
            SourceDescription = "Starter Lapland Jeweler Diagram",
            MainMaterialId = MaterialSilverGold,
            MainMaterialAmount = 2,
            SecondaryMaterials = new[] { (MaterialFrostQuartz, 1), (MaterialRuneDust, 1) },
            SignatureAffixes = new[] { ("cold_resist", 0.12f, 0.004f), ("max_health", 20f, 3.0f) },
            LoreText = "Panned Lapland silver set with a pale Routakide frost-quartz to turn aside Pakkanen's bite."
        },
        new()
        {
            DiagramId = "diag_norse_volsung_weapon",
            WarriorItemName = "Völsung Damascus Runeblade",
            SorcererItemName = "Yggdrasil Frost-Quartz Seiðr Staff",
            Slot = EquipmentSlot.MainHand,
            Rarity = ItemRarity.Legendary,
            MinimumLevel = 3,
            GoldCost = 105,
            SourceQuestId = null,
            SourceDescription = "Norse Saga Smithing Codex (Rovakylä Forge)",
            MainMaterialId = MaterialIronScraps,
            MainMaterialAmount = 6,
            SecondaryMaterials = new[] { (MaterialCurlyBirch, 3), (MaterialSilverGold, 2), (MaterialRuneDust, 2) },
            SignatureAffixes = new[] { ("primary_stat", 8f, 1.0f), ("attack_power", 7f, 0.9f), ("crit_chance", 0.05f, 0.002f) },
            LoreText = "Pattern-welded after the Norse saga-blades Gram and Tyrfing, or carved from ash-heartwood for Tietäjä seers."
        },
        new()
        {
            DiagramId = "diag_norse_vegvisir_signet",
            WarriorItemName = "Vegvísir Futhark Compass Signet",
            SorcererItemName = "Vegvísir Runic Wayfinder Ring",
            Slot = EquipmentSlot.Ring1,
            Rarity = ItemRarity.Legendary,
            MinimumLevel = 2,
            GoldCost = 85,
            SourceQuestId = null,
            SourceDescription = "Norse Saga Jeweler Codex (Rovakylä Forge)",
            MainMaterialId = MaterialSilverGold,
            MainMaterialAmount = 3,
            SecondaryMaterials = new[] { (MaterialFrostQuartz, 1), (MaterialStormAmber, 1), (MaterialRuneDust, 2) },
            SignatureAffixes = new[] { ("cold_resist", 0.13f, 0.004f), ("lightning_resist", 0.11f, 0.004f), ("crit_damage", 0.12f, 0.005f) },
            LoreText = "Hexagonal Norse silver signet inscribed with the eight-stave Vegvísir compass so its bearer never loses the trail."
        },
        new()
        {
            DiagramId = "diag_norse_gjallarhorn_relic",
            WarriorItemName = "Gjallarhorn Gold-Banded Watch-Horn",
            SorcererItemName = "Skíðblaðnir Runic Longship Talisman",
            Slot = EquipmentSlot.Relic,
            Rarity = ItemRarity.Legendary,
            MinimumLevel = 4,
            GoldCost = 120,
            SourceQuestId = null,
            SourceDescription = "Norse Folklore Relic Codex (Rovakylä Forge)",
            MainMaterialId = MaterialSilverGold,
            MainMaterialAmount = 4,
            SecondaryMaterials = new[] { (MaterialCurlyBirch, 3), (MaterialFrostQuartz, 1), (MaterialRuneDust, 3) },
            SignatureAffixes = new[] { ("max_health", 32f, 3.8f), ("core_skill_damage", 0.10f, 0.004f), ("move_speed", 0.06f, 0.002f) },
            LoreText = "Modeled on Heimdall's echoing horn and the Sons of Ivaldi's pocket-folded dragon longship."
        },

        // --- Act I Quest-Unlocked Smithing Diagrams ---
        new()
        {
            DiagramId = "diag_ruska_wolf_gloves",
            WarriorItemName = "Ruska Wolf-Pelt Vambraces",
            SorcererItemName = "Ruska Wolf-Hide Handwraps",
            Slot = EquipmentSlot.Gloves,
            Rarity = ItemRarity.Legendary,
            MinimumLevel = 2,
            GoldCost = 85,
            SourceQuestId = "q_wolves_of_ruska",
            SourceDescription = "Quest: Fangs in the Ruska Birch (Seppä Ilmari)",
            MainMaterialId = MaterialReindeerHide,
            MainMaterialAmount = 5,
            SecondaryMaterials = new[] { (MaterialIronScraps, 3), (MaterialRuneDust, 2) },
            SignatureAffixes = new[] { ("crit_chance", 0.04f, 0.002f), ("primary_stat", 7f, 0.9f), ("max_health", 26f, 3.5f) },
            LoreText = "Supple leather and bog-iron splints patterned after Seppä Ilmari's wolf-hunting gauntlets."
        },
        new()
        {
            DiagramId = "diag_korvatunturi_storm_amulet",
            WarriorItemName = "Korvatunturi Amber-Brass Torc",
            SorcererItemName = "Korvatunturi Storm-Amber Pendant",
            Slot = EquipmentSlot.Amulet,
            Rarity = ItemRarity.Legendary,
            MinimumLevel = 2,
            GoldCost = 95,
            SourceQuestId = "q_joulupukki_reindeer",
            SourceDescription = "Quest: The Lost Sleigh-Bells of Korvatunturi (Ukko Joulupukki)",
            MainMaterialId = MaterialSilverGold,
            MainMaterialAmount = 3,
            SecondaryMaterials = new[] { (MaterialStormAmber, 1), (MaterialFrostQuartz, 1), (MaterialRuneDust, 2) },
            SignatureAffixes = new[] { ("lightning_resist", 0.14f, 0.004f), ("cold_resist", 0.10f, 0.003f), ("move_speed", 0.05f, 0.002f) },
            LoreText = "Inlaid with glowing Ukonpihka storm-amber and Routakide crystal—wards sleigh-riders against fell-storms."
        },
        new()
        {
            DiagramId = "diag_aino_twingem_ring",
            WarriorItemName = "Inarinlampi Twin-Gem Gold Band",
            SorcererItemName = "Inarinlampi Twin-Gem Signet",
            Slot = EquipmentSlot.Ring1,
            Rarity = ItemRarity.Legendary,
            MinimumLevel = 3,
            GoldCost = 110,
            SourceQuestId = "q_frozen_tarn",
            SourceDescription = "Quest: Shadows Over Inarinlampi (Kalastaja Aino)",
            MainMaterialId = MaterialSilverGold,
            MainMaterialAmount = 4,
            SecondaryMaterials = new[] { (MaterialFrostQuartz, 2), (MaterialStormAmber, 1) },
            SignatureAffixes = new[] { ("cold_resist", 0.15f, 0.005f), ("lightning_resist", 0.13f, 0.004f), ("willpower", 7f, 0.8f) },
            LoreText = "Braided Lapland gold & silver clasping twin elemental gems—a fisherman's charm against cursed black ice."
        },
        new()
        {
            DiagramId = "diag_kultajoki_gold_amulet",
            WarriorItemName = "Kultajoki Gold-Vein Medallion",
            SorcererItemName = "Kultajoki Sluice-Seer Pendant",
            Slot = EquipmentSlot.Amulet,
            Rarity = ItemRarity.Legendary,
            MinimumLevel = 4,
            GoldCost = 125,
            SourceQuestId = "q_kultajoki_gold_rush",
            SourceDescription = "Quest: Fool's Gold & Honest Bandits (Kultakaivaja Heikki)",
            MainMaterialId = MaterialSilverGold,
            MainMaterialAmount = 4,
            SecondaryMaterials = new[] { (MaterialStormAmber, 2), (MaterialFrostQuartz, 2), (MaterialRuneDust, 2) },
            SignatureAffixes = new[] { ("attack_power", 9f, 1.1f), ("crit_chance", 0.045f, 0.002f), ("cold_resist", 0.12f, 0.004f) },
            LoreText = "Cast from river-washed Kultajoki gold seams gifted after evicting Esko's bandit claim-jumpers."
        },
        new()
        {
            DiagramId = "diag_drakkar_ fjord_greaves",
            WarriorItemName = "Fjord-Jarl's Lamellar Greaves",
            SorcererItemName = "Fjord-Seidr Fur & Silver Leggings",
            Slot = EquipmentSlot.Pants,
            Rarity = ItemRarity.Legendary,
            MinimumLevel = 5,
            GoldCost = 140,
            SourceQuestId = "q_viking_drakkar",
            SourceDescription = "Quest: Tax Collectors from the Fjords (Kalastaja Aino)",
            MainMaterialId = MaterialIronScraps,
            MainMaterialAmount = 6,
            SecondaryMaterials = new[] { (MaterialReindeerHide, 4), (MaterialSilverGold, 2) },
            SignatureAffixes = new[] { ("armor", 22f, 2.8f), ("max_health", 38f, 4.5f), ("cold_resist", 0.10f, 0.003f) },
            LoreText = "Reverse-engineered by Ilmari from Norse longship iron plates lined with thick Lapland reindeer pelts."
        },
        new()
        {
            DiagramId = "diag_kainuu_brigandine",
            WarriorItemName = "Kainuu Warden's Bog-Iron Hauberk",
            SorcererItemName = "Kainuu Rune-Rivet Mantle",
            Slot = EquipmentSlot.Chest,
            Rarity = ItemRarity.Legendary,
            MinimumLevel = 6,
            GoldCost = 175,
            SourceQuestId = "q_bandit_iron",
            SourceDescription = "Quest: Stolen Bog-Iron of Kainuu (Seppä Ilmari)",
            MainMaterialId = MaterialIronScraps,
            MainMaterialAmount = 8,
            SecondaryMaterials = new[] { (MaterialReindeerHide, 4), (MaterialThunderFlint, 1), (MaterialRuneDust, 3) },
            SignatureAffixes = new[] { ("armor", 30f, 3.4f), ("max_health", 48f, 5.2f), ("primary_stat", 9f, 1.0f) },
            LoreText = "Heavy bog-iron chestplates riveted onto cured hide with Ukonkivi-quenched steel buckles."
        },
        new()
        {
            DiagramId = "diag_kontio_greathelm",
            WarriorItemName = "Otava Bear-Crest Greathelm",
            SorcererItemName = "Otava Star-Antler Circlet",
            Slot = EquipmentSlot.Helm,
            Rarity = ItemRarity.Legendary,
            MinimumLevel = 8,
            GoldCost = 210,
            SourceQuestId = "q_kontio_wrath",
            SourceDescription = "Quest: The Maddened Forest-Kings (Metsästäjä Kauko)",
            MainMaterialId = MaterialIronScraps,
            MainMaterialAmount = 6,
            SecondaryMaterials = new[] { (MaterialReindeerHide, 4), (MaterialThunderFlint, 2), (MaterialFrostQuartz, 1) },
            SignatureAffixes = new[] { ("primary_stat", 10f, 1.1f), ("willpower", 9f, 0.9f), ("crit_damage", 0.14f, 0.006f) },
            LoreText = "Crowned in bog-iron and fur in honor of Otava's Great Bear."
        },
        new()
        {
            DiagramId = "diag_seita_sampo_offhand",
            WarriorItemName = "Seita-Bound Sampo War-Shield",
            SorcererItemName = "Seita-Bound Sampo Orb-Focus",
            Slot = EquipmentSlot.OffHand,
            Rarity = ItemRarity.Unique,
            MinimumLevel = 11,
            GoldCost = 320,
            SourceQuestId = "q_whispering_seita",
            SourceDescription = "Quest: Defilers of the Seven Seita (Tietäjä Väinämö)",
            MainMaterialId = MaterialCurlyBirch,
            MainMaterialAmount = 6,
            SecondaryMaterials = new[] { (MaterialSampoShard, 1), (MaterialSilverGold, 3), (MaterialFrostQuartz, 2), (MaterialStormAmber, 2) },
            SignatureAffixes = new[] { ("core_skill_damage", 0.14f, 0.005f), ("cold_resist", 0.16f, 0.004f), ("lightning_resist", 0.16f, 0.004f), ("cooldown_reduction", 0.08f, 0.002f) },
            LoreText = "Carved from sacred Visakoivu heartwood around a humming Shard of the shattered Sampo."
        },
        new()
        {
            DiagramId = "diag_pohjola_mythic_weapon",
            WarriorItemName = "Pohjola Sampo-Forged Greathammer",
            SorcererItemName = "Pohjola Sampo-Forged Arch-Stave",
            Slot = EquipmentSlot.MainHand,
            Rarity = ItemRarity.Unique,
            MinimumLevel = 15,
            GoldCost = 550,
            SourceQuestId = "q_trial_of_routamuuri",
            SourceDescription = "Main Saga: The Trial of the Permafrost Gate (Commander Tapio)",
            MainMaterialId = MaterialSampoShard,
            MainMaterialAmount = 2,
            SecondaryMaterials = new[] { (MaterialHeartOfPohjola, 1), (MaterialIronScraps, 10), (MaterialCurlyBirch, 6), (MaterialThunderFlint, 4) },
            SignatureAffixes = new[] { ("attack_power", 18f, 1.6f), ("crit_chance", 0.07f, 0.002f), ("crit_damage", 0.22f, 0.006f), ("core_skill_damage", 0.18f, 0.005f) },
            LoreText = "Masterwork of Rovakylä's anvil: a weapon uniting bog-iron, curly birch, thunder-flint, and the mythic heart of Pohjola."
        }
    };

    /// <summary>
    /// Returns the entire catalog of tempering recipes (both currently unlocked and higher-level tiers).
    /// </summary>
    public static IReadOnlyList<CraftingRecipeOption> GetAllRecipes() => AllRecipes;

    /// <summary>
    /// Returns true if <paramref name="recipe"/> is appropriate for tempering onto <paramref name="slot"/>.
    /// </summary>
    public static bool IsRecipeAllowedForSlot(CraftingRecipeOption recipe, EquipmentSlot slot) => slot switch
    {
        EquipmentSlot.MainHand => recipe.StatId is "attack_power" or "crit_chance" or "crit_damage" or "core_skill_damage" or "strength" or "intelligence" or "dexterity",
        EquipmentSlot.OffHand => recipe.StatId is "attack_power" or "armor" or "max_health" or "crit_chance" or "core_skill_damage" or "willpower" or "intelligence" or "strength",
        EquipmentSlot.Helm or EquipmentSlot.Chest or EquipmentSlot.Pants => recipe.StatId is "max_health" or "armor" or "cold_resist" or "lightning_resist" or "willpower" or "strength" or "intelligence",
        EquipmentSlot.Gloves => recipe.StatId is "attack_power" or "crit_chance" or "crit_damage" or "core_skill_damage" or "dexterity" or "strength" or "intelligence",
        EquipmentSlot.Boots => recipe.StatId is "move_speed" or "armor" or "max_health" or "cold_resist" or "lightning_resist" or "dexterity",
        EquipmentSlot.Amulet or EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Relic => recipe.StatId is "crit_chance" or "crit_damage" or "core_skill_damage" or "cold_resist" or "lightning_resist" or "max_health" or "strength" or "intelligence" or "willpower" or "dexterity",
        _ => true
    };

    /// <summary>
    /// Returns only the tempering recipes tailored to <paramref name="slot"/>.
    /// </summary>
    public static IReadOnlyList<CraftingRecipeOption> GetRecipesForSlot(EquipmentSlot slot)
    {
        var list = new List<CraftingRecipeOption>();
        foreach (CraftingRecipeOption recipe in AllRecipes)
        {
            if (IsRecipeAllowedForSlot(recipe, slot))
            {
                list.Add(recipe);
            }
        }
        return list.Count > 0 ? list : AllRecipes;
    }

    /// <summary>
    /// Returns all Smithing Diagrams (starter + quest-unlocked) in Act I.
    /// </summary>
    public static IReadOnlyList<SmithingDiagramDefinition> GetAllDiagrams() => AllDiagrams;

    /// <summary>
    /// Returns all tempering recipes unlocked at or below <paramref name="characterLevel"/>.
    /// </summary>
    public static IReadOnlyList<CraftingRecipeOption> GetAvailableRecipes(int characterLevel)
    {
        var available = new List<CraftingRecipeOption>();
        foreach (CraftingRecipeOption recipe in AllRecipes)
        {
            if (recipe.RequiredCharacterLevel <= characterLevel)
            {
                available.Add(recipe);
            }
        }

        return available;
    }

    /// <summary>
    /// Ensures starter Rovakylä diagrams and any diagrams from already-completed quests are present in
    /// <see cref="CharacterSaveData.UnlockedCraftingRecipeIds"/>.
    /// </summary>
    public static void EnsureStarterAndQuestDiagramsUnlocked(CharacterSaveData character)
    {
        ArgumentNullException.ThrowIfNull(character);
        character.UnlockedCraftingRecipeIds ??= new List<string>();
        character.CompletedQuestIds ??= new List<string>();

        foreach (SmithingDiagramDefinition diag in AllDiagrams)
        {
            bool shouldBeUnlocked = diag.SourceQuestId is null
                || character.CompletedQuestIds.Contains(diag.SourceQuestId);
            if (shouldBeUnlocked && !character.UnlockedCraftingRecipeIds.Contains(diag.DiagramId))
            {
                character.UnlockedCraftingRecipeIds.Add(diag.DiagramId);
            }
        }
    }

    /// <summary>
    /// Unlocks all Smithing Diagrams tied to <paramref name="questId"/> on <paramref name="character"/>
    /// and returns the newly unlocked diagram definitions.
    /// </summary>
    public static List<SmithingDiagramDefinition> UnlockDiagramsForQuest(CharacterSaveData character, string questId)
    {
        var unlocked = new List<SmithingDiagramDefinition>();
        if (character is null || string.IsNullOrWhiteSpace(questId))
        {
            return unlocked;
        }

        character.UnlockedCraftingRecipeIds ??= new List<string>();
        foreach (SmithingDiagramDefinition diag in AllDiagrams)
        {
            if (string.Equals(diag.SourceQuestId, questId, StringComparison.Ordinal) &&
                !character.UnlockedCraftingRecipeIds.Contains(diag.DiagramId))
            {
                character.UnlockedCraftingRecipeIds.Add(diag.DiagramId);
                unlocked.Add(diag);
            }
        }

        return unlocked;
    }

    /// <summary>
    /// Returns true if <paramref name="diagram"/> is unlocked on <paramref name="character"/>.
    /// </summary>
    public static bool IsDiagramUnlocked(CharacterSaveData character, SmithingDiagramDefinition diagram)
    {
        if (diagram.SourceQuestId is null)
        {
            return true;
        }

        return (character.UnlockedCraftingRecipeIds is not null && character.UnlockedCraftingRecipeIds.Contains(diagram.DiagramId))
            || (character.CompletedQuestIds is not null && character.CompletedQuestIds.Contains(diagram.SourceQuestId));
    }

    /// <summary>
    /// Returns the quest-rewarded diagram for <paramref name="questId"/>, or <see langword="null"/> if none.
    /// </summary>
    public static SmithingDiagramDefinition? GetDiagramForQuest(string questId)
    {
        foreach (SmithingDiagramDefinition diag in AllDiagrams)
        {
            if (string.Equals(diag.SourceQuestId, questId, StringComparison.Ordinal))
            {
                return diag;
            }
        }
        return null;
    }

    /// <summary>
    /// Checks whether <paramref name="character"/> has unlocked <paramref name="diagram"/> and owns the required
    /// Gold, Main Material, and Secondary Materials to forge it.
    /// </summary>
    public static bool CanForgeDiagram(
        CharacterSaveData character,
        SmithingDiagramDefinition diagram,
        out string reason)
    {
        if (character is null || diagram is null)
        {
            reason = "Select a Smithing Diagram.";
            return false;
        }

        if (!IsDiagramUnlocked(character, diagram))
        {
            reason = $"Diagram Locked — {diagram.SourceDescription}";
            return false;
        }

        if (character.Level < diagram.MinimumLevel)
        {
            reason = $"Requires Hero Level {diagram.MinimumLevel}.";
            return false;
        }

        if (character.Gold < diagram.GoldCost)
        {
            reason = $"Requires {diagram.GoldCost} Gold (Owned: {character.Gold:N0}).";
            return false;
        }

        int ownedMain = character.CraftingMaterials.GetValueOrDefault(diagram.MainMaterialId, 0);
        if (ownedMain < diagram.MainMaterialAmount)
        {
            reason = $"Requires {diagram.MainMaterialAmount}x {GetMaterialDisplayName(diagram.MainMaterialId)} (Owned: {ownedMain}).";
            return false;
        }

        foreach ((string secId, int secAmt) in diagram.SecondaryMaterials)
        {
            int ownedSec = character.CraftingMaterials.GetValueOrDefault(secId, 0);
            if (ownedSec < secAmt)
            {
                reason = $"Requires {secAmt}x {GetMaterialDisplayName(secId)} (Owned: {ownedSec}).";
                return false;
            }
        }

        reason = "Ready to forge at Seppä Ilmari's anvil!";
        return true;
    }

    /// <summary>
    /// Consumes Gold, the primary material, and secondary materials/gems to forge a brand-new class-fitted item
    /// scaled to the hero's current level (within Act I's Lv 1–20 range).
    /// </summary>
    public static bool TryForgeDiagram(
        CharacterSaveData character,
        SmithingDiagramDefinition diagram,
        out ItemData? forgedItem,
        out string message)
    {
        forgedItem = null;
        if (!CanForgeDiagram(character, diagram, out string reason))
        {
            message = reason;
            return false;
        }

        character.Gold -= diagram.GoldCost;
        character.CraftingMaterials[diagram.MainMaterialId] =
            Math.Max(0, character.CraftingMaterials.GetValueOrDefault(diagram.MainMaterialId, 0) - diagram.MainMaterialAmount);

        foreach ((string secId, int secAmt) in diagram.SecondaryMaterials)
        {
            character.CraftingMaterials[secId] =
                Math.Max(0, character.CraftingMaterials.GetValueOrDefault(secId, 0) - secAmt);
        }

        int craftLevel = Math.Clamp(Math.Max(character.Level, diagram.MinimumLevel), 1, 20);
        int rarityBonusPower = diagram.Rarity switch
        {
            ItemRarity.Unique => 42,
            ItemRarity.Legendary => 24,
            _ => 12
        };
        int itemPower = (craftLevel * 12) + rarityBonusPower;
        float baseStat = MathF.Round(LootGenerator.ComputeBaseStatValue(diagram.Slot, craftLevel, diagram.Rarity) * 1.08f, 1);

        string primaryStatId = character.ClassType == CharacterClassType.Warrior ? "strength" : "intelligence";
        int tier = craftLevel >= 13 ? 3 : craftLevel >= 6 ? 2 : 1;

        var affixes = new List<ItemAffix>();
        foreach ((string rawStat, float baseVal, float growth) in diagram.SignatureAffixes)
        {
            string statId = rawStat == "primary_stat" ? primaryStatId : rawStat;
            float rawMagnitude = baseVal + ((craftLevel - 1) * growth);
            float finalVal = IsPercentageStat(statId)
                ? MathF.Round(rawMagnitude, 2)
                : MathF.Round(rawMagnitude);

            affixes.Add(new ItemAffix
            {
                StatId = statId,
                Value = finalVal,
                Tier = tier,
                IsCrafted = false // Leaves the 1/1 Temper slot open so forged gear can ALSO be tempered!
            });
        }

        forgedItem = new ItemData
        {
            InstanceId = Guid.NewGuid(),
            TemplateId = diagram.DiagramId,
            DisplayName = diagram.GetDisplayNameForClass(character.ClassType),
            Rarity = diagram.Rarity,
            RequiredLevel = Math.Min(character.Level, craftLevel),
            Slot = diagram.Slot,
            ItemPower = itemPower,
            BaseStatValue = baseStat,
            Affixes = affixes,
            MythicLoreText = diagram.LoreText
        };
        forgedItem.ItemType = forgedItem.ResolveItemType();

        message = $"★ Forged [{forgedItem.Rarity}] {forgedItem.DisplayName} (iPwr {forgedItem.ItemPower}, Lv {forgedItem.RequiredLevel})!";
        return true;
    }

    /// <summary>
    /// Returns the Finnish-inspired display name for a crafting material identifier.
    /// </summary>
    public static string GetMaterialDisplayName(string materialId)
    {
        return materialId switch
        {
            MaterialIronScraps => "Suomalmia (Bog-Iron)",
            MaterialReindeerHide => "Poronnahka (Reindeer Leather)",
            MaterialCurlyBirch => "Visakoivu (Curly Birch)",
            MaterialSilverGold => "Lapinhopea & Kulta (Silver & Gold)",
            MaterialFrostQuartz => "Routakide (Frost-Quartz Gem)",
            MaterialStormAmber => "Ukonpihka (Storm-Amber Gem)",
            MaterialRuneDust => "Loitsupöly (Rune Dust)",
            MaterialThunderFlint => "Ukonkivi (Thunder Flint)",
            MaterialSampoShard => "Sammon Sirpale (Sampo Shard)",
            MaterialHeartOfPohjola => "Pohjolan Sydän (Heart of Pohjola)",
            _ => materialId
        };
    }

    /// <summary>
    /// Returns a compact short name for tight HUD/Forge header strips.
    /// </summary>
    public static string GetMaterialShortName(string materialId)
    {
        return materialId switch
        {
            MaterialIronScraps => "Suomalmia (Iron)",
            MaterialReindeerHide => "Poronnahka (Leather)",
            MaterialCurlyBirch => "Visakoivu (Birch)",
            MaterialSilverGold => "Silver & Gold",
            MaterialFrostQuartz => "Routakide (Frost Gem)",
            MaterialStormAmber => "Ukonpihka (Storm Gem)",
            MaterialRuneDust => "Loitsupöly (Dust)",
            MaterialThunderFlint => "Ukonkivi (Flint)",
            MaterialSampoShard => "Sammon Sirpale",
            MaterialHeartOfPohjola => "Pohjolan Sydän",
            _ => materialId
        };
    }

    /// <summary>
    /// Returns a 1-line summary of the deterministic primary materials yielded by dismantling <paramref name="item"/>.
    /// </summary>
    public static string DescribeDismantleYieldShort(ItemData item)
    {
        string primary = item.Slot switch
        {
            EquipmentSlot.Boots or EquipmentSlot.Gloves => "Poronnahka (Leather)",
            EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Amulet => "Silver/Gold + Gems",
            EquipmentSlot.MainHand or EquipmentSlot.OffHand => "Suomalmia (Iron) + Visakoivu",
            EquipmentSlot.Relic => "Visakoivu + Silver/Gold",
            _ => "Suomalmia (Bog-Iron)"
        };

        string bonus = item.Rarity switch
        {
            ItemRarity.Mythic => " + Sampo Shards + Pohjolan Sydän",
            ItemRarity.Unique => " + Sammon Sirpale + Ukonkivi",
            ItemRarity.Legendary => " + Loitsupöly + Ukonkivi",
            ItemRarity.Magic => " + Loitsupöly",
            _ => ""
        };

        return $"{primary}{bonus}";
    }

    /// <summary>
    /// Builds a concise BBCode summary of what Base Stat, Dismantle Yield, and Affix stats belong to <paramref name="slot"/>.
    /// </summary>
    public static string BuildPossibleStatsSummaryBbcode(EquipmentSlot slot)
    {
        string baseStatDesc = slot switch
        {
            EquipmentSlot.MainHand => "+Weapon Attack Power (scales directly into all class skills)",
            EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Amulet =>
                "+% Elemental Resistance (grants both Cold & Lightning Resist)",
            EquipmentSlot.Relic =>
                "+Maximum Life & +25% of value as bonus Attack Power",
            _ => "+Base Physical Armor (mitigates physical hits)"
        };

        string dismantleDesc = slot switch
        {
            EquipmentSlot.Boots or EquipmentSlot.Gloves => "Poronnahka (Reindeer Leather) + Buckles/Dust",
            EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Amulet => "Lapinhopea & Kulta (Silver & Gold) + Routakide / Ukonpihka Gems",
            EquipmentSlot.MainHand or EquipmentSlot.OffHand => "Suomalmia (Bog-Iron) + Visakoivu (Curly Birch)",
            EquipmentSlot.Relic => "Visakoivu (Curly Birch) + Silver/Gold + Mythic Shards",
            _ => "Suomalmia (Bog-Iron) + Leather Lining"
        };

        var sb = new StringBuilder();
        sb.AppendLine($"[b][color=#d8b455]POSSIBLE STATS FOR {slot.ToString().ToUpperInvariant()}:[/color][/b]");
        sb.AppendLine($"[color=#f0dcad]• Intrinsic Base Stat:[/color] [color=#c8c4b8]{baseStatDesc}[/color]");
        sb.AppendLine($"[color=#e5c46b]• Dismantle (Hajota) Yield:[/color] [color=#c8c4b8]{dismantleDesc}[/color]");
        sb.AppendLine("[color=#f0dcad]• Possible Rolled Affixes (0–4):[/color] [color=#96948c]Max Life, Armor, Attack Power, Strength, Intelligence, Willpower, Dexterity, Crit, Speed, Cold/Lightning Resist, Core Skill Dmg.[/color]");
        sb.Append("[color=#61dbf5]• Blacksmith Limits:[/color] [color=#c8c4b8][b]1 Permanent Temper Mod[/b] + [b]Up to +20 Upgrades[/b] (+1%–20% All Stats).[/color]");
        return sb.ToString();
    }

    /// <summary>
    /// Dismantles (<em>Hajota</em>) an inventory item into Finnish &amp; Mythic crafting components matching its physical slot type
    /// (Iron from heavy armor/weapons, Reindeer Leather from boots/gloves, Curly Birch from staves/relics, Silver/Gold &amp; Resistance Gems from jewelry)
    /// plus rarity/upgrade essences.
    /// </summary>
    public static IReadOnlyDictionary<string, int> SalvageItem(CharacterSaveData character, Guid inventoryItemId)
    {
        ArgumentNullException.ThrowIfNull(character);

        int index = character.InventoryItems.FindIndex(item => item.InstanceId == inventoryItemId);
        if (index < 0)
        {
            return new Dictionary<string, int>();
        }

        ItemData item = character.InventoryItems[index];
        character.InventoryItems.RemoveAt(index);

        int levelBonus = Math.Max(0, item.RequiredLevel / 8);
        int upgradeRefund = item.UpgradeRank / 2;
        int rarityScale = item.Rarity switch
        {
            ItemRarity.Mythic => 5,
            ItemRarity.Unique => 4,
            ItemRarity.Legendary => 3,
            ItemRarity.Magic => 2,
            _ => 1
        };

        var gained = new Dictionary<string, int>(StringComparer.Ordinal);
        void AddMat(string id, int qty)
        {
            if (qty > 0)
            {
                gained[id] = gained.GetValueOrDefault(id, 0) + qty;
            }
        }

        // 1. Slot-Specific Base Physical Component (Witcher-style meaningful dismantling!)
        switch (item.Slot)
        {
            case EquipmentSlot.Boots:
            case EquipmentSlot.Gloves:
                AddMat(MaterialReindeerHide, 1 + rarityScale + levelBonus + upgradeRefund);
                if (item.Rarity >= ItemRarity.Magic)
                {
                    AddMat(MaterialIronScraps, 1);
                }
                break;

            case EquipmentSlot.Ring1:
            case EquipmentSlot.Ring2:
            case EquipmentSlot.Amulet:
                AddMat(MaterialSilverGold, 1 + rarityScale + (levelBonus / 2));
                bool hasCold = HasAffixStat(item, "cold_resist");
                bool hasLight = HasAffixStat(item, "lightning_resist");
                if (hasCold)
                {
                    AddMat(MaterialFrostQuartz, 1 + (item.Rarity >= ItemRarity.Unique ? 1 : 0));
                }
                if (hasLight)
                {
                    AddMat(MaterialStormAmber, 1 + (item.Rarity >= ItemRarity.Unique ? 1 : 0));
                }
                if (!hasCold && !hasLight && item.Rarity >= ItemRarity.Magic)
                {
                    AddMat(Random.Shared.Next(2) == 0 ? MaterialFrostQuartz : MaterialStormAmber, 1);
                }
                break;

            case EquipmentSlot.MainHand:
            case EquipmentSlot.OffHand:
                AddMat(MaterialIronScraps, 1 + rarityScale + levelBonus + upgradeRefund);
                AddMat(MaterialCurlyBirch, 1 + (rarityScale / 2));
                break;

            case EquipmentSlot.Relic:
                AddMat(MaterialCurlyBirch, 1 + rarityScale);
                AddMat(MaterialSilverGold, 1 + (rarityScale / 2));
                break;

            default: // Helm, Chest, Pants (Heavy Bog-Iron Armor)
                AddMat(MaterialIronScraps, 2 + rarityScale + levelBonus + upgradeRefund);
                if (item.Rarity >= ItemRarity.Magic)
                {
                    AddMat(MaterialReindeerHide, 1);
                }
                break;
        }

        // 2. Arcane & Mythic Rarity Essences
        switch (item.Rarity)
        {
            case ItemRarity.Magic:
                AddMat(MaterialRuneDust, 2 + (item.UpgradeRank / 4));
                if (item.RequiredLevel >= 8 && Random.Shared.NextDouble() < 0.28)
                {
                    AddMat(MaterialThunderFlint, 1);
                }
                break;

            case ItemRarity.Legendary:
                AddMat(MaterialRuneDust, 4 + (item.UpgradeRank / 3));
                AddMat(MaterialThunderFlint, 2 + (item.UpgradeRank >= 12 ? 1 : 0));
                if (Random.Shared.NextDouble() < 0.35)
                {
                    AddMat(MaterialSampoShard, 1);
                }
                if (item.RequiredLevel >= 14 && Random.Shared.NextDouble() < 0.20)
                {
                    AddMat(MaterialHeartOfPohjola, 1);
                }
                break;

            case ItemRarity.Unique:
                AddMat(MaterialRuneDust, 6);
                AddMat(MaterialThunderFlint, 4);
                AddMat(MaterialSampoShard, 1);
                AddMat(MaterialHeartOfPohjola, 1);
                break;

            case ItemRarity.Mythic:
                AddMat(MaterialRuneDust, 10);
                AddMat(MaterialThunderFlint, 6);
                AddMat(MaterialSampoShard, 2);
                AddMat(MaterialHeartOfPohjola, 3);
                break;
        }

        foreach ((string materialId, int amount) in gained)
        {
            character.CraftingMaterials[materialId] = character.CraftingMaterials.GetValueOrDefault(materialId, 0) + amount;
        }

        return gained;
    }

    private static bool HasAffixStat(ItemData item, string statId)
    {
        if (item.Affixes is null)
        {
            return false;
        }

        foreach (ItemAffix a in item.Affixes)
        {
            if (string.Equals(a.StatId, statId, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Bulk-salvages all unequipped bag items up to <paramref name="maxRarity"/> (skipping any upgraded or tempered items so invested gear is safe).
    /// </summary>
    public static IReadOnlyDictionary<string, int> SalvageAllByMaxRarity(
        CharacterSaveData character,
        ItemRarity maxRarity,
        out int itemsSalvaged)
    {
        ArgumentNullException.ThrowIfNull(character);
        itemsSalvaged = 0;
        var totalGained = new Dictionary<string, int>(StringComparer.Ordinal);

        var idsToSalvage = new List<Guid>();
        foreach (ItemData item in character.InventoryItems)
        {
            if (item.Rarity <= maxRarity && item.UpgradeRank == 0 && !item.IsTempered)
            {
                idsToSalvage.Add(item.InstanceId);
            }
        }

        foreach (Guid id in idsToSalvage)
        {
            IReadOnlyDictionary<string, int> piece = SalvageItem(character, id);
            if (piece.Count > 0)
            {
                itemsSalvaged++;
                foreach ((string mat, int amt) in piece)
                {
                    totalGained[mat] = totalGained.GetValueOrDefault(mat, 0) + amt;
                }
            }
        }

        return totalGained;
    }

    /// <summary>
    /// Computes the tiered material and gold cost to upgrade <paramref name="item"/> to its next <c>+1%</c> rank (<c>1..20</c>).
    /// Ranks <c>1..10</c> consume lesser materials; Ranks <c>11..20</c> require rarer Ukonkivi &amp; Pohjolan Sydän.
    /// </summary>
    public static ItemUpgradeStepCost? GetNextUpgradeCost(ItemData? item)
    {
        if (item is null || item.UpgradeRank >= MaxUpgradeRank)
        {
            return null;
        }

        int nextRank = Math.Clamp(item.UpgradeRank + 1, 1, MaxUpgradeRank);
        var mats = new List<(string MaterialId, int Amount)>();
        int gold;

        if (nextRank <= 5)
        {
            mats.Add((MaterialIronScraps, 2 + (nextRank / 2)));
            mats.Add((MaterialRuneDust, 1));
            gold = 20 + (nextRank * 10);
        }
        else if (nextRank <= 10)
        {
            mats.Add((MaterialIronScraps, 4 + (nextRank - 5)));
            mats.Add((MaterialRuneDust, 2 + ((nextRank - 6) / 2)));
            gold = 65 + ((nextRank - 5) * 18);
        }
        else if (nextRank <= 15)
        {
            mats.Add((MaterialThunderFlint, 1 + ((nextRank - 11) / 2)));
            mats.Add((MaterialRuneDust, 3));
            gold = 160 + ((nextRank - 10) * 32);
        }
        else if (nextRank <= 19)
        {
            mats.Add((MaterialThunderFlint, 3 + (nextRank - 16)));
            mats.Add((MaterialRuneDust, 5));
            gold = 330 + ((nextRank - 15) * 55);
        }
        else
        {
            mats.Add((MaterialThunderFlint, 5));
            mats.Add((MaterialHeartOfPohjola, 1));
            gold = 600;
        }

        return new ItemUpgradeStepCost(nextRank, gold, mats);
    }

    /// <summary>
    /// Checks whether <paramref name="character"/> can upgrade <paramref name="item"/> by <c>+1%</c> all stats.
    /// </summary>
    public static bool CanUpgradeItem(
        CharacterSaveData character,
        ItemData item,
        out ItemUpgradeStepCost? cost,
        out string reason)
    {
        cost = null;
        if (character is null || item is null)
        {
            reason = "Select an item first.";
            return false;
        }

        if (item.UpgradeRank >= MaxUpgradeRank)
        {
            reason = "Maximum Forged Quality reached (+20 / 20 — +20% All Stats!).";
            return false;
        }

        cost = GetNextUpgradeCost(item)!;
        if (character.Gold < cost.GoldCost)
        {
            reason = $"Requires {cost.GoldCost} Gold (Owned: {character.Gold:N0}).";
            return false;
        }

        foreach ((string matId, int reqAmt) in cost.Materials)
        {
            int owned = character.CraftingMaterials.GetValueOrDefault(matId, 0);
            if (owned < reqAmt)
            {
                reason = $"Requires {reqAmt}x {GetMaterialDisplayName(matId)} (Owned: {owned}).";
                return false;
            }
        }

        reason = $"Ready to upgrade to +{cost.TargetRank}/20 (+{cost.TargetRank}% All Stats).";
        return true;
    }

    /// <summary>
    /// Consumes tiered materials and gold to permanently increase <see cref="ItemData.UpgradeRank"/> by <c>+1</c> (<c>+1%</c> to all stats on the item).
    /// </summary>
    public static bool TryUpgradeItem(
        CharacterSaveData character,
        ItemData item,
        out string message)
    {
        if (!CanUpgradeItem(character, item, out ItemUpgradeStepCost? cost, out string reason) || cost is null)
        {
            message = reason;
            return false;
        }

        character.Gold -= cost.GoldCost;
        foreach ((string matId, int reqAmt) in cost.Materials)
        {
            character.CraftingMaterials[matId] =
                Math.Max(0, character.CraftingMaterials.GetValueOrDefault(matId, 0) - reqAmt);
        }

        item.UpgradeRank = cost.TargetRank;
        message = $"Upgraded {item.DisplayName} to +{item.UpgradeRank}/20 (+{item.UpgradeRank}% All Stats)!";
        return true;
    }

    /// <summary>
    /// Checks whether <paramref name="character"/> meets all level, gold, material, and 1-temper-per-item requirements
    /// to temper <paramref name="recipe"/> onto <paramref name="item"/>.
    /// </summary>
    public static bool CanCraftMod(
        CharacterSaveData character,
        ItemData item,
        CraftingRecipeOption recipe,
        out string reason)
    {
        if (character is null || item is null || recipe is null)
        {
            reason = "Invalid crafting target or recipe.";
            return false;
        }

        if (item.GetTemperedAffix() is { } existingTemper)
        {
            string existingText = LootGenerator.FormatStatLabel(existingTemper.StatId, item.GetEffectiveAffixValue(existingTemper));
            reason = $"Already tempered ({existingText}) — max 1 temper per item.";
            return false;
        }

        if (character.Level < recipe.RequiredCharacterLevel)
        {
            reason = $"Requires Hero Level {recipe.RequiredCharacterLevel}.";
            return false;
        }

        if (character.Gold < recipe.GoldCost)
        {
            reason = $"Requires {recipe.GoldCost} Gold.";
            return false;
        }

        int ownedMaterial = character.CraftingMaterials.GetValueOrDefault(recipe.MaterialId, 0);
        if (ownedMaterial < recipe.MaterialCost)
        {
            reason = $"Requires {recipe.MaterialCost}x {GetMaterialDisplayName(recipe.MaterialId)}.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    /// <summary>
    /// Returns the theoretical expected uniform roll for <paramref name="recipe"/>.
    /// </summary>
    public static float ComputeTheoreticalTemperMean(CraftingRecipeOption recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return (recipe.MinRoll + recipe.MaxRoll) * 0.5f;
    }

    /// <summary>
    /// Deterministically simulates <paramref name="trials"/> temper rolls on a clone of <paramref name="baseItem"/>
    /// to verify empirical mean/variance and compute expected DPS &amp; EHP gain when equipped by <paramref name="character"/>.
    /// </summary>
    public static TemperExpectedValueResult SimulateTemperExpectedValue(
        CharacterSaveData character,
        ItemData baseItem,
        CraftingRecipeOption recipe,
        int trials = 400,
        int seed = 777)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(baseItem);
        ArgumentNullException.ThrowIfNull(recipe);

        int n = Math.Max(1, trials);
        var rng = new Random(seed);
        bool isPct = IsPercentageStat(recipe.StatId);

        double sum = 0.0;
        double sumSq = 0.0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)rng.NextDouble();
            float rawRoll = recipe.MinRoll + (recipe.MaxRoll - recipe.MinRoll) * t;
            float val = isPct ? MathF.Round(rawRoll, 2) : MathF.Round(rawRoll);
            sum += val;
            sumSq += val * (double)val;
        }

        double mean = sum / n;
        double variance = Math.Max(0.0, (sumSq / n) - (mean * mean));
        float expectedRoll = ComputeTheoreticalTemperMean(recipe);

        // Compute Expected DPS & EHP delta between equipping untempered vs Expected-Roll tempered item
        List<ItemAffix> cleanAffixes = baseItem.Affixes is not null
            ? new List<ItemAffix>(baseItem.Affixes.Count + 1)
            : new List<ItemAffix>(1);
        if (baseItem.Affixes is not null)
        {
            foreach (ItemAffix a in baseItem.Affixes)
            {
                if (!a.IsCrafted)
                {
                    cleanAffixes.Add(a);
                }
            }
        }

        var untemperedClone = new ItemData
        {
            InstanceId = baseItem.InstanceId,
            TemplateId = baseItem.TemplateId,
            DisplayName = baseItem.DisplayName,
            Rarity = baseItem.Rarity,
            RequiredLevel = baseItem.RequiredLevel,
            Slot = baseItem.Slot,
            ItemType = baseItem.ResolveItemType(),
            ItemPower = baseItem.ItemPower,
            BaseStatValue = baseItem.BaseStatValue,
            UpgradeRank = baseItem.UpgradeRank,
            Affixes = new List<ItemAffix>(cleanAffixes),
            MythicLoreText = baseItem.MythicLoreText
        };

        var temperedAffixes = new List<ItemAffix>(cleanAffixes)
        {
            new()
            {
                StatId = recipe.StatId,
                Value = isPct ? MathF.Round(expectedRoll, 2) : MathF.Round(expectedRoll),
                Tier = recipe.Tier,
                IsCrafted = true
            }
        };
        var temperedClone = new ItemData
        {
            InstanceId = baseItem.InstanceId,
            TemplateId = baseItem.TemplateId,
            DisplayName = baseItem.DisplayName,
            Rarity = baseItem.Rarity,
            RequiredLevel = baseItem.RequiredLevel,
            Slot = baseItem.Slot,
            ItemType = baseItem.ResolveItemType(),
            ItemPower = baseItem.ItemPower,
            BaseStatValue = baseItem.BaseStatValue,
            UpgradeRank = baseItem.UpgradeRank,
            Affixes = temperedAffixes,
            MythicLoreText = baseItem.MythicLoreText
        };

        EquipmentComparisonDelta beforeDelta = StatCalculator.SimulateEquipDelta(character, untemperedClone, baseItem.Slot);
        EquipmentComparisonDelta afterDelta = StatCalculator.SimulateEquipDelta(character, temperedClone, baseItem.Slot);

        return new TemperExpectedValueResult(
            MinRoll: recipe.MinRoll,
            ExpectedRoll: expectedRoll,
            MaxRoll: recipe.MaxRoll,
            SimulatedMean: (float)mean,
            SimulatedStdDev: MathF.Sqrt((float)variance),
            Trials: n,
            ExpectedDpsDelta: MathF.Round(afterDelta.CandidateDps - beforeDelta.CandidateDps, 1),
            ExpectedEhpDelta: MathF.Round(afterDelta.CandidateEhp - beforeDelta.CandidateEhp));
    }

    /// <summary>
    /// Consumes gold and materials to permanently etch the single chosen temper (<c>IsCrafted = true</c>) onto <paramref name="item"/>.
    /// </summary>
    public static bool TryCraftMod(
        CharacterSaveData character,
        ItemData item,
        CraftingRecipeOption recipe,
        out string message,
        Random? rng = null)
    {
        if (!CanCraftMod(character, item, recipe, out string reason))
        {
            message = reason;
            return false;
        }

        character.Gold -= recipe.GoldCost;
        character.CraftingMaterials[recipe.MaterialId] =
            character.CraftingMaterials.GetValueOrDefault(recipe.MaterialId, 0) - recipe.MaterialCost;

        float t = (float)(rng ?? Random.Shared).NextDouble();
        float rawRoll = recipe.MinRoll + (recipe.MaxRoll - recipe.MinRoll) * t;
        bool isPercentage = IsPercentageStat(recipe.StatId);
        float rolledValue = isPercentage
            ? MathF.Round(rawRoll, 2)
            : MathF.Round(rawRoll);

        item.Affixes ??= new List<ItemAffix>();
        var craftedAffix = new ItemAffix
        {
            StatId = recipe.StatId,
            Value = rolledValue,
            Tier = recipe.Tier,
            IsCrafted = true
        };
        item.Affixes.Add(craftedAffix);

        string formattedStat = LootGenerator.FormatStatLabel(recipe.StatId, item.GetEffectiveAffixValue(craftedAffix));
        message = $"Tempered {formattedStat} onto {item.DisplayName} (1/1 Temper Slot Locked).";
        return true;
    }

    private static bool IsPercentageStat(string statId)
    {
        return statId is "crit_chance"
            or "crit_damage"
            or "move_speed"
            or "cooldown_reduction"
            or "cold_resist"
            or "lightning_resist"
            or "core_skill_damage";
    }
}

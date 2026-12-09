using System;
using System.Collections.Generic;
using Godot;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Runtime loader, normal smoother, and Nordic PBR + emission enhancer for Colab/Hunyuan3D-2
/// generated <c>.glb</c> assets stored under <c>res://Assets/Models/Generated/</c>.
/// </summary>
public static class GeneratedAssetLibrary
{
    public const string SeitaRunestone = "01_seita_runestone_game";
    public const string ProvisionBarrel = "02_iron_hooped_barrel_game";
    public const string ClassStrongbox = "03_class_strongbox_game";
    public const string BogIronWarhammer = "04_bog_iron_warhammer_game";
    public const string RovakylaVillageWell = "05_rovakyla_village_well_game";
    public const string LaplandCandleSpruce = "06_lapland_candle_spruce_game";
    public const string HirsiLogCabin = "07_hirsi_log_cabin_game";
    public const string FrozenVikingDrakkar = "08_frozen_viking_drakkar_game";
    public const string SoturiWarriorApose = "09_soturi_warrior_apose_game";
    public const string VornaIronAntleredWarden = "10_vorna_iron_antlered_warden_game";

    // Run 2 (Sauna v2) assets
    public const string BarrelOakV2 = "01_barrel_oak_v2_game";
    public const string SmithyHornedAnvil = "02_smithy_horned_anvil_game";
    public const string RunicTreasureCache = "03_runic_treasure_cache_game";
    public const string VikingShieldAndAxe = "04_viking_shield_and_axe_game";
    public const string KultajokiGoldSluice = "05_kultajoki_gold_sluice_game";
    public const string CursedAntlerCairn = "06_cursed_antler_cairn_game";
    public const string GraniteWaystoneArch = "07_granite_waystone_arch_game";
    public const string JoulupukkiCarvedSleigh = "08_joulupukki_carved_sleigh_game";
    public const string DraugrFrostChampion = "09_draugr_frost_champion_game";
    public const string VornaWardenV2Sharp = "10_vorna_warden_v2_sharp_game";

    // Run 3 (D&D Monsters Wave 1) assets
    public const string IceMephit = "r03_01_ice_mephit_game";
    public const string WinterWolf = "r03_02_winter_wolf_game";
    public const string Owlbear = "r03_03_owlbear_game";
    public const string Banshee = "r03_04_banshee_game";
    public const string FrostTroll = "r03_05_frost_troll_game";
    public const string FrostGiant = "r03_06_frost_giant_game";
    public const string AbominableYeti = "r03_07_abominable_yeti_game";
    public const string BarrowWight = "r03_08_barrow_wight_game";
    public const string Remorhaz = "r03_09_remorhaz_game";
    public const string YoungWhiteDragon = "r03_10_young_white_dragon_game";

    // Run 4 (D&D Monsters Wave 2 — Undead, Blights & Fey) assets
    public const string WillOWisp = "r04_01_will_o_wisp_game";
    public const string TwigBlight = "r04_02_twig_blight_game";
    public const string NeedleBlight = "r04_03_needle_blight_game";
    public const string VineBlight = "r04_04_vine_blight_game";
    public const string SkeletonWarrior = "r04_05_skeleton_warrior_game";
    public const string GhoulStalker = "r04_06_ghoul_stalker_game";
    public const string WraithReaper = "r04_07_wraith_reaper_game";
    public const string RevenantKnight = "r04_08_revenant_knight_game";
    public const string GreenHag = "r04_09_green_hag_game";
    public const string IceDevil = "r04_10_ice_devil_game";

    // Run 5 (D&D Monsters Wave 3 — Beasts, Werebeasts & Wilderness Titans) assets
    public const string DireTimberWolf = "r05_01_dire_timber_wolf_game";
    public const string KontioGrizzlyBear = "r05_02_kontio_grizzly_bear_game";
    public const string AhmaWolverine = "r05_03_ahma_wolverine_game";
    public const string SaberToothedTiger = "r05_04_saber_toothed_tiger_game";
    public const string GiantElk = "r05_05_giant_elk_game";
    public const string WerewolfBerserker = "r05_06_werewolf_berserker_game";
    public const string WerebearGuardian = "r05_07_werebear_guardian_game";
    public const string Manticore = "r05_08_manticore_game";
    public const string ArcticMammoth = "r05_09_arctic_mammoth_game";
    public const string FrostTreant = "r05_10_frost_treant_game";

    // Run 6 (Nordic Raiders, Cultists & Reindeer Mounts) assets
    public const string OutlawHighwayman = "r06_01_outlaw_highwayman_game";
    public const string VikingFjordRaider = "r06_02_viking_fjord_raider_game";
    public const string VikingHuscarlShield = "r06_03_viking_huscarl_shield_game";
    public const string LouhiFrostCultist = "r06_04_louhi_frost_cultist_game";
    public const string RimeSwornGeneral = "r06_05_rime_sworn_general_game";
    public const string ValkkoReindeerMount = "r06_06_valkko_reindeer_mount_game";
    public const string ArmoredWarReindeer = "r06_07_armored_war_reindeer_game";
    public const string OutlawArcher = "r06_08_outlaw_archer_game";
    public const string SeitaShamanElder = "r06_09_seita_shaman_elder_game";
    public const string BloodOathExecutioner = "r06_10_blood_oath_executioner_game";

    // Run 7 (Heroes, Companion Classes & Rovakylä NPCs) assets
    public const string TietajaSorcererHero = "r07_01_tietaja_sorcerer_hero_game";
    public const string SoturiBerserkerAlt = "r07_02_soturi_berserker_alt_game";
    public const string IlmariBlacksmithNpc = "r07_03_ilmari_blacksmith_npc_game";
    public const string UkkoJoulupukkiNpc = "r07_04_ukko_joulupukki_npc_game";
    public const string AinoHealerShamanNpc = "r07_05_aino_healer_shaman_npc_game";
    public const string JarlElderChieftainNpc = "r07_06_jarl_elder_chieftain_npc_game";
    public const string KultajokiProspectorNpc = "r07_07_kultajoki_prospector_npc_game";
    public const string FrontierScoutRangerNpc = "r07_08_frontier_scout_ranger_npc_game";
    public const string TavernSkaldBardNpc = "r07_09_tavern_skald_bard_npc_game";
    public const string FrozenSeerOracleNpc = "r07_10_frozen_seer_oracle_npc_game";

    // Run 8 (Nordic & Sampo Melee Weapons Arsenal) assets
    public const string BeardedHandAxe = "r08_01_bearded_hand_axe_game";
    public const string DaneGreataxe = "r08_02_dane_greataxe_game";
    public const string UlfberhtLongsword = "r08_03_ulfberht_longsword_game";
    public const string SeaxHuntingDagger = "r08_04_seax_hunting_dagger_game";
    public const string IronWingedSpear = "r08_05_iron_winged_spear_game";
    public const string FrostRuneGreatsword = "r08_06_frost_rune_greatsword_game";
    public const string SampoForgedMaul = "r08_07_sampo_forged_maul_game";
    public const string SpikedMorningstar = "r08_08_spiked_morningstar_game";
    public const string JotunnFrostCleaver = "r08_09_jotunn_frost_cleaver_game";
    public const string TwinCurvedRaiderBlades = "r08_10_twin_curved_raider_blades_game";

    // Run 9 (Magic Staves, Shields & Sampo Quest Relics) assets
    public const string BirchShamanStaff = "r09_01_birch_shaman_staff_game";
    public const string FrostCrystalScepter = "r09_02_frost_crystal_scepter_game";
    public const string ThunderAmberStaff = "r09_03_thunder_amber_staff_game";
    public const string AntlerTotemFocus = "r09_04_antler_totem_focus_game";
    public const string RuneEtchedWand = "r09_05_rune_etched_wand_game";
    public const string IronRimmedRoundShield = "r09_06_iron_rimmed_round_shield_game";
    public const string FrostKiteTowerShield = "r09_07_frost_kite_tower_shield_game";
    public const string SampoFragmentRelic = "r09_08_sampo_fragment_relic_game";
    public const string UkonkiviThunderStone = "r09_09_ukonkivi_thunder_stone_game";
    public const string KorvatunturiSleighBell = "r09_10_korvatunturi_sleigh_bell_game";

    // Run 10 (Rovakylä Village Buildings & Town Landmarks) assets
    public const string NordicMeadHallLonghouse = "r10_01_nordic_mead_hall_longhouse_game";
    public const string BlacksmithForgeHearth = "r10_02_blacksmith_forge_hearth_game";
    public const string TimberSmithyPavilion = "r10_03_timber_smithy_pavilion_game";
    public const string LaplandSaunaHut = "r10_04_lapland_sauna_hut_game";
    public const string ElevatedFoodStorehouseAitta = "r10_05_elevated_food_storehouse_aitta_game";
    public const string WoodenWatchtowerSmall = "r10_06_wooden_watchtower_small_game";
    public const string PalisadeGatehouseArch = "r10_07_palisade_gatehouse_arch_game";
    public const string ReindeerPaddockShelter = "r10_08_reindeer_paddock_shelter_game";
    public const string CoveredMarketStall = "r10_09_covered_market_stall_game";
    public const string WoodenPierBoathouse = "r10_10_wooden_pier_boathouse_game";

    // Run 11 (Village, Smithy & Camp Environmental Props) assets
    public const string TimberSupplyHandcart = "r11_01_timber_supply_handcart_game";
    public const string WolfPeltDryingRack = "r11_02_wolf_pelt_drying_rack_game";
    public const string ChoppingBlockWithAxe = "r11_03_chopping_block_with_axe_game";
    public const string WhetstoneGrindstone = "r11_04_whetstone_grindstone_game";
    public const string LeatherForgeBellows = "r11_05_leather_forge_bellows_game";
    public const string IronCauldronCampfire = "r11_06_iron_cauldron_campfire_game";
    public const string WeaponAndArmorRack = "r11_07_weapon_and_armor_rack_game";
    public const string StackedFirewoodShelter = "r11_08_stacked_firewood_shelter_game";
    public const string NordicFeastTableBench = "r11_09_nordic_feast_table_bench_game";
    public const string HangingIronLanternPost = "r11_10_hanging_iron_lantern_post_game";

    // Run 12 (Occupied Strongholds & Outpost Fortifications) assets
    public const string KainuuStoneWatchtower = "r12_01_kainuu_stone_watchtower_game";
    public const string SpikedTimberPalisadeWall = "r12_02_spiked_timber_palisade_wall_game";
    public const string RaiderWarTentCanvas = "r12_03_raider_war_tent_canvas_game";
    public const string IronBrazierWarBeacon = "r12_04_iron_brazier_war_beacon_game";
    public const string SkullBannerWarTotem = "r12_05_skull_banner_war_totem_game";
    public const string BarricadeChevalDeFrise = "r12_06_barricade_cheval_de_frise_game";
    public const string IronMineTunnelPortal = "r12_07_iron_mine_tunnel_portal_game";
    public const string OreMinecartLoaded = "r12_08_ore_minecart_loaded_game";
    public const string WoodenGuardCatwalk = "r12_09_wooden_guard_catwalk_game";
    public const string CaptiveIronCageGibbet = "r12_10_captive_iron_cage_gibbet_game";

    // Run 13 (Finnish Lapland Trees, Ruska Birch & Mire Flora) assets
    public const string RuskaGoldenBirchTree = "r13_01_ruska_golden_birch_tree_game";
    public const string GnarledScotsPineTree = "r13_02_gnarled_scots_pine_tree_game";
    public const string DeadMireSnagTree = "r13_03_dead_mire_snag_tree_game";
    public const string SnowBentDwarfSpruce = "r13_04_snow_bent_dwarf_spruce_game";
    public const string FallenMossyPineLog = "r13_05_fallen_mossy_pine_log_game";
    public const string ArcticJuniperBush = "r13_06_arctic_juniper_bush_game";
    public const string FrozenReedCluster = "r13_07_frozen_reed_cluster_game";
    public const string GlowingFrostMushroomCluster = "r13_08_glowing_frost_mushroom_cluster_game";
    public const string AncientHollowOakStump = "r13_09_ancient_hollow_oak_stump_game";
    public const string CorruptedBlightTree = "r13_10_corrupted_blight_tree_game";

    // Run 14 (Lapland Boulders, Bridges, Barrow Ruins & Cliffs) assets
    public const string ArchedTimberRiverBridge = "r14_01_arched_timber_river_bridge_game";
    public const string MossyGraniteBoulderCluster = "r14_02_mossy_granite_boulder_cluster_game";
    public const string JaggedPermafrostIceSpire = "r14_03_jagged_permafrost_ice_spire_game";
    public const string GoldVeinQuartzOutcrop = "r14_04_gold_vein_quartz_outcrop_game";
    public const string AncientBarrowMoundEntrance = "r14_05_ancient_barrow_mound_entrance_game";
    public const string CrumbledStoneWallRuin = "r14_06_crumbled_stone_wall_ruin_game";
    public const string RunicRoadsideSignpost = "r14_07_runic_roadside_signpost_game";
    public const string WoodenMireBoardwalkSection = "r14_08_wooden_mire_boardwalk_section_game";
    public const string NordicStoneOfferingAltar = "r14_09_nordic_stone_offering_altar_game";
    public const string FrozenWaterfallIceCliff = "r14_10_frozen_waterfall_ice_cliff_game";

    // Run 15 (Elder Challenge Rifts & Barrow Dungeon Interior) assets
    public const string ElderRiftPortalObelisk = "r15_01_elder_rift_portal_obelisk_game";
    public const string CarvedDraugrSarcophagus = "r15_02_carved_draugr_sarcophagus_game";
    public const string CryptSkullPillar = "r15_03_crypt_skull_pillar_game";
    public const string FrozenIronPortcullisGate = "r15_04_frozen_iron_portcullis_gate_game";
    public const string GoldenMasteryChest = "r15_05_golden_mastery_chest_game";
    public const string CursedSoulBrazier = "r15_06_cursed_soul_brazier_game";
    public const string AncientStoneThrone = "r15_07_ancient_stone_throne_game";
    public const string RitualBloodFontBasin = "r15_08_ritual_blood_font_basin_game";
    public const string HangingChainCage = "r15_09_hanging_chain_cage_game";
    public const string CrackedRuneFloorPedestal = "r15_10_cracked_rune_floor_pedestal_game";

    // Run 16 (Routamuuri Black Wall & Vorna Crucible Gate) assets
    public const string RoutamuuriGateDoors = "r16_01_routamuuri_gate_doors_game";
    public const string RoutamuuriBastionTower = "r16_02_routamuuri_bastion_tower_game";
    public const string BlackStoneWallSegment = "r16_03_black_stone_wall_segment_game";
    public const string FrozenWardenStatueColossus = "r16_04_frozen_warden_statue_colossus_game";
    public const string PermafrostCrucibleObelisk = "r16_05_permafrost_crucible_obelisk_game";
    public const string IceChainedIronAnchor = "r16_06_ice_chained_iron_anchor_game";
    public const string ShatteredFrostMonolith = "r16_07_shattered_frost_monolith_game";
    public const string AncientWarHornPedestal = "r16_08_ancient_war_horn_pedestal_game";
    public const string GlacialCrevasseBridge = "r16_09_glacial_crevasse_bridge_game";
    public const string VornaTrophyAntlerThrone = "r16_10_vorna_trophy_antler_throne_game";

    // Run 17 (Act II Teasers, World Loot Pickups & Crafting Ores) assets
    public const string FrostCrystalCitadelSpire = "r17_01_frost_crystal_citadel_spire_game";
    public const string JotunnIceTotemPillar = "r17_02_jotunn_ice_totem_pillar_game";
    public const string SunkenLongshipMastWreck = "r17_03_sunken_longship_mast_wreck_game";
    public const string LeatherLootSatchelDrop = "r17_04_leather_loot_satchel_drop_game";
    public const string LegendaryRunedCofferDrop = "r17_05_legendary_runed_coffer_drop_game";
    public const string CrimsonHealthElixirFlask = "r17_06_crimson_health_elixir_flask_game";
    public const string FrostQuartzGemCluster = "r17_07_frost_quartz_gem_cluster_game";
    public const string BogIronIngotStack = "r17_08_bog_iron_ingot_stack_game";
    public const string GoldCoinPouchPile = "r17_09_gold_coin_pouch_pile_game";
    public const string AncientCraftingScrollCase = "r17_10_ancient_crafting_scroll_case_game";

    public static readonly string[] AllAssetIds =
    {
        SeitaRunestone,
        ProvisionBarrel,
        ClassStrongbox,
        BogIronWarhammer,
        RovakylaVillageWell,
        LaplandCandleSpruce,
        HirsiLogCabin,
        FrozenVikingDrakkar,
        SoturiWarriorApose,
        VornaIronAntleredWarden,
        BarrelOakV2,
        SmithyHornedAnvil,
        RunicTreasureCache,
        VikingShieldAndAxe,
        KultajokiGoldSluice,
        CursedAntlerCairn,
        GraniteWaystoneArch,
        JoulupukkiCarvedSleigh,
        DraugrFrostChampion,
        VornaWardenV2Sharp,
        IceMephit,
        WinterWolf,
        Owlbear,
        Banshee,
        FrostTroll,
        FrostGiant,
        AbominableYeti,
        BarrowWight,
        Remorhaz,
        YoungWhiteDragon,
        WillOWisp,
        TwigBlight,
        NeedleBlight,
        VineBlight,
        SkeletonWarrior,
        GhoulStalker,
        WraithReaper,
        RevenantKnight,
        GreenHag,
        IceDevil,
        DireTimberWolf,
        KontioGrizzlyBear,
        AhmaWolverine,
        SaberToothedTiger,
        GiantElk,
        WerewolfBerserker,
        WerebearGuardian,
        Manticore,
        ArcticMammoth,
        FrostTreant,
        OutlawHighwayman,
        VikingFjordRaider,
        VikingHuscarlShield,
        LouhiFrostCultist,
        RimeSwornGeneral,
        ValkkoReindeerMount,
        ArmoredWarReindeer,
        OutlawArcher,
        SeitaShamanElder,
        BloodOathExecutioner,
        TietajaSorcererHero,
        SoturiBerserkerAlt,
        IlmariBlacksmithNpc,
        UkkoJoulupukkiNpc,
        AinoHealerShamanNpc,
        JarlElderChieftainNpc,
        KultajokiProspectorNpc,
        FrontierScoutRangerNpc,
        TavernSkaldBardNpc,
        FrozenSeerOracleNpc,
        BeardedHandAxe,
        DaneGreataxe,
        UlfberhtLongsword,
        SeaxHuntingDagger,
        IronWingedSpear,
        FrostRuneGreatsword,
        SampoForgedMaul,
        SpikedMorningstar,
        JotunnFrostCleaver,
        TwinCurvedRaiderBlades,
        BirchShamanStaff,
        FrostCrystalScepter,
        ThunderAmberStaff,
        AntlerTotemFocus,
        RuneEtchedWand,
        IronRimmedRoundShield,
        FrostKiteTowerShield,
        SampoFragmentRelic,
        UkonkiviThunderStone,
        KorvatunturiSleighBell,
        NordicMeadHallLonghouse,
        BlacksmithForgeHearth,
        TimberSmithyPavilion,
        LaplandSaunaHut,
        ElevatedFoodStorehouseAitta,
        WoodenWatchtowerSmall,
        PalisadeGatehouseArch,
        ReindeerPaddockShelter,
        CoveredMarketStall,
        WoodenPierBoathouse,
        TimberSupplyHandcart,
        WolfPeltDryingRack,
        ChoppingBlockWithAxe,
        WhetstoneGrindstone,
        LeatherForgeBellows,
        IronCauldronCampfire,
        WeaponAndArmorRack,
        StackedFirewoodShelter,
        NordicFeastTableBench,
        HangingIronLanternPost,
        KainuuStoneWatchtower,
        SpikedTimberPalisadeWall,
        RaiderWarTentCanvas,
        IronBrazierWarBeacon,
        SkullBannerWarTotem,
        BarricadeChevalDeFrise,
        IronMineTunnelPortal,
        OreMinecartLoaded,
        WoodenGuardCatwalk,
        CaptiveIronCageGibbet,
        RuskaGoldenBirchTree,
        GnarledScotsPineTree,
        DeadMireSnagTree,
        SnowBentDwarfSpruce,
        FallenMossyPineLog,
        ArcticJuniperBush,
        FrozenReedCluster,
        GlowingFrostMushroomCluster,
        AncientHollowOakStump,
        CorruptedBlightTree,
        ArchedTimberRiverBridge,
        MossyGraniteBoulderCluster,
        JaggedPermafrostIceSpire,
        GoldVeinQuartzOutcrop,
        AncientBarrowMoundEntrance,
        CrumbledStoneWallRuin,
        RunicRoadsideSignpost,
        WoodenMireBoardwalkSection,
        NordicStoneOfferingAltar,
        FrozenWaterfallIceCliff,
        ElderRiftPortalObelisk,
        CarvedDraugrSarcophagus,
        CryptSkullPillar,
        FrozenIronPortcullisGate,
        GoldenMasteryChest,
        CursedSoulBrazier,
        AncientStoneThrone,
        RitualBloodFontBasin,
        HangingChainCage,
        CrackedRuneFloorPedestal,
        RoutamuuriGateDoors,
        RoutamuuriBastionTower,
        BlackStoneWallSegment,
        FrozenWardenStatueColossus,
        PermafrostCrucibleObelisk,
        IceChainedIronAnchor,
        ShatteredFrostMonolith,
        AncientWarHornPedestal,
        GlacialCrevasseBridge,
        VornaTrophyAntlerThrone,
        FrostCrystalCitadelSpire,
        JotunnIceTotemPillar,
        SunkenLongshipMastWreck,
        LeatherLootSatchelDrop,
        LegendaryRunedCofferDrop,
        CrimsonHealthElixirFlask,
        FrostQuartzGemCluster,
        BogIronIngotStack,
        GoldCoinPouchPile,
        AncientCraftingScrollCase
    };

    private const string GeneratedBaseResPath = "res://Assets/Models/Generated/";

    private sealed record CachedSurfacePart(ArrayMesh Mesh, StandardMaterial3D Material, Transform3D LocalTransform);

    private static readonly Dictionary<string, List<CachedSurfacePart>?> _cache = new(StringComparer.Ordinal);

    /// <summary>
    /// Instantiates a cached <see cref="Node3D"/> hierarchy containing smoothed <see cref="MeshInstance3D"/> surfaces
    /// and tuned PBR + emission materials for <paramref name="assetId"/>, or returns <c>null</c> if unavailable.
    /// </summary>
    public static Node3D? InstantiateAsset(string assetId, Vector3 scale, string? nodeName = null)
    {
        List<CachedSurfacePart>? parts = GetOrLoadCachedTemplate(assetId);
        if (parts is null || parts.Count == 0)
        {
            return null;
        }

        Node3D container = new()
        {
            Name = nodeName ?? assetId,
            Scale = scale
        };

        for (int i = 0; i < parts.Count; i++)
        {
            CachedSurfacePart part = parts[i];
            MeshInstance3D mi = new()
            {
                Name = $"Part_{i}",
                Mesh = part.Mesh,
                MaterialOverride = part.Material,
                Transform = part.LocalTransform
            };
            container.AddChild(mi);
        }

        return container;
    }

    /// <summary>
    /// Creates GPU-instanced <see cref="MultiMeshInstance3D"/> batches (optionally partitioned into spatial grid chunks
    /// with per-chunk frustum culling &amp; <c>VisibilityRangeEnd</c>) for placing many copies of a sculpted GLB asset.
    /// </summary>
    public static List<MultiMeshInstance3D> CreateBatchedMultiMeshInstances(
        string assetId,
        IReadOnlyList<Transform3D> worldTransforms,
        string namePrefix,
        GeometryInstance3D.ShadowCastingSetting shadowSetting = GeometryInstance3D.ShadowCastingSetting.On,
        float cellSizeMeters = 0f,
        float visibilityRangeEnd = 0f,
        float visibilityRangeMargin = 18f)
    {
        var batches = new List<MultiMeshInstance3D>();
        if (worldTransforms.Count == 0)
        {
            return batches;
        }

        List<CachedSurfacePart>? parts = GetOrLoadCachedTemplate(assetId);
        if (parts is null || parts.Count == 0)
        {
            return batches;
        }

        if (cellSizeMeters > 1.0f)
        {
            var cells = new Dictionary<(int Cx, int Cz), List<Transform3D>>();
            for (int i = 0; i < worldTransforms.Count; i++)
            {
                Transform3D t = worldTransforms[i];
                int cx = Mathf.FloorToInt(t.Origin.X / cellSizeMeters);
                int cz = Mathf.FloorToInt(t.Origin.Z / cellSizeMeters);
                var key = (cx, cz);
                if (!cells.TryGetValue(key, out List<Transform3D>? list))
                {
                    list = new List<Transform3D>(16);
                    cells[key] = list;
                }
                list.Add(t);
            }

            foreach (KeyValuePair<(int Cx, int Cz), List<Transform3D>> cell in cells)
            {
                (int cx, int cz) = cell.Key;
                List<Transform3D> cellTransforms = cell.Value;
                Vector3 cellCenter = new((cx + 0.5f) * cellSizeMeters, 0f, (cz + 0.5f) * cellSizeMeters);

                for (int p = 0; p < parts.Count; p++)
                {
                    CachedSurfacePart part = parts[p];
                    var mm = new MultiMesh
                    {
                        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                        Mesh = part.Mesh,
                        InstanceCount = cellTransforms.Count
                    };

                    for (int i = 0; i < cellTransforms.Count; i++)
                    {
                        Transform3D local = cellTransforms[i] * part.LocalTransform;
                        local.Origin -= cellCenter;
                        mm.SetInstanceTransform(i, local);
                    }

                    var mmi = new MultiMeshInstance3D
                    {
                        Name = $"{namePrefix}_C{cx}_{cz}_Part{p}",
                        Position = cellCenter,
                        Multimesh = mm,
                        MaterialOverride = part.Material,
                        CastShadow = shadowSetting
                    };
                    if (visibilityRangeEnd > 0f)
                    {
                        mmi.VisibilityRangeEnd = visibilityRangeEnd;
                        mmi.VisibilityRangeEndMargin = visibilityRangeMargin;
                        mmi.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self;
                    }
                    batches.Add(mmi);
                }
            }

            return batches;
        }

        for (int p = 0; p < parts.Count; p++)
        {
            CachedSurfacePart part = parts[p];
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = part.Mesh,
                InstanceCount = worldTransforms.Count
            };

            for (int i = 0; i < worldTransforms.Count; i++)
            {
                mm.SetInstanceTransform(i, worldTransforms[i] * part.LocalTransform);
            }

            var mmi = new MultiMeshInstance3D
            {
                Name = $"{namePrefix}_Part{p}",
                Multimesh = mm,
                MaterialOverride = part.Material,
                CastShadow = shadowSetting
            };
            if (visibilityRangeEnd > 0f)
            {
                mmi.VisibilityRangeEnd = visibilityRangeEnd;
                mmi.VisibilityRangeEndMargin = visibilityRangeMargin;
                mmi.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self;
            }
            batches.Add(mmi);
        }

        return batches;
    }

    /// <summary>
    /// Verifies that all registered <c>.glb</c> files load cleanly via <see cref="GltfDocument"/>,
    /// contain valid triangle geometry, and carry embedded albedo textures (even in headless mode).
    /// </summary>
    public static bool VerifyAllAssetsLoadable(out string diagnosticSummary)
    {
        int totalTris = 0;
        int loadedCount = 0;
        foreach (string assetId in AllAssetIds)
        {
            List<CachedSurfacePart>? parts = GetOrLoadCachedTemplate(assetId);
            if (parts is null || parts.Count == 0)
            {
                diagnosticSummary = $"Failed to load generated asset '{assetId}'.";
                return false;
            }

            int assetTris = 0;
            bool hasAlbedo = false;
            foreach (CachedSurfacePart part in parts)
            {
                assetTris += part.Mesh.GetFaces().Length / 3;
                if (part.Material.AlbedoTexture is not null)
                {
                    hasAlbedo = true;
                }
            }

            if (assetTris <= 0 || !hasAlbedo)
            {
                diagnosticSummary = $"Asset '{assetId}' invalid: tris={assetTris}, hasAlbedo={hasAlbedo}.";
                return false;
            }

            totalTris += assetTris;
            loadedCount++;
        }

        diagnosticSummary = $"{loadedCount}/{AllAssetIds.Length} GLBs verified ({totalTris:N0} total smoothed tris)";
        return true;
    }

    private static readonly string[] FullPbrHeroAssetIds =
    {
        IlmariBlacksmithNpc,
        UkkoJoulupukkiNpc,
        AinoHealerShamanNpc,
        JarlElderChieftainNpc,
        KultajokiProspectorNpc,
        FrozenSeerOracleNpc,
        VornaWardenV2Sharp,
        RimeSwornGeneral,
        DraugrFrostChampion,
        FrostGiant,
        DireTimberWolf,
        WinterWolf,
        KontioGrizzlyBear,
        Owlbear,
        FrostTroll,
        ValkkoReindeerMount,
        SoturiWarriorApose,
        TietajaSorcererHero,
        SoturiBerserkerAlt,
        Banshee
    };

    /// <summary>
    /// Verifies that all 20 Hunyuan3D-2.1 upgraded character, boss, creature, and mount GLBs
    /// contain embedded Albedo, Roughness, and Metallic PBR textures.
    /// </summary>
    public static bool VerifyFullPbrHeroAssets(out string diagnosticSummary)
    {
        int verifiedCount = 0;
        int totalTris = 0;
        foreach (string assetId in FullPbrHeroAssetIds)
        {
            List<CachedSurfacePart>? parts = GetOrLoadCachedTemplate(assetId);
            if (parts is null || parts.Count == 0)
            {
                diagnosticSummary = $"Full-PBR hero asset '{assetId}' failed to load.";
                return false;
            }

            bool hasAlbedo = false;
            bool hasRoughness = false;
            bool hasMetallic = false;
            int assetTris = 0;
            foreach (CachedSurfacePart part in parts)
            {
                assetTris += part.Mesh.GetFaces().Length / 3;
                if (part.Material.AlbedoTexture is not null) hasAlbedo = true;
                if (part.Material.RoughnessTexture is not null) hasRoughness = true;
                if (part.Material.MetallicTexture is not null) hasMetallic = true;
            }

            if (assetTris <= 0 || !hasAlbedo || !hasRoughness || !hasMetallic)
            {
                diagnosticSummary = $"Full-PBR hero asset '{assetId}' incomplete: tris={assetTris}, albedo={hasAlbedo}, rough={hasRoughness}, metal={hasMetallic}.";
                return false;
            }

            totalTris += assetTris;
            verifiedCount++;
        }

        diagnosticSummary = $"{verifiedCount}/{FullPbrHeroAssetIds.Length} Full-PBR Hunyuan3D-2.1 assets verified ({totalTris:N0} smoothed tris, Albedo+MetallicRoughness)";
        return true;
    }

    private static List<CachedSurfacePart>? GetOrLoadCachedTemplate(string assetId)
    {
        if (_cache.TryGetValue(assetId, out List<CachedSurfacePart>? cached))
        {
            return cached;
        }

        string resPath = $"{GeneratedBaseResPath}{assetId}.glb";
        Node? root = null;

        // Raw .glb bytes are present in dev workspace; exported .pck builds remap .glb -> imported PackedScene (.scn).
        if (FileAccess.FileExists(resPath))
        {
            byte[] bytes = FileAccess.GetFileAsBytes(resPath);
            if (bytes.Length > 0)
            {
                using var doc = new GltfDocument();
                using var state = new GltfState();
                Error err = doc.AppendFromBuffer(bytes, string.Empty, state);
                if (err == Error.Ok)
                {
                    root = doc.GenerateScene(state);
                }
                else
                {
                    GD.PushWarning($"[GeneratedAssetLibrary] AppendFromBuffer failed for {resPath}: {err}");
                }
            }
        }

        if (root is null && ResourceLoader.Exists(resPath))
        {
            PackedScene? packed = ResourceLoader.Load<PackedScene>(resPath);
            root = packed?.Instantiate();
        }

        if (root is null)
        {
            _cache[assetId] = null;
            return null;
        }

        var parts = new List<CachedSurfacePart>();
        try
        {
            CollectMeshParts(root, root, assetId, parts);
        }
        finally
        {
            root.Free();
        }

        _cache[assetId] = parts.Count > 0 ? parts : null;
        return _cache[assetId];
    }

    private static void CollectMeshParts(Node root, Node current, string assetId, List<CachedSurfacePart> parts)
    {
        if (current is MeshInstance3D mi && mi.Mesh is not null && mi.Mesh.GetSurfaceCount() > 0)
        {
            Transform3D relativeXform = ComputeTransformRelativeTo(root, mi);
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                ArrayMesh? smoothed = BuildSmoothMesh(mi.Mesh, s, creaseDegrees: 48f);
                if (smoothed is null)
                {
                    continue;
                }

                Material? rawMat = mi.GetActiveMaterial(s) ?? mi.Mesh.SurfaceGetMaterial(s);
                BaseMaterial3D? rawBaseMat = rawMat as BaseMaterial3D;
                StandardMaterial3D tunedMat = BuildEnhancedMaterial(assetId, rawBaseMat);
                parts.Add(new CachedSurfacePart(smoothed, tunedMat, relativeXform));
            }
        }

        foreach (Node child in current.GetChildren())
        {
            CollectMeshParts(root, child, assetId, parts);
        }
    }

    private static Transform3D ComputeTransformRelativeTo(Node root, Node3D target)
    {
        Transform3D xform = Transform3D.Identity;
        Node? cursor = target;
        while (cursor is not null && cursor != root)
        {
            if (cursor is Node3D n3)
            {
                xform = n3.Transform * xform;
            }
            cursor = cursor.GetParent();
        }
        return xform;
    }

    private static ArrayMesh? BuildSmoothMesh(Mesh srcMesh, int surfaceIndex, float creaseDegrees)
    {
        Godot.Collections.Array arrays = srcMesh.SurfaceGetArrays(surfaceIndex);
        if (arrays.Count <= (int)Mesh.ArrayType.Vertex)
        {
            return null;
        }

        Vector3[] verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        if (verts.Length < 3)
        {
            return null;
        }

        Vector2[] uvs = arrays.Count > (int)Mesh.ArrayType.TexUV
            ? arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array()
            : Array.Empty<Vector2>();
        bool hasUvs = uvs.Length == verts.Length;

        int[] indices = arrays.Count > (int)Mesh.ArrayType.Index
            ? arrays[(int)Mesh.ArrayType.Index].AsInt32Array()
            : Array.Empty<int>();

        int triCount = indices.Length >= 3 ? indices.Length / 3 : verts.Length / 3;
        if (triCount <= 0)
        {
            return null;
        }

        Vector3[] weightedFaceNormals = new Vector3[triCount];
        Vector3[] unitFaceNormals = new Vector3[triCount];
        var posBuckets = new Dictionary<(int X, int Y, int Z), List<int>>(verts.Length);

        for (int t = 0; t < triCount; t++)
        {
            int i0 = indices.Length >= 3 ? indices[t * 3] : t * 3;
            int i1 = indices.Length >= 3 ? indices[t * 3 + 1] : t * 3 + 1;
            int i2 = indices.Length >= 3 ? indices[t * 3 + 2] : t * 3 + 2;

            Vector3 p0 = verts[i0];
            Vector3 p1 = verts[i1];
            Vector3 p2 = verts[i2];

            // Compute area-weighted triangle normal using standard counter-clockwise winding.
            Vector3 cross = (p2 - p0).Cross(p1 - p0);
            float lenSq = cross.LengthSquared();
            weightedFaceNormals[t] = cross;
            unitFaceNormals[t] = lenSq > 1e-12f ? cross / MathF.Sqrt(lenSq) : Vector3.Up;

            AddFaceToPosBucket(posBuckets, p0, t);
            AddFaceToPosBucket(posBuckets, p1, t);
            AddFaceToPosBucket(posBuckets, p2, t);
        }

        float cosThreshold = MathF.Cos(Mathf.DegToRad(creaseDegrees));
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int t = 0; t < triCount; t++)
        {
            Vector3 refNormal = unitFaceNormals[t];
            for (int c = 0; c < 3; c++)
            {
                int idx = indices.Length >= 3 ? indices[t * 3 + c] : t * 3 + c;
                Vector3 pos = verts[idx];
                Vector3 smooth = weightedFaceNormals[t];

                if (posBuckets.TryGetValue(QuantizePos(pos), out List<int>? incidentFaces))
                {
                    Vector3 accum = Vector3.Zero;
                    for (int k = 0; k < incidentFaces.Count; k++)
                    {
                        int otherFace = incidentFaces[k];
                        if (unitFaceNormals[otherFace].Dot(refNormal) >= cosThreshold)
                        {
                            accum += weightedFaceNormals[otherFace];
                        }
                    }

                    if (accum.LengthSquared() > 1e-12f)
                    {
                        smooth = accum;
                    }
                }

                Vector3 finalNormal = smooth.LengthSquared() > 1e-12f ? smooth.Normalized() : Vector3.Up;
                st.SetNormal(finalNormal);
                if (hasUvs)
                {
                    st.SetUV(uvs[idx]);
                }
                st.AddVertex(pos);
            }
        }

        if (hasUvs)
        {
            st.GenerateTangents();
        }

        return st.Commit();
    }

    private static (int X, int Y, int Z) QuantizePos(Vector3 p) =>
        ((int)MathF.Round(p.X * 2000f), (int)MathF.Round(p.Y * 2000f), (int)MathF.Round(p.Z * 2000f));

    private static void AddFaceToPosBucket(Dictionary<(int X, int Y, int Z), List<int>> buckets, Vector3 pos, int faceIdx)
    {
        (int X, int Y, int Z) key = QuantizePos(pos);
        if (!buckets.TryGetValue(key, out List<int>? list))
        {
            list = new List<int>(6);
            buckets[key] = list;
        }
        list.Add(faceIdx);
    }

    private static StandardMaterial3D BuildEnhancedMaterial(string assetId, BaseMaterial3D? rawBaseMat)
    {
        Texture2D? albedoTex = rawBaseMat?.AlbedoTexture;
        (float metallic, float roughness, float specular, bool doubleSided) = assetId switch
        {
            BogIronWarhammer or SoturiWarriorApose or VornaIronAntleredWarden => (0.36f, 0.48f, 0.62f, assetId != BogIronWarhammer),
            SmithyHornedAnvil or VikingShieldAndAxe or DraugrFrostChampion or VornaWardenV2Sharp => (0.38f, 0.46f, 0.62f, true),
            ClassStrongbox => (0.28f, 0.54f, 0.55f, false),
            RunicTreasureCache or JoulupukkiCarvedSleigh or BarrelOakV2 or KultajokiGoldSluice => (0.22f, 0.56f, 0.50f, false),
            LaplandCandleSpruce => (0.0f, 0.86f, 0.25f, true),
            SeitaRunestone => (0.08f, 0.78f, 0.40f, false),
            CursedAntlerCairn or GraniteWaystoneArch => (0.08f, 0.76f, 0.42f, true),
            FrozenVikingDrakkar or RovakylaVillageWell => (0.10f, 0.72f, 0.42f, true),
            FrostGiant or BarrowWight => (0.34f, 0.50f, 0.60f, true),
            Remorhaz => (0.24f, 0.40f, 0.68f, true),
            IceMephit or YoungWhiteDragon => (0.15f, 0.44f, 0.62f, true),
            Banshee or FrostTroll => (0.07f, 0.66f, 0.46f, true),
            WinterWolf or Owlbear or AbominableYeti => (0.02f, 0.85f, 0.32f, true),
            RevenantKnight or WraithReaper => (0.36f, 0.46f, 0.62f, true),
            WillOWisp => (0.30f, 0.42f, 0.64f, true),
            IceDevil => (0.20f, 0.38f, 0.68f, true),
            SkeletonWarrior or GhoulStalker => (0.12f, 0.68f, 0.45f, true),
            TwigBlight or NeedleBlight or VineBlight or GreenHag or FrostTreant => (0.04f, 0.84f, 0.34f, true),
            DireTimberWolf or KontioGrizzlyBear or AhmaWolverine or SaberToothedTiger or ArcticMammoth => (0.02f, 0.85f, 0.32f, true),
            GiantElk or WerewolfBerserker or Manticore => (0.05f, 0.78f, 0.38f, true),
            WerebearGuardian => (0.14f, 0.72f, 0.44f, true),

            // Run 06 — Raiders, Cultists & Reindeer Mounts
            VikingHuscarlShield or RimeSwornGeneral or ArmoredWarReindeer or BloodOathExecutioner => (0.34f, 0.48f, 0.60f, true),
            OutlawHighwayman or VikingFjordRaider or OutlawArcher => (0.20f, 0.64f, 0.48f, true),
            LouhiFrostCultist or SeitaShamanElder => (0.08f, 0.76f, 0.42f, true),
            ValkkoReindeerMount => (0.02f, 0.84f, 0.34f, true),

            // Run 07 — Heroes & Rovakylä NPCs
            SoturiBerserkerAlt or JarlElderChieftainNpc => (0.26f, 0.54f, 0.56f, true),
            IlmariBlacksmithNpc => (0.24f, 0.60f, 0.50f, true),
            TietajaSorcererHero or FrozenSeerOracleNpc or AinoHealerShamanNpc or UkkoJoulupukkiNpc
                or KultajokiProspectorNpc or FrontierScoutRangerNpc or TavernSkaldBardNpc => (0.08f, 0.76f, 0.40f, true),

            // Run 08 & 09 — Weapons, Staves, Shields & Relics
            BeardedHandAxe or DaneGreataxe or UlfberhtLongsword or SeaxHuntingDagger or IronWingedSpear
                or FrostRuneGreatsword or SampoForgedMaul or SpikedMorningstar or JotunnFrostCleaver
                or TwinCurvedRaiderBlades or IronRimmedRoundShield or FrostKiteTowerShield => (0.52f, 0.36f, 0.68f, true),
            BirchShamanStaff or FrostCrystalScepter or ThunderAmberStaff or AntlerTotemFocus
                or RuneEtchedWand or SampoFragmentRelic or UkonkiviThunderStone or KorvatunturiSleighBell => (0.28f, 0.42f, 0.62f, true),

            // Run 10–12 — Village Architecture, Camp Props & Strongholds
            BlacksmithForgeHearth or HangingIronLanternPost or IronBrazierWarBeacon
                or IronCauldronCampfire or WeaponAndArmorRack or CaptiveIronCageGibbet
                or OreMinecartLoaded => (0.32f, 0.50f, 0.56f, true),
            NordicMeadHallLonghouse or TimberSmithyPavilion or LaplandSaunaHut or ElevatedFoodStorehouseAitta
                or WoodenWatchtowerSmall or PalisadeGatehouseArch or ReindeerPaddockShelter
                or CoveredMarketStall or WoodenPierBoathouse or TimberSupplyHandcart or WolfPeltDryingRack
                or ChoppingBlockWithAxe or WhetstoneGrindstone or LeatherForgeBellows
                or StackedFirewoodShelter or NordicFeastTableBench or KainuuStoneWatchtower
                or SpikedTimberPalisadeWall or RaiderWarTentCanvas or SkullBannerWarTotem
                or BarricadeChevalDeFrise or IronMineTunnelPortal or WoodenGuardCatwalk => (0.08f, 0.78f, 0.38f, true),

            // Run 13–14 — Lapland Flora, Bridges & Terrain Ruins
            RuskaGoldenBirchTree or GnarledScotsPineTree or DeadMireSnagTree or SnowBentDwarfSpruce
                or FallenMossyPineLog or ArcticJuniperBush or FrozenReedCluster
                or GlowingFrostMushroomCluster or AncientHollowOakStump or CorruptedBlightTree => (0.02f, 0.86f, 0.28f, true),
            JaggedPermafrostIceSpire or FrozenWaterfallIceCliff => (0.14f, 0.34f, 0.68f, true),
            GoldVeinQuartzOutcrop => (0.28f, 0.48f, 0.58f, true),
            ArchedTimberRiverBridge or MossyGraniteBoulderCluster or AncientBarrowMoundEntrance
                or CrumbledStoneWallRuin or RunicRoadsideSignpost or WoodenMireBoardwalkSection
                or NordicStoneOfferingAltar => (0.08f, 0.78f, 0.40f, true),

            // Run 15–16 — Challenge Rifts & Routamuuri Gate
            GoldenMasteryChest or FrozenIronPortcullisGate or HangingChainCage
                or RoutamuuriGateDoors or IceChainedIronAnchor => (0.42f, 0.40f, 0.64f, true),
            ElderRiftPortalObelisk or CarvedDraugrSarcophagus or CryptSkullPillar or CursedSoulBrazier
                or AncientStoneThrone or RitualBloodFontBasin or CrackedRuneFloorPedestal
                or RoutamuuriBastionTower or BlackStoneWallSegment or FrozenWardenStatueColossus
                or PermafrostCrucibleObelisk or ShatteredFrostMonolith or AncientWarHornPedestal
                or GlacialCrevasseBridge or VornaTrophyAntlerThrone => (0.16f, 0.60f, 0.50f, true),

            // Run 17 — Act II Landmarks, Loot Pickups & Crafting Drops
            FrostCrystalCitadelSpire or JotunnIceTotemPillar or FrostQuartzGemCluster => (0.20f, 0.36f, 0.68f, true),
            LegendaryRunedCofferDrop or GoldCoinPouchPile or BogIronIngotStack => (0.48f, 0.38f, 0.66f, true),
            CrimsonHealthElixirFlask => (0.18f, 0.24f, 0.72f, true),
            SunkenLongshipMastWreck or LeatherLootSatchelDrop or AncientCraftingScrollCase => (0.10f, 0.72f, 0.42f, true),

            _ => (0.10f, 0.72f, 0.42f, false)
        };

        var mat = new StandardMaterial3D
        {
            AlbedoTexture = albedoTex,
            AlbedoColor = assetId is LaplandCandleSpruce or SnowBentDwarfSpruce
                ? new Color(0.92f, 0.95f, 0.98f)
                : assetId is ArcticJuniperBush or GnarledScotsPineTree
                    ? new Color(0.86f, 0.89f, 0.88f)
                    : Colors.White,
            Metallic = metallic,
            Roughness = roughness,
            MetallicSpecular = specular,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            CullMode = doubleSided ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back
        };

        // Preserve full PBR maps embedded in GLB/PackedScene materials (ready for Hunyuan3D-2.1 Normal/Metallic/Roughness/AO passes).
        if (rawBaseMat is not null)
        {
            if (rawBaseMat.NormalTexture is not null)
            {
                mat.NormalEnabled = true;
                mat.NormalTexture = rawBaseMat.NormalTexture;
                mat.NormalScale = rawBaseMat.NormalScale;
            }
            if (rawBaseMat.RoughnessTexture is not null)
            {
                mat.RoughnessTexture = rawBaseMat.RoughnessTexture;
                mat.RoughnessTextureChannel = rawBaseMat.RoughnessTextureChannel;
                mat.Roughness = 1.0f;
            }
            if (rawBaseMat.MetallicTexture is not null)
            {
                mat.MetallicTexture = rawBaseMat.MetallicTexture;
                mat.MetallicTextureChannel = rawBaseMat.MetallicTextureChannel;
                mat.Metallic = 1.0f;
            }
            if (rawBaseMat.RoughnessTexture is not null || rawBaseMat.MetallicTexture is not null)
            {
                mat.MetallicSpecular = 0.62f;
                mat.RimEnabled = true;
                mat.Rim = 0.28f;
                mat.RimTint = 0.42f;
            }
            if (rawBaseMat.AOTexture is not null)
            {
                mat.AOEnabled = true;
                mat.AOTexture = rawBaseMat.AOTexture;
                mat.AOTextureChannel = rawBaseMat.AOTextureChannel;
            }
        }

        if (RenderingServer.GetRenderingDevice() != null && albedoTex is not null)
        {
            ApplyProceduralEmissionMask(assetId, albedoTex, mat);
            ApplyDarkNordicAlbedoGrading(assetId, albedoTex, mat);
        }

        return mat;
    }

    private static void ApplyDarkNordicAlbedoGrading(string assetId, Texture2D albedoTex, StandardMaterial3D mat)
    {
        if (assetId is not (HirsiLogCabin or RuskaGoldenBirchTree))
        {
            return;
        }

        Image? srcImg = albedoTex.GetImage();
        if (srcImg is null)
        {
            return;
        }

        Image img = (Image)srcImg.Duplicate();
        if (img.IsCompressed())
        {
            img.Decompress();
        }
        if (img.GetFormat() != Image.Format.Rgba8)
        {
            img.Convert(Image.Format.Rgba8);
        }

        int w = img.GetWidth();
        int h = img.GetHeight();
        if (w > 1024 || h > 1024)
        {
            w = Math.Min(1024, w);
            h = Math.Min(1024, h);
            img.Resize(w, h, Image.Interpolation.Bilinear);
        }

        bool changed = false;
        if (assetId == HirsiLogCabin)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = img.GetPixel(x, y);
                    if (c.B > c.R + 0.08f && c.G > c.R + 0.02f)
                    {
                        float luma = (c.R * 0.30f) + (c.G * 0.59f) + (c.B * 0.11f);
                        float r = Mathf.Lerp(c.R, luma * 0.86f, 0.82f);
                        float g = Mathf.Lerp(c.G, luma * 0.89f, 0.82f);
                        float b = Mathf.Lerp(c.B, luma * 0.94f, 0.82f);
                        img.SetPixel(x, y, new Color(r, g, b, c.A));
                        changed = true;
                    }
                }
            }
        }
        else if (assetId == RuskaGoldenBirchTree)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = img.GetPixel(x, y);
                    if (c.R > c.B + 0.12f)
                    {
                        float luma = (c.R * 0.30f) + (c.G * 0.59f) + (c.B * 0.11f);
                        float darkLuma = luma * 0.84f;
                        float r = Mathf.Lerp(c.R * 0.84f, darkLuma, 0.36f);
                        float g = Mathf.Lerp(c.G * 0.84f, darkLuma, 0.36f);
                        float b = Mathf.Lerp(c.B * 0.84f, darkLuma, 0.36f);
                        img.SetPixel(x, y, new Color(r, g, b, c.A));
                        changed = true;
                    }
                }
            }
        }

        if (changed)
        {
            img.GenerateMipmaps();
            mat.AlbedoTexture = ImageTexture.CreateFromImage(img);
        }
    }

    /// <summary>
    /// Attaches carved emissive Elder-rune inlays flush along the four faces of the
    /// <see cref="SeitaRunestone"/> monolith so its runes glow vividly from every angle.
    /// </summary>
    public static Node3D AttachSeitaRuneGlyphs(Node3D parent, Color glowColor, float energyMultiplier = 0.72f)
    {
        var runeRoot = new Node3D { Name = "SeitaRuneGlyphInlays" };
        parent.AddChild(runeRoot);

        var glyphMat = new StandardMaterial3D
        {
            AlbedoColor = glowColor,
            EmissionEnabled = true,
            Emission = glowColor,
            EmissionEnergyMultiplier = energyMultiplier,
            Roughness = 0.30f
        };

        void AddStrip(Vector3 size, Vector3 pos, Vector3 rot)
        {
            runeRoot.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = size },
                MaterialOverride = glyphMat,
                Position = pos,
                Rotation = rot
            });
        }

        // Front (+Z) and back (-Z) separated carved Elder-rune symbols (top, middle, bottom) so bloom never fuses strokes.
        foreach (float faceZ in new[] { 0.224f, -0.194f })
        {
            // Upper Ansuz / Algiz rune
            AddStrip(new Vector3(0.020f, 0.24f, 0.014f), new Vector3(-0.01f, 1.80f, faceZ), Vector3.Zero);
            AddStrip(new Vector3(0.14f, 0.019f, 0.014f), new Vector3(-0.01f, 1.86f, faceZ), new Vector3(0f, 0f, 0.62f));
            AddStrip(new Vector3(0.14f, 0.019f, 0.014f), new Vector3(-0.01f, 1.86f, faceZ), new Vector3(0f, 0f, -0.62f));

            // Middle Sowilo / Dagaz rune
            AddStrip(new Vector3(0.020f, 0.24f, 0.014f), new Vector3(-0.01f, 1.42f, faceZ), Vector3.Zero);
            AddStrip(new Vector3(0.13f, 0.019f, 0.014f), new Vector3(-0.01f, 1.46f, faceZ), new Vector3(0f, 0f, 0.64f));
            AddStrip(new Vector3(0.13f, 0.019f, 0.014f), new Vector3(-0.01f, 1.38f, faceZ), new Vector3(0f, 0f, -0.64f));

            // Lower Othala / Tiwaz rune
            AddStrip(new Vector3(0.020f, 0.22f, 0.014f), new Vector3(-0.01f, 1.05f, faceZ), Vector3.Zero);
            AddStrip(new Vector3(0.13f, 0.019f, 0.014f), new Vector3(-0.01f, 1.08f, faceZ), new Vector3(0f, 0f, 0.56f));
        }

        // Left (-X) and right (+X) separated side rune marks.
        foreach (float sideX in new[] { -0.216f, 0.197f })
        {
            AddStrip(new Vector3(0.014f, 0.22f, 0.018f), new Vector3(sideX, 1.66f, 0.015f), Vector3.Zero);
            AddStrip(new Vector3(0.014f, 0.018f, 0.11f), new Vector3(sideX, 1.72f, 0.015f), new Vector3(0.58f, 0f, 0f));
            AddStrip(new Vector3(0.014f, 0.22f, 0.018f), new Vector3(sideX, 1.20f, 0.015f), Vector3.Zero);
            AddStrip(new Vector3(0.014f, 0.018f, 0.11f), new Vector3(sideX, 1.24f, 0.015f), new Vector3(-0.58f, 0f, 0f));
        }

        return runeRoot;
    }

    private static void ApplyProceduralEmissionMask(string assetId, Texture2D albedoTex, StandardMaterial3D mat)
    {
        bool isCyanRuneAsset = assetId is SeitaRunestone or BogIronWarhammer or VornaIronAntleredWarden
            or RunicTreasureCache or GraniteWaystoneArch or DraugrFrostChampion or VornaWardenV2Sharp
            or WraithReaper or LouhiFrostCultist or RimeSwornGeneral or SeitaShamanElder
            or TietajaSorcererHero or FrozenSeerOracleNpc or FrostRuneGreatsword or SampoForgedMaul
            or JotunnFrostCleaver or FrostCrystalScepter or RuneEtchedWand or FrostKiteTowerShield
            or SampoFragmentRelic or UkonkiviThunderStone or GlowingFrostMushroomCluster
            or ElderRiftPortalObelisk or CursedSoulBrazier or CrackedRuneFloorPedestal
            or RoutamuuriGateDoors or PermafrostCrucibleObelisk or ShatteredFrostMonolith
            or FrostCrystalCitadelSpire or FrostQuartzGemCluster or Banshee or WinterWolf;
        bool isRedRuneAsset = assetId is CursedAntlerCairn or NeedleBlight or FrostTreant
            or CrimsonHealthElixirFlask or RitualBloodFontBasin or CorruptedBlightTree;
        bool isWarmGlowAsset = assetId is HirsiLogCabin or Remorhaz or ThunderAmberStaff
            or BlacksmithForgeHearth or IronCauldronCampfire or HangingIronLanternPost
            or IronBrazierWarBeacon or GoldenMasteryChest or LegendaryRunedCofferDrop or GoldVeinQuartzOutcrop;
        bool isVioletWispAsset = assetId == WillOWisp;
        if (!isCyanRuneAsset && !isRedRuneAsset && !isWarmGlowAsset && !isVioletWispAsset)
        {
            return;
        }

        using Image? rawImg = albedoTex.GetImage();
        if (rawImg is null || rawImg.IsEmpty())
        {
            return;
        }

        using Image workImg = (Image)rawImg.Duplicate();
        if (workImg.IsCompressed())
        {
            workImg.Decompress();
        }
        workImg.Resize(256, 256, Image.Interpolation.Bilinear);

        using Image emisImg = Image.CreateEmpty(256, 256, false, Image.Format.Rgb8);
        bool anyGlow = false;

        for (int y = 0; y < 256; y++)
        {
            for (int x = 0; x < 256; x++)
            {
                Color c = workImg.GetPixel(x, y);
                if (isCyanRuneAsset)
                {
                    float minGb = MathF.Min(c.G, c.B);
                    if (c.B > 0.52f && c.G > 0.46f && (minGb - c.R) > 0.24f)
                    {
                        emisImg.SetPixel(x, y, new Color(c.R * 0.25f, MathF.Min(1f, c.G * 1.05f), MathF.Min(1f, c.B * 1.10f)));
                        anyGlow = true;
                        continue;
                    }
                }
                else if (isRedRuneAsset)
                {
                    if (c.R > 0.45f && c.G < 0.25f && c.B < 0.25f && (c.R - MathF.Max(c.G, c.B)) > 0.22f)
                    {
                        emisImg.SetPixel(x, y, new Color(1.0f, 0.16f, 0.14f));
                        anyGlow = true;
                        continue;
                    }
                }
                else if (isVioletWispAsset)
                {
                    if (c.B > 0.48f && c.R > 0.32f && (c.B - c.G) > 0.16f)
                    {
                        emisImg.SetPixel(x, y, new Color(MathF.Min(1f, c.R * 1.15f), c.G * 0.35f, MathF.Min(1f, c.B * 1.15f)));
                        anyGlow = true;
                        continue;
                    }
                }
                else if (c.R > 0.62f && c.G > 0.32f && c.B < 0.32f && (c.R - c.B) > 0.32f)
                {
                    emisImg.SetPixel(x, y, new Color(1.0f, 0.68f, 0.26f));
                    anyGlow = true;
                    continue;
                }

                emisImg.SetPixel(x, y, Colors.Black);
            }
        }

        if (anyGlow)
        {
            mat.EmissionEnabled = true;
            mat.EmissionTexture = ImageTexture.CreateFromImage(emisImg);
            mat.EmissionEnergyMultiplier = isRedRuneAsset ? 1.85f : isVioletWispAsset ? 1.75f : isCyanRuneAsset ? 0.78f : (assetId == Remorhaz ? 1.65f : 1.50f);
        }
    }
}
